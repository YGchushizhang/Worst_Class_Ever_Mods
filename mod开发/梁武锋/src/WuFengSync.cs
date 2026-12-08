using System;
using System.Collections.Generic;
using HarmonyLib;
using Mirror;
using UnityEngine;

namespace LiangWufeng
{
    /// <summary>
    /// 挥拳动作、锻炼与体力成长的联机同步。
    /// 复用游戏的改名通道，前缀使用三个零宽空格，和已安装的其他 mod 互不干扰。
    /// </summary>
    public static class WuFengSync
    {
        private const string Magic = "\u200B\u200B\u200B";
        private const ulong BroadcastUid = ulong.MaxValue;

        /// <summary>挥拳动作播放时长：Blender 的 48 帧动画压缩到 0.5 秒。</summary>
        public const float PunchDuration = 0.5f;

        /// <summary>超过这个时间没收到锻炼心跳，就认为对方已经停止（防止漏收结束消息）。</summary>
        private const float ExerciseHeartbeatTimeout = 3.5f;

        private static readonly HashSet<ulong> exercising = new HashSet<ulong>();
        private static readonly Dictionary<ulong, float> exerciseTickTime = new Dictionary<ulong, float>();
        private static readonly Dictionary<ulong, float> punchStart = new Dictionary<ulong, float>();
        private static readonly HashSet<ulong> charging = new HashSet<ulong>();
        private static readonly Dictionary<ulong, float> chargeStart = new Dictionary<ulong, float>();

        /// <summary>远端放杀鲸霸拳时的广播：(单位 UID, 方向)。</summary>
        public static event Action<ulong, Vector3> SharkFired;

        /// <summary>所有客户端累计的体力上限加成。</summary>
        public static float MaxBonus { get; private set; }

        /// <summary>梁武锋的体力上限：初始 80，加上锻炼累计。</summary>
        public static float MaxEnergy => WuFengRules.DefaultMaxEnergy + MaxBonus;

        private static readonly HashSet<ulong> energyInitialized = new HashSet<ulong>();

        /// <summary>新一局开始时清空锻炼累计的体力上限与体力初始化标记。</summary>
        public static void ResetRoundBonus()
        {
            MaxBonus = 0f;
            energyInitialized.Clear();
        }

        /// <summary>该单位本局是否已经初始化过体力。</summary>
        public static bool IsEnergyInitialized(ulong uid)
        {
            return energyInitialized.Contains(uid);
        }

        public static void MarkEnergyInitialized(ulong uid)
        {
            energyInitialized.Add(uid);
        }

        public static bool IsExercising(ulong uid)
        {
            if (!exercising.Contains(uid))
            {
                return false;
            }
            if (exerciseTickTime.TryGetValue(uid, out float last) && Time.time - last > ExerciseHeartbeatTimeout)
            {
                exercising.Remove(uid);
                exerciseTickTime.Remove(uid);
                return false;
            }
            return true;
        }

        /// <summary>收到锻炼心跳：即使开始消息丢了，也能让远端进入俯卧撑动作。</summary>
        public static void MarkExerciseTick(ulong uid)
        {
            if (uid == 0uL)
            {
                return;
            }
            exercising.Add(uid);
            exerciseTickTime[uid] = Time.time;
        }

        public static void SetExercise(ulong uid, bool state)
        {
            if (uid == 0uL)
            {
                return;
            }
            if (state)
            {
                exercising.Add(uid);
                charging.Remove(uid);
                chargeStart.Remove(uid);
            }
            else
            {
                exercising.Remove(uid);
                exerciseTickTime.Remove(uid);
            }
        }

        public static void SetPunch(ulong uid)
        {
            if (uid != 0uL)
            {
                punchStart[uid] = Time.time;
                charging.Remove(uid);
                chargeStart.Remove(uid);
            }
        }

        /// <summary>左键按住蓄力时，远端也要播放出拳预备姿势。</summary>
        public static bool IsCharging(ulong uid)
        {
            return charging.Contains(uid);
        }

        public static void SetCharging(ulong uid, bool state)
        {
            if (uid == 0uL)
            {
                return;
            }
            if (state)
            {
                charging.Add(uid);
                chargeStart[uid] = Time.time;
            }
            else
            {
                charging.Remove(uid);
                chargeStart.Remove(uid);
            }
        }

