using System;
using System.Collections.Generic;
using System.Globalization;
using HarmonyLib;
using Mirror;
using UnityEngine;

namespace ModMessageHub
{
    /// <summary>
    /// 所有 MOD 共用的消息通道。
    /// 底层复用游戏的改名消息，前缀由本前置独占，其它 MOD 不再各自定义前缀。
    ///
    /// 频道名建议直接使用调用方 mod id，例如 "lanling.stealth"。
    /// 回调签名：Action&lt;发送者 UID, 负载字符串&gt;。
    /// </summary>
    public static class ModNet
    {
        // 独占前缀：4 个零宽连接符（ZWJ）
        // 不要使用 ZWSP/ZWJ 的其它组合，避免和已安装 MOD 的 StartsWith 判断冲突
        private const string Magic = "\u200D\u200D\u200D\u200D";
        private const string ProtocolVersion = "1";

        private const char KindBroadcast = 'B'; // 房主 -> 所有客户端
        private const char KindToHost = 'H';    // 客户端 -> 房主
        private const char KindRelay = 'R';     // 客户端 -> 房主 -> 所有客户端

        private const int MaxChannelLength = 64;
        private const int MaxPayloadLength = 8192;

        private static readonly Dictionary<string, Action<ulong, string>> Listeners =
            new Dictionary<string, Action<ulong, string>>(StringComparer.Ordinal);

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

        /// <summary>房主广播给所有客户端，同时触发本机监听。客户端误调时会转为 SendToAll。</summary>
        public static void Broadcast(string channel, string payload)
        {
            payload = payload ?? string.Empty;
            if (!IsValidChannel(channel) || payload.Length > MaxPayloadLength)
            {
                Debug.LogError("[MOD消息中枢] 非法广播：" + channel);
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
            SendToServer(KindRelay, channel, payload);
        }

        /// <summary>客户端发给房主（只在房主本机触发监听，不转发）。</summary>
        public static void SendToHost(string channel, string payload)
        {
            payload = payload ?? string.Empty;
            if (!IsValidChannel(channel) || payload.Length > MaxPayloadLength)
            {
                Debug.LogError("[MOD消息中枢] 非法消息：" + channel);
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
            SendToServer(KindToHost, channel, payload);
        }

        /// <summary>发给所有人（含自己），房主负责转发。</summary>
        public static void SendToAll(string channel, string payload)
        {
            payload = payload ?? string.Empty;
            if (!IsValidChannel(channel) || payload.Length > MaxPayloadLength)
            {
                Debug.LogError("[MOD消息中枢] 非法消息：" + channel);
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
            SendToServer(KindRelay, channel, payload);
        }

        /// <summary>服务端处理客户端发来的消息；返回 true 表示已消费。</summary>
        internal static bool TryHandleServerRequest(NetworkConnectionToClient connection, SetNameRequest_C2S request)
        {
            if (!TryDecode(request.Name, out char kind, out string channel, out ulong _, out string payload))
            {
                // 带中枢前缀但格式不对（多半是版本不一致），消费掉，避免被当成改名
                return IsHubEnvelope(request.Name);
            }
            if (kind != KindToHost && kind != KindRelay)
            {
                return false;
            }
            if (!IsValidChannel(channel) || payload == null || payload.Length > MaxPayloadLength)
            {
                return true;
            }

            ulong sender = 0uL;
            if (MonoSingletonT<RoomManager>.IsSingletonActive())
            {
                sender = MonoSingletonT<RoomManager>.Instance.GetPlayerUIDByConnection(connection);
            }
            if (sender == 0uL)
            {
                sender = request.UID;
            }

            Dispatch(sender, channel, payload);
            if (kind == KindRelay
                && MonoSingletonT<RoomManager>.IsSingletonActive())
            {
                SetNameResponse_S2C message = default;
                message.UID = ulong.MaxValue;
                message.Name = Encode(KindRelay, channel, sender, payload);
                Room room = MonoSingletonT<RoomManager>.Instance.CurrentRoom;
                room?.BroadcastAllExcept(message, connection, includeHost: false);
            }
            return true;
        }

        /// <summary>客户端处理房主广播；返回 true 表示已消费。</summary>
        internal static bool TryHandleClientResponse(SetNameResponse_S2C response)
        {
            if (!TryDecode(response.Name, out char kind, out string channel, out ulong sender, out string payload))
            {
                return IsHubEnvelope(response.Name);
            }
            if (kind != KindBroadcast && kind != KindRelay)
            {
                return false;
            }
            if (!IsValidChannel(channel) || payload == null || payload.Length > MaxPayloadLength)
            {
                return true;
            }
            Dispatch(sender, channel, payload);
            return true;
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

        private static bool IsHubEnvelope(string name)
        {
            return !string.IsNullOrEmpty(name) && name.StartsWith(Magic, StringComparison.Ordinal);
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

        private static string Encode(char kind, string channel, ulong sender, string payload)
        {
            return Magic + ProtocolVersion + "|" + kind + "|" + channel + "|"
                + sender.ToString(CultureInfo.InvariantCulture) + "|" + payload;
        }

        private static bool TryDecode(string name, out char kind, out string channel, out ulong sender, out string payload)
        {
            kind = '\0';
            channel = null;
            sender = 0uL;
            payload = null;
            if (string.IsNullOrEmpty(name))
            {
                return false;
            }
            string header = Magic + ProtocolVersion + "|";
            if (!name.StartsWith(header, StringComparison.Ordinal))
            {
                return false;
            }
            string body = name.Substring(header.Length);
            string[] parts = body.Split(new[] { '|' }, 4);
            if (parts.Length != 4 || parts[0].Length != 1)
            {
                return false;
            }
            kind = parts[0][0];
            channel = parts[1];
            if (!ulong.TryParse(parts[2], NumberStyles.Integer, CultureInfo.InvariantCulture, out sender))
            {
                return false;
            }
            payload = parts[3];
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

        private static void SendToClients(char kind, string channel, ulong sender, string payload)
        {
            if (!MonoSingletonT<RoomManager>.IsSingletonActive())
            {
                return;
            }
            SetNameResponse_S2C message = default;
            message.UID = ulong.MaxValue;
            message.Name = Encode(kind, channel, sender, payload);
            MonoSingletonT<RoomManager>.Instance.BroadcastToAllExceptHost(message);
        }

        private static void SendToServer(char kind, string channel, string payload)
        {
            if (!MonoSingletonT<RoomManager>.IsSingletonActive())
            {
                return;
            }
            SetNameRequest_C2S request = default;
            request.UID = LocalUid();
            request.Name = Encode(kind, channel, request.UID, payload);
            MonoSingletonT<RoomManager>.Instance.SendToServer(request);
        }
    }

    [HarmonyPatch(typeof(RoomMessageHandler), "OnSetNameRequest")]
    internal static class PatchSetNameRequest
    {
        private static bool Prefix(NetworkConnectionToClient connectionToClient, SetNameRequest_C2S request)
        {
            return !ModNet.TryHandleServerRequest(connectionToClient, request);
        }
    }

    [HarmonyPatch(typeof(RoomMessageHandler), "OnSetNameResponse")]
    internal static class PatchSetNameResponse
    {
        private static bool Prefix(SetNameResponse_S2C response)
        {
            return !ModNet.TryHandleClientResponse(response);
        }
    }
}
