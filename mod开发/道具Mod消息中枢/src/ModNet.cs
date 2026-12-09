using System;
using System.Collections.Generic;
using HarmonyLib;
using Mirror;
using UnityEngine;

namespace ModMessageHub
{
    /// <summary>
    /// 中枢自己的网络消息。不再借用游戏的改名消息，避免和其它 MOD 的前缀冲突、
    /// 也避免各 MOD 对 OnSetNameRequest/OnSetNameResponse 的 Prefix 互相干扰。
    /// </summary>
    public struct ModHubMessage : NetworkMessage
    {
        public byte Kind;
        public string Channel;
        public string Payload;
        public ulong Sender;
    }

    /// <summary>
    /// 所有 MOD 共用的消息通道。
    /// 底层使用 Mirror 自定义 NetworkMessage（与「牢大」「遥控器」等 MOD 相同的做法）。
    ///
    /// 频道名建议直接使用调用方 mod id，例如 "lanling.stealth"。
    /// 回调签名：Action&lt;发送者 UID, 负载字符串&gt;。
    /// </summary>
    public static class ModNet
    {
        private const byte KindBroadcast = 1; // 房主 -> 所有客户端
        private const byte KindToHost = 2;    // 客户端 -> 房主
        private const byte KindRelay = 3;     // 客户端 -> 房主 -> 所有客户端

        private const int MaxChannelLength = 64;
        private const int MaxPayloadLength = 8192;

        private static readonly Dictionary<string, Action<ulong, string>> Listeners =
            new Dictionary<string, Action<ulong, string>>(StringComparer.Ordinal);

        private static bool initialized;

        static ModNet()
        {
            // 本 MOD 自带序列化，不依赖 Mirror Weaver
            Writer<ModHubMessage>.write = WriteMessage;
            Reader<ModHubMessage>.read = ReadMessage;
        }

        /// <summary>注册网络消息处理器。可重复调用。</summary>
        public static void Initialize()
        {
            if (initialized)
            {
                return;
            }
            try
            {
                NetworkClient.RegisterHandler<ModHubMessage>(OnClientMessage, false);
                NetworkServer.RegisterHandler<ModHubMessage>(OnServerMessage, false);
                initialized = true;
            }
            catch (Exception ex)
            {
                Debug.LogError("[MOD消息中枢] 注册网络消息失败：" + ex);
            }
        }

        /// <summary>重新注册（每局联机开始、游戏清空 Handler 之后调用）。</summary>
        internal static void ReRegister()
        {
            initialized = false;
            Initialize();
        }

        /// <summary>注册频道监听。同一频道可以注册多个回调。</summary>
        public static void Register(string channel, Action<ulong, string> handler)
        {
            if (!IsValidChannel(channel) || handler == null)
            {
                return;
            }
            if (Listeners.TryGetValue(channel, out Action<ulong, string> existing))
            {
                Listeners[channel] = existing + handler;
            }
            else
            {
                Listeners[channel] = handler;
            }
        }

        public static void Unregister(string channel, Action<ulong, string> handler)
        {
            if (string.IsNullOrEmpty(channel) || handler == null)
            {
                return;
            }
            if (!Listeners.TryGetValue(channel, out Action<ulong, string> existing))
            {
                return;
            }
            existing -= handler;
            if (existing == null)
            {
                Listeners.Remove(channel);
            }
            else
            {
                Listeners[channel] = existing;
            }
        }

        /// <summary>房主广播给所有客户端，同时触发本机监听。客户端误调时会转为转发。</summary>
        public static void Broadcast(string channel, string payload)
        {
            payload = payload ?? string.Empty;
            if (!Validate(channel, payload))
            {
                return;
            }
            if (!TryGetSession(out bool isHost))
            {
                Dispatch(0uL, channel, payload);
                return;
            }
            if (isHost)
            {
                Dispatch(0uL, channel, payload);
                SendToClients(KindBroadcast, channel, 0uL, payload);
                return;
            }
            Dispatch(LocalUid(), channel, payload);
            SendToServer(KindRelay, channel, LocalUid(), payload);
        }

        /// <summary>客户端发给房主（只在房主本机触发监听，不转发）。</summary>
        public static void SendToHost(string channel, string payload)
        {
            payload = payload ?? string.Empty;
            if (!Validate(channel, payload))
            {
                return;
            }
            if (!TryGetSession(out bool isHost))
            {
                Dispatch(0uL, channel, payload);
                return;
            }
            if (isHost)
            {
                Dispatch(LocalUid(), channel, payload);
                return;
            }
            SendToServer(KindToHost, channel, LocalUid(), payload);
        }

        /// <summary>发给所有人（含自己），房主负责转发。</summary>
        public static void SendToAll(string channel, string payload)
        {
            payload = payload ?? string.Empty;
            if (!Validate(channel, payload))
            {
                return;
            }
            if (!TryGetSession(out bool isHost))
            {
                Dispatch(0uL, channel, payload);
                return;
            }
            if (isHost)
            {
                ulong sender = LocalUid();
                Dispatch(sender, channel, payload);
                SendToClients(KindBroadcast, channel, sender, payload);
                return;
            }
            Dispatch(LocalUid(), channel, payload);
            SendToServer(KindRelay, channel, LocalUid(), payload);
        }