        /// <summary>远端蓄力已持续时间，用于同步蓄力特效。</summary>
        public static bool TryGetChargeElapsed(ulong uid, out float elapsed)
        {
            elapsed = 0f;
            if (!charging.Contains(uid))
            {
                return false;
            }
            if (chargeStart.TryGetValue(uid, out float start))
            {
                elapsed = Time.time - start;
            }
            return true;
        }

        public static bool TryGetPunchElapsed(ulong uid, out float elapsed)
        {
            elapsed = 0f;
            if (!punchStart.TryGetValue(uid, out float start))
            {
                return false;
            }
            elapsed = Time.time - start;
            if (elapsed >= PunchDuration)
            {
                punchStart.Remove(uid);
                return false;
            }
            return true;
        }

        /// <summary>锻炼加体力时置位，HUD 不再弹出额外的体力提示。</summary>
        public static bool SuppressEnergyNotify { get; set; }

        public static void ApplyTick(Unit unit)
        {
            // 每秒收益由房间设置的“老师”参数决定
            MaxBonus += WuFengRules.GetFloat(WuFengRules.ExerciseMaxPerTick, WuFengRules.DefaultExerciseMaxPerTick);
            SkillComponent skill = unit != null ? unit.GetComponent<SkillComponent>() : null;
            if (skill != null)
            {
                SuppressEnergyNotify = true;
                try
                {
                    skill.AddSkillEnergy(WuFengRules.GetFloat(WuFengRules.ExerciseEnergyPerTick,
                        WuFengRules.DefaultExerciseEnergyPerTick));
                }
                finally
                {
                    SuppressEnergyNotify = false;
                }
            }
        }

        /// <summary>切换学生外观（1~4 号原版样式），大肥鱼未安装时由本 mod 使用。</summary>
        public static void ApplyStudentAppearance(Unit unit, int index, bool broadcast)
        {
            if (unit == null || index < 1 || index > 4)
            {
                return;
            }
            RoleData role = unit.GetData<RoleData>();
            if (role != null)
            {
                role.NetData.BodyMeshIndex = index;
            }
            unit.RefreshBodyMesh();

            if (!broadcast || !MonoSingletonT<NetManager>.IsSingletonActive())
            {
                return;
            }
            SetNameResponse_S2C message = default;
            message.UID = BroadcastUid;
            message.Name = EncodeStudent(unit.UID, index);
            if (MonoSingletonT<NetManager>.Instance.IsHost())
            {
                MonoSingletonT<RoomManager>.Instance.BroadcastToAllExceptHost(message);
                return;
            }
            if (!NetworkClient.active)
            {
                return;
            }
            SetNameRequest_C2S request = default;
            request.UID = unit.UID;
            request.Name = message.Name;
            MonoSingletonT<RoomManager>.Instance.SendToServer(request);
        }

        private static string EncodeExercise(ulong uid, bool state)
        {
            return Magic + "X" + (state ? "1" : "0") + uid.ToString();
        }

        private static string EncodeTick(ulong uid)
        {
            return Magic + "P" + uid.ToString();
        }

        private static string EncodePunch(ulong uid)
        {
            return Magic + "A" + uid.ToString();
        }

        private static string EncodeCharge(ulong uid, bool state)
        {
            return Magic + "C" + (state ? "1" : "0") + uid.ToString();
        }

        private static string EncodeStudent(ulong uid, int index)
        {
            return Magic + "S" + index + uid.ToString();
        }

        public static string EncodeSharkFor(ulong uid, Vector3 dir)
        {
            return EncodeShark(uid, dir);
        }

        private static string EncodeShark(ulong uid, Vector3 dir)
        {
            int x = Mathf.RoundToInt(dir.x * 1000f);
            int y = Mathf.RoundToInt(dir.y * 1000f);
            int z = Mathf.RoundToInt(dir.z * 1000f);
            return Magic + "W" + x + "_" + y + "_" + z + "_" + uid.ToString();
        }

        private static string EncodeDroneHit(ulong droneUid, ulong attackerUid)
        {
            return Magic + "D" + droneUid.ToString() + "_" + attackerUid.ToString();
        }

