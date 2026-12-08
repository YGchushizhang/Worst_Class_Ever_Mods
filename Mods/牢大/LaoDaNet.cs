using Mirror;
using UnityEngine;

namespace LaoDa;

/// <summary>冲刺撞到角色：客户端 → 主机上报。</summary>
internal struct LaoDaStunRequest_C2S : NetworkMessage
{
    public ulong targetUID;

    public ulong attackerUID;
}

/// <summary>主机 → 所有客户端：让指定角色眩晕。</summary>
internal struct LaoDaStunSync_S2C : NetworkMessage
{
    public ulong targetUID;

    public float duration;
}

/// <summary>牢大音效同步：客户端 → 主机上报，或主机 → 所有客户端广播。</summary>
internal struct LaoDaSoundMessage : NetworkMessage
{
    public byte kind;

    public ulong sourceUID;
}

internal static class LaoDaNet
{
    public const float StunDuration = 3f;

    private static bool registered;

    private static bool serverRegistered;

    private static bool clientRegistered;

    public static void Register()
    {
        if (registered)
        {
            return;
        }
        registered = true;

        Writer<LaoDaStunRequest_C2S>.write = WriteRequest;
        Reader<LaoDaStunRequest_C2S>.read = ReadRequest;
        Writer<LaoDaStunSync_S2C>.write = WriteSync;
        Reader<LaoDaStunSync_S2C>.read = ReadSync;
        Writer<LaoDaSoundMessage>.write = WriteSound;
        Reader<LaoDaSoundMessage>.read = ReadSound;

        RegisterClientHandler();
        RegisterServerHandler();
    }

    /// <summary>会话重开时 Mirror 可能清空处理器，这里按需补注册。</summary>
    public static void MaintainRegistration()
    {
        if (!registered)
        {
            Register();
        }
        if (NetworkServer.active)
        {
            if (!serverRegistered)
            {
                RegisterServerHandler();
            }
        }
        else
        {
            serverRegistered = false;
        }
        if (NetworkClient.active)
        {
            if (!clientRegistered)
            {
                RegisterClientHandler();
            }
        }
        else
        {
            clientRegistered = false;
        }
    }

    private static void RegisterClientHandler()
    {
        NetworkClient.RegisterHandler<LaoDaStunSync_S2C>(OnStunSync, requireAuthentication: false);
        NetworkClient.RegisterHandler<LaoDaSoundMessage>(OnSoundBroadcast, requireAuthentication: false);
        clientRegistered = true;
    }

    private static void RegisterServerHandler()
    {
        NetworkServer.RegisterHandler<LaoDaStunRequest_C2S>(OnStunRequest, requireAuthentication: false);
        NetworkServer.RegisterHandler<LaoDaSoundMessage>(OnSoundRequest, requireAuthentication: false);
        serverRegistered = true;
    }

    /// <summary>本机触发音效：当前没在播则本地播放并同步给所有玩家；正在播则整体丢弃，保证所有人听到的一致。</summary>
    public static void BroadcastSound(LaoDaSoundKind kind)
    {
        if (!LaoDaAudio.TryPlayLocal(kind))
        {
            return;
        }
        ulong localUID = MonoSingletonT<UnitManager>.IsSingletonActive()
            ? MonoSingletonT<UnitManager>.Instance.localPlayerUID
            : 0uL;
        LaoDaSoundMessage message = new LaoDaSoundMessage
        {
            kind = (byte)kind,
            sourceUID = localUID
        };
        if (NetRuntime.IsAuthority)
        {
            if (MonoSingletonT<RoomManager>.IsSingletonActive())
            {
                MonoSingletonT<RoomManager>.Instance.BroadcastToAllExceptHost(message);
            }
        }
        else if (MonoSingletonT<RoomManager>.IsSingletonActive())
        {
            MonoSingletonT<RoomManager>.Instance.SendToServer(message);
        }
    }

    private static void OnSoundRequest(NetworkConnectionToClient conn, LaoDaSoundMessage message)
    {
        if (!NetworkServer.active || message.kind > (byte)LaoDaSoundKind.Stunned)
        {
            return;
        }
        LaoDaAudio.PlayFromNetwork((LaoDaSoundKind)message.kind);
        if (MonoSingletonT<RoomManager>.IsSingletonActive())
        {
            MonoSingletonT<RoomManager>.Instance.BroadcastToAllExceptHost(message);
        }
    }