        private static bool Validate(string channel, string payload)
        {
            if (!IsValidChannel(channel) || payload.Length > MaxPayloadLength)
            {
                Debug.LogError("[MOD消息中枢] 非法消息：" + channel);
                return false;
            }
            return true;
        }

        private static void OnClientMessage(ModHubMessage message)
        {
            // 房主本机已经直接派发过，忽略发给自己本地连接的回声
            if (NetworkServer.active)
            {
                return;
            }
            if (message.Kind != KindBroadcast && message.Kind != KindRelay)
            {
                return;
            }
            if (string.IsNullOrEmpty(message.Channel)
                || !IsValidChannel(message.Channel)
                || message.Payload == null
                || message.Payload.Length > MaxPayloadLength)
            {
                return;
            }
            Dispatch(message.Sender, message.Channel, message.Payload);
        }

        private static void OnServerMessage(NetworkConnectionToClient connection, ModHubMessage message)
        {
            if (message.Kind != KindToHost && message.Kind != KindRelay)
            {
                return;
            }
            if (string.IsNullOrEmpty(message.Channel)
                || !IsValidChannel(message.Channel)
                || message.Payload == null
                || message.Payload.Length > MaxPayloadLength)
            {
                return;
            }
            ulong sender = message.Sender;
            if (MonoSingletonT<RoomManager>.IsSingletonActive())
            {
                ulong byConnection = MonoSingletonT<RoomManager>.Instance.GetPlayerUIDByConnection(connection);
                if (byConnection != 0uL)
                {
                    sender = byConnection;
                }
            }
            Dispatch(sender, message.Channel, message.Payload);
            if (message.Kind == KindRelay)
            {
                message.Sender = sender;
                SendToClients(message.Kind, message.Channel, sender, message.Payload);
            }
        }

        private static void Dispatch(ulong sender, string channel, string payload)
        {
            if (!Listeners.TryGetValue(channel, out Action<ulong, string> handlers) || handlers == null)
            {
                return;
            }
            try
            {
                handlers.Invoke(sender, payload);
            }
            catch (Exception ex)
            {
                Debug.LogError("[MOD消息中枢] 频道 " + channel + " 处理失败：" + ex);
            }
        }

        private static bool IsValidChannel(string channel)
        {
            if (string.IsNullOrEmpty(channel) || channel.Length > MaxChannelLength)
            {
                return false;
            }
            for (int i = 0; i < channel.Length; i++)
            {
                char c = channel[i];
                if (!char.IsLetterOrDigit(c) && c != '_' && c != '.' && c != '-')
                {
                    return false;
                }
            }
            return true;
        }

        private static bool TryGetSession(out bool isHost)
        {
            isHost = false;
            if (!MonoSingletonT<NetManager>.IsSingletonActive())
            {
                return false;
            }
            isHost = MonoSingletonT<NetManager>.Instance.IsHost();
            return NetRuntime.IsConnected;
        }

        private static ulong LocalUid()
        {
            return MonoSingletonT<UnitManager>.IsSingletonActive()
                ? MonoSingletonT<UnitManager>.Instance.localPlayerUID
                : 0uL;
        }

        private static void SendToClients(byte kind, string channel, ulong sender, string payload)
        {
            if (!NetworkServer.active)
            {
                return;
            }
            NetworkServer.SendToAll(new ModHubMessage
            {
                Kind = kind,
                Channel = channel,
                Payload = payload,
                Sender = sender,
            });
        }

        private static void SendToServer(byte kind, string channel, ulong sender, string payload)
        {
            if (!NetworkClient.active)
            {
                return;
            }
            NetworkClient.Send(new ModHubMessage
            {
                Kind = kind,
                Channel = channel,
                Payload = payload,
                Sender = sender,
            });
        }

        private static void WriteMessage(NetworkWriter writer, ModHubMessage message)
        {
            writer.WriteByte(message.Kind);
            writer.WriteString(message.Channel ?? string.Empty);
            writer.WriteString(message.Payload ?? string.Empty);
            writer.WriteVarULong(message.Sender);
        }

        private static ModHubMessage ReadMessage(NetworkReader reader)
        {
            ModHubMessage message = default;
            message.Kind = reader.ReadByte();
            message.Channel = reader.ReadString();
            message.Payload = reader.ReadString();
            message.Sender = reader.ReadVarULong();
            return message;
        }
    }

    /// <summary>每局联机开始时游戏会重新注册自己的消息 Handler，这里跟上重新注册中枢的处理器。</summary>
    [HarmonyPatch(typeof(RoomMessageHandler), "RegisterClientMessageHandlers")]
    internal static class PatchHubRegisterClientHandlers
    {
        private static void Postfix()
        {
            ModNet.ReRegister();
        }
    }

    [HarmonyPatch(typeof(RoomMessageHandler), "RegisterServerMessageHandlers")]
    internal static class PatchHubRegisterServerHandlers
    {
        private static void Postfix()
        {
            ModNet.ReRegister();
        }
    }
}