        public static void RaiseSharkFired(ulong uid, Vector3 dir)
        {
            try
            {
                SharkFired?.Invoke(uid, dir);
            }
            catch (Exception ex)
            {
                Debug.LogWarning("[梁武锋] 播放远端杀鲸霸拳失败：" + ex.Message);
            }
        }

        /// <summary>本地放出鲸鱼后广播给其他玩家（只做视觉）。</summary>
        public static void NotifyShark(Unit unit, Vector3 dir)
        {
            if (unit == null)
            {
                return;
            }
            dir.y = 0f;
            if (dir.sqrMagnitude < 0.0001f)
            {
                dir = unit.transform.forward;
                dir.y = 0f;
            }
            dir.Normalize();
            if (!MonoSingletonT<NetManager>.IsSingletonActive())
            {
                return;
            }
            SetNameResponse_S2C message = default;
            message.UID = BroadcastUid;
            message.Name = EncodeShark(unit.UID, dir);
            if (MonoSingletonT<NetManager>.Instance.IsHost())
            {
                MonoSingletonT<RoomManager>.Instance.BroadcastToAllExceptHost(message);
                return;
            }
            if (!NetworkClient.active)
            {
                return;
            }
            SetNameRequest_C2S request = default;
            request.UID = unit.UID;
            request.Name = message.Name;
            MonoSingletonT<RoomManager>.Instance.SendToServer(request);
        }

        /// <summary>客户端击落无人机：房主代执行，单机直接执行。</summary>
        public static void NotifyDroneHit(Unit attacker, ulong droneUid)
        {
            if (attacker == null || droneUid == 0uL)
            {
                return;
            }
            if (!MonoSingletonT<NetManager>.IsSingletonActive())
            {
                WuFengDrone.ApplyHitRequest(droneUid, attacker.UID);
                return;
            }
            if (MonoSingletonT<NetManager>.Instance.IsHost())
            {
                WuFengDrone.ApplyHitRequest(droneUid, attacker.UID);
                return;
            }
            if (!NetworkClient.active)
            {
                return;
            }
            SetNameRequest_C2S request = default;
            request.UID = attacker.UID;
            request.Name = EncodeDroneHit(droneUid, attacker.UID);
            MonoSingletonT<RoomManager>.Instance.SendToServer(request);
        }

        public static void NotifyPunch(Unit unit)
        {
            if (unit == null)
            {
                return;
            }
            SetPunch(unit.UID);
            if (!MonoSingletonT<NetManager>.IsSingletonActive())
            {
                return;
            }
            SetNameResponse_S2C message = default;
            message.UID = BroadcastUid;
            message.Name = EncodePunch(unit.UID);
            if (MonoSingletonT<NetManager>.Instance.IsHost())
            {
                MonoSingletonT<RoomManager>.Instance.BroadcastToAllExceptHost(message);
                return;
            }
            if (!NetworkClient.active)
            {
                return;
            }
            SetNameRequest_C2S request = default;
            request.UID = unit.UID;
            request.Name = message.Name;
            MonoSingletonT<RoomManager>.Instance.SendToServer(request);
        }

        public static void NotifyCharge(Unit unit, bool state)
        {
            if (unit == null)
            {
                return;
            }
            SetCharging(unit.UID, state);
            if (!MonoSingletonT<NetManager>.IsSingletonActive())
            {
                return;
            }
            SetNameResponse_S2C message = default;
            message.UID = BroadcastUid;
            message.Name = EncodeCharge(unit.UID, state);
            if (MonoSingletonT<NetManager>.Instance.IsHost())
            {
                MonoSingletonT<RoomManager>.Instance.BroadcastToAllExceptHost(message);
                return;
            }
            if (!NetworkClient.active)
            {
                return;
            }
            SetNameRequest_C2S request = default;
            request.UID = unit.UID;
            request.Name = message.Name;
            MonoSingletonT<RoomManager>.Instance.SendToServer(request);
        }

        public static void NotifyExercise(Unit unit, bool state)
        {
            if (unit == null)
            {
                return;
            }
            SetExercise(unit.UID, state);
            if (!MonoSingletonT<NetManager>.IsSingletonActive())
            {
                return;
            }
            SetNameResponse_S2C message = default;
            message.UID = BroadcastUid;
            message.Name = EncodeExercise(unit.UID, state);
            if (MonoSingletonT<NetManager>.Instance.IsHost())
            {
                MonoSingletonT<RoomManager>.Instance.BroadcastToAllExceptHost(message);
                return;
            }
            if (!NetworkClient.active)
            {
                return;
            }
            SetNameRequest_C2S request = default;
            request.UID = unit.UID;
            request.Name = message.Name;
            MonoSingletonT<RoomManager>.Instance.SendToServer(request);
        }