    private static void OnSoundBroadcast(LaoDaSoundMessage message)
    {
        if (message.kind > (byte)LaoDaSoundKind.Stunned)
        {
            return;
        }
        // 触发者本机已经播放过，避免重复。
        if (MonoSingletonT<UnitManager>.IsSingletonActive()
            && message.sourceUID == MonoSingletonT<UnitManager>.Instance.localPlayerUID)
        {
            return;
        }
        LaoDaAudio.PlayFromNetwork((LaoDaSoundKind)message.kind);
    }

    /// <summary>本机冲刺命中角色（老师或学生）后调用。</summary>
    public static void SendStun(Unit attacker, ulong targetUID)
    {
        if (targetUID == 0L)
        {
            return;
        }
        LaoDaStunSync_S2C sync = new LaoDaStunSync_S2C
        {
            targetUID = targetUID,
            duration = StunDuration
        };
        if (NetRuntime.IsAuthority)
        {
            ApplyStun(targetUID, StunDuration);
            if (MonoSingletonT<RoomManager>.IsSingletonActive())
            {
                MonoSingletonT<RoomManager>.Instance.BroadcastToAllExceptHost(sync);
            }
        }
        else
        {
            MonoSingletonT<RoomManager>.Instance.SendToServer(new LaoDaStunRequest_C2S
            {
                targetUID = targetUID,
                attackerUID = attacker != null ? attacker.UID : 0L
            });
        }
    }

    private static void OnStunRequest(NetworkConnectionToClient conn, LaoDaStunRequest_C2S message)
    {
        if (!NetworkServer.active || message.targetUID == 0L)
        {
            return;
        }
        ApplyStun(message.targetUID, StunDuration);
        if (MonoSingletonT<RoomManager>.IsSingletonActive())
        {
            MonoSingletonT<RoomManager>.Instance.BroadcastToAllExceptHost(new LaoDaStunSync_S2C
            {
                targetUID = message.targetUID,
                duration = StunDuration
            });
        }
    }

    private static void OnStunSync(LaoDaStunSync_S2C message)
    {
        ApplyStun(message.targetUID, message.duration);
    }

    /// <summary>老师与学生都有各自的眩晕组件，这里统一处理。</summary>
    private static void ApplyStun(ulong targetUID, float duration)
    {
        if (!MonoSingletonT<UnitManager>.IsSingletonActive())
        {
            return;
        }
        Unit target = MonoSingletonT<UnitManager>.Instance.GetUnitByUID(targetUID);
        if (target == null || !target.isActived || target.IsDead)
        {
            return;
        }
        if (target.IsTeacher)
        {
            target.GetComponent<TeacherStunComponent>()?.TryGetProjectileStun(duration);
        }
        else if (target.IsStudent)
        {
            target.GetComponent<StudentStunComponent>()?.TryGetProjectileStun(duration);
        }
    }

    private static void WriteRequest(NetworkWriter writer, LaoDaStunRequest_C2S message)
    {
        writer.WriteULong(message.targetUID);
        writer.WriteULong(message.attackerUID);
    }

    private static LaoDaStunRequest_C2S ReadRequest(NetworkReader reader)
    {
        return new LaoDaStunRequest_C2S
        {
            targetUID = reader.ReadULong(),
            attackerUID = reader.ReadULong()
        };
    }

    private static void WriteSync(NetworkWriter writer, LaoDaStunSync_S2C message)
    {
        writer.WriteULong(message.targetUID);
        writer.WriteFloat(message.duration);
    }

    private static LaoDaStunSync_S2C ReadSync(NetworkReader reader)
    {
        return new LaoDaStunSync_S2C
        {
            targetUID = reader.ReadULong(),
            duration = reader.ReadFloat()
        };
    }

    private static void WriteSound(NetworkWriter writer, LaoDaSoundMessage message)
    {
        writer.WriteByte(message.kind);
        writer.WriteULong(message.sourceUID);
    }

    private static LaoDaSoundMessage ReadSound(NetworkReader reader)
    {
        return new LaoDaSoundMessage
        {
            kind = reader.ReadByte(),
            sourceUID = reader.ReadULong()
        };
    }
}