        public static void NotifyTick(Unit unit)
        {
            if (unit == null)
            {
                return;
            }
            ApplyTick(unit);
            if (!MonoSingletonT<NetManager>.IsSingletonActive())
            {
                return;
            }
            SetNameResponse_S2C message = default;
            message.UID = BroadcastUid;
            message.Name = EncodeTick(unit.UID);
            if (MonoSingletonT<NetManager>.Instance.IsHost())
            {
                MonoSingletonT<RoomManager>.Instance.BroadcastToAllExceptHost(message);
                return;
            }
            if (!NetworkClient.active)
            {
                return;
            }
            SetNameRequest_C2S request = default;
            request.UID = unit.UID;
            request.Name = message.Name;
            MonoSingletonT<RoomManager>.Instance.SendToServer(request);
        }

        /// <summary>解析 mod 自定义消息。extra 用于 'D'（无人机 UID）。</summary>
        public static bool TryParsePacket(string name, out char kind, out ulong uid, out int value,
            out Vector3 dir, out ulong extra)
        {
            kind = '\0';
            uid = 0uL;
            value = 0;
            dir = Vector3.forward;
            extra = 0uL;
            if (string.IsNullOrEmpty(name) || !name.StartsWith(Magic, StringComparison.Ordinal) || name.Length < 5)
            {
                return false;
            }
            kind = name[3];
            int start = 4;
            if (kind == 'X' || kind == 'S' || kind == 'C')
            {
                char c = name[start];
                if (c < '0' || c > '9')
                {
                    return false;
                }
                value = c - '0';
                start++;
                return ulong.TryParse(name.Substring(start), out uid) && uid != 0uL;
            }
            if (kind == 'P' || kind == 'A')
            {
                return ulong.TryParse(name.Substring(start), out uid) && uid != 0uL;
            }
            if (kind == 'D')
            {
                string[] parts = name.Substring(start).Split('_');
                if (parts.Length != 2)
                {
                    return false;
                }
                if (!ulong.TryParse(parts[0], out extra) || extra == 0uL)
                {
                    return false;
                }
                return ulong.TryParse(parts[1], out uid) && uid != 0uL;
            }
            if (kind == 'W')
            {
                string[] parts = name.Substring(start).Split('_');
                if (parts.Length != 4)
                {
                    return false;
                }
                if (!int.TryParse(parts[0], out int x) || !int.TryParse(parts[1], out int y)
                    || !int.TryParse(parts[2], out int z))
                {
                    return false;
                }
                dir = new Vector3(x / 1000f, y / 1000f, z / 1000f);
                if (dir.sqrMagnitude < 0.000001f)
                {
                    dir = Vector3.forward;
                }
                dir.Normalize();
                return ulong.TryParse(parts[3], out uid) && uid != 0uL;
            }
            return false;
        }
    }

    [HarmonyPatch(typeof(RoomMessageHandler), "OnSetNameRequest")]
    internal static class PatchWuFengSetNameRequest
    {
        private const string Magic = "\u200B\u200B\u200B";

        private static bool Prefix(NetworkConnectionToClient connectionToClient, SetNameRequest_C2S request)
        {
            if (!WuFengSync.TryParsePacket(request.Name, out char kind, out ulong uid, out int value,
                    out Vector3 dir, out ulong extra))
            {
                return true;
            }
            RoomManager room = MonoSingletonT<RoomManager>.Instance;
            // 客户端消息里的 UID 就是它当前扮演单位的 UID，切换身份后改名通道的映射可能还没刷新
            ulong sender = uid;
            if (sender == 0uL && room != null)
            {
                sender = room.GetPlayerUIDByConnection(connectionToClient);
            }
            if (sender == 0uL)
            {
                return false;
            }
            Unit senderUnit = MonoSingletonT<UnitManager>.Instance.GetUnitByUID(sender);

            if (kind == 'X')
            {
                WuFengSync.SetExercise(sender, value == 1);
            }
            else if (kind == 'P')
            {
                WuFengSync.MarkExerciseTick(sender);
                WuFengSync.ApplyTick(senderUnit);
            }
            else if (kind == 'S')
            {
                WuFengSync.ApplyStudentAppearance(senderUnit, value, broadcast: false);
            }
            else if (kind == 'A')
            {
                WuFengSync.SetPunch(sender);
            }
            else if (kind == 'C')
            {
                WuFengSync.SetCharging(sender, value == 1);
            }
            else if (kind == 'D')
            {
                // 客户端击落无人机的请求，由房主执行
                WuFengDrone.ApplyHitRequest(extra, uid);
                return false;
            }
            else if (kind == 'W')
            {
                // 客户端放出杀鲸霸拳：房主本地也播放一份，然后转发给其他客户端
                WuFengSync.RaiseSharkFired(sender, dir);
            }

            SetNameResponse_S2C message = default;
            message.UID = ulong.MaxValue;
            if (kind == 'P')
            {
                message.Name = Magic + "P" + sender.ToString();
            }
            else if (kind == 'A')
            {
                message.Name = Magic + "A" + sender.ToString();
            }
            else if (kind == 'W')
            {
                message.Name = WuFengSync.EncodeSharkFor(sender, dir);
            }
            else
            {
                message.Name = Magic + kind + value + sender.ToString();
            }
            room.BroadcastToAllExcept(message, connectionToClient);
            return false;
        }

    }

    [HarmonyPatch(typeof(RoomMessageHandler), "OnSetNameResponse")]
    internal static class PatchWuFengSetNameResponse
    {
        private static bool Prefix(SetNameResponse_S2C response)
        {
            string name = response.Name;
            if (!WuFengSync.TryParsePacket(name, out char kind, out ulong uid, out int value,
                    out Vector3 dir, out ulong extra))
            {
                // 不是本 mod 的消息：完全交回原版处理
                bool ours = !string.IsNullOrEmpty(name) && name.StartsWith("\u200B\u200B\u200B", StringComparison.Ordinal);
                return !ours;
            }
            Unit unit = MonoSingletonT<UnitManager>.IsSingletonActive()
                ? MonoSingletonT<UnitManager>.Instance.GetUnitByUID(uid)
                : null;
            if (kind == 'X')
            {
                WuFengSync.SetExercise(uid, value == 1);
            }
            else if (kind == 'P')
            {
                WuFengSync.MarkExerciseTick(uid);
                WuFengSync.ApplyTick(unit);
            }
            else if (kind == 'S')
            {
                WuFengSync.ApplyStudentAppearance(unit, value, broadcast: false);
            }
            else if (kind == 'A')
            {
                WuFengSync.SetPunch(uid);
            }
            else if (kind == 'C')
            {
                WuFengSync.SetCharging(uid, value == 1);
            }
            else if (kind == 'W')
            {
                WuFengSync.RaiseSharkFired(uid, dir);
            }
            else if (kind == 'D')
            {
                // 不应出现，忽略
            }
            return false;
        }
    }

    /// <summary>体力上限提升：所有读取老师体力上限的地方都加上累计加成。</summary>
    [HarmonyPatch(typeof(TeacherSetting), "get_maxSkillEnergy")]
    internal static class PatchWuFengMaxEnergy
    {
        private static void Postfix(ref float __result)
        {
            __result += WuFengSync.MaxBonus;
        }
    }

    /// <summary>
    /// 新一局开始（还未抽老师/备课）时清空锻炼累计的体力上限，
    /// ApplyClassroomState 在房主和客户端都会执行，保证双方同步重置；
    /// 开始上课（Classing）时不再重置。
    /// </summary>
    [HarmonyPatch(typeof(ClassroomManager), "ApplyClassroomState")]
    internal static class PatchWuFengResetRound
    {
        private static void Prefix(ClassroomManager __instance, out EClassroomState __state)
        {
            __state = __instance != null ? __instance.curState : (EClassroomState)(-1);
        }

        private static void Postfix(EClassroomState newState, EClassroomState __state)
        {
            if (newState == EClassroomState.BeforeClass && __state != EClassroomState.BeforeClass)
            {
                WuFengSync.ResetRoundBonus();
            }
        }
    }
}
