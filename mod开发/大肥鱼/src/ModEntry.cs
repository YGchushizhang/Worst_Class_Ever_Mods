using System.Collections.Generic;
using System.IO;
using HarmonyLib;
using Mirror;
using MultiRoleKey;
using UnityEngine;
using WorstClassEver.ModAPI;

namespace FatFishStudent
{
    public sealed class ModEntry : IMod
    {
        public const int StudentNpcUnitId = 2002;
        public const int StudentPlayerUnitId = 2001;
        public const int FatFishUnitId = 2101;

        /// <summary>向核心注册的学生类型 ID，老师技能按它匹配。</summary>
        public const string Kind = "fatfish";

        public static ModEntry Instance { get; private set; }

        public void OnLoad(ModContext context)
        {
            Instance = this;
            string vrmPath = Path.Combine(context.ModDirectory, "model.vrm");
            VrmAssets.Configure(vrmPath);

            // 学生 mod 只注册自己的类型、外观与开局替换规则，开局分配由核心统一执行
            Core.RegisterStudentType(Kind, "大肥鱼", new[] { "大肥鱼", "肥鱼" }, new[] { FatFishUnitId });
            Core.RegisterReplaceRule(Kind, 12f);

            Harmony harmony = new Harmony("worstclassever.fatfishstudent");
            harmony.PatchAll(typeof(ModEntry).Assembly);

            GameObject watcher = new GameObject("FatFishStudentWatcher");
            Object.DontDestroyOnLoad(watcher);
            watcher.AddComponent<FatFishWatcher>();

            context.Log("大肥鱼学生类型已加载，模型：" + vrmPath + "；切换由核心「多角色切换键」统一调度");
        }

        /// <summary>上课倒计时未结束时才允许切换形象。</summary>
        public static bool CanToggleAppearance()
        {
            if (!MonoSingletonT<ClassroomManager>.IsSingletonActive())
            {
                return true;
            }
            return MonoSingletonT<ClassroomManager>.Instance.curState != EClassroomState.Classing;
        }
    }

    /// <summary>
    /// 大肥鱼判定交给核心统一分配，各学生 mod 的开局替换规则互不覆盖。
    /// </summary>
    [HarmonyPatch(typeof(UnitManager), "CreateUnitNetData")]
    internal static class PatchCreateUnitNetData
    {
        private static void Postfix(ref UnitDataNet __result)
        {
            if (__result.ID != ModEntry.StudentNpcUnitId || __result.UID == 0uL)
            {
                return;
            }
            if (cfg.Tables.TbUnit == null || cfg.Tables.TbUnit.GetOrDefault(ModEntry.FatFishUnitId) == null)
            {
                return;
            }
            if (!string.Equals(Core.GetStudentKind(__result.UID, __result.ID, (int)EUnitSubType.Student_NPC), ModEntry.Kind))
            {
                return;
            }
            __result.ID = ModEntry.FatFishUnitId;
        }
    }

    /// <summary>
    /// 服务端拦截改名请求：识别到 mod 编码后不真正改名，只把形象状态广播给其他玩家。
    /// </summary>
    [HarmonyPatch(typeof(RoomMessageHandler), "OnSetNameRequest")]
    internal static class PatchSetNameRequest
    {
        private static bool Prefix(NetworkConnectionToClient connectionToClient, SetNameRequest_C2S request)
        {
            if (!FishSync.TryDecodeAppearance(request.Name, out ulong uid, out int code))
            {
                return true;
            }

            if (!ModEntry.CanToggleAppearance())
            {
                FishSync.Log("上课中，已忽略形象切换请求");
                return false;
            }

            RoomManager room = MonoSingletonT<RoomManager>.Instance;
            ulong sender = room.GetPlayerUIDByConnection(connectionToClient);
            if (sender == 0uL)
            {
                sender = uid;
            }

            FishSync.Set(sender, code);
            SetNameResponse_S2C message = default(SetNameResponse_S2C);
            message.UID = FishSync.BroadcastUid;
            message.Name = FishSync.EncodeAppearance(sender, code);
            room.BroadcastToAllExcept(message, connectionToClient);
            FishSync.Log("已同步玩家 " + sender + " 的形象：" + FishSync.Describe(code));
            return false;
        }
    }

    /// <summary>
    /// 客户端拦截改名响应：识别为 mod 编码后只更新形象状态，不改名字。
    /// </summary>
    [HarmonyPatch(typeof(RoomMessageHandler), "OnSetNameResponse")]
    internal static class PatchSetNameResponse
    {
        private static bool Prefix(SetNameResponse_S2C response)
        {
            if (!FishSync.IsModMessage(response.Name))
            {
                return true;
            }

            if (FishSync.TryDecodeAppearance(response.Name, out ulong uid, out int code))
            {
                FishSync.Set(uid, code);
            }
            else
            {
                FishSync.TryApplyAll(response.Name);
            }
            return false;
        }
    }

    public sealed class FatFishWatcher : MonoBehaviour
    {
        private float nextCheck;
        private float nextPlayerScan;
        private readonly HashSet<ulong> knownPlayers = new HashSet<ulong>();

        /// <summary>当前单位应有的外观编号：5 大肥鱼，1~4 原版外观（同步用），0 交给游戏决定。</summary>
        internal static int DesiredCode(Unit unit)
        {
            if (unit == null || unit.UnitTable == null)
            {
                return 0;
            }
            int subType = unit.UnitTable.SubType;
            if (subType != (int)EUnitSubType.Student && subType != (int)EUnitSubType.Student_NPC)
            {
                return 0;
            }
            if (string.Equals(Core.GetStudentKind(unit), ModEntry.Kind))
            {
                return FishSync.FishCode;
            }
            int code;
            if (FishSync.TryGet(unit.UID, out code))
            {
                return code;
            }
            return 0;
        }

        private static Transform GetRole00(Unit unit)
        {
            ObjectModel model = unit?.model;
            if (model == null)
            {
                return null;
            }
            return model.transform.Find("role00");
        }

        /// <summary>按需要挂上或维持肥鱼外观；游戏刷新身体后调用可立即压掉原版部件。</summary>
        internal static void SyncFishVisual(Unit unit)
        {
            if (unit == null || !unit.isActived || DesiredCode(unit) != FishSync.FishCode)
            {
                return;
            }
            Transform role00 = GetRole00(unit);
            if (role00 == null)
            {
                return;
            }

            Transform visual = role00.Find("FatFishModel");
            if (visual == null)
            {
                if (role00.Find("Role00/Root") != null)
                {
                    FatFishVisual.TryAttach(role00, unit.isLocalPlayer);
                }
                return;
            }

            FatFishVisual component = visual.GetComponent<FatFishVisual>();
            if (component != null)
            {
                component.SyncOwnerVisibility(unit.isLocalPlayer);
                component.KeepHidden();
            }
        }

        /// <summary>把单位的外观切成指定编号。</summary>
        public static void ApplyAppearance(Unit unit, int code)
        {
            Transform role00 = GetRole00(unit);
            if (role00 == null)
            {
                return;
            }

            if (code == FishSync.FishCode)
            {
                SyncFishVisual(unit);
                return;
            }

            RoleData role = unit.GetData<RoleData>();
            if (role == null)
            {
                // 外观数据未就绪时先不动，等下一轮
                return;
            }
            FatFishVisual.Detach(role00);
            // 0 表示交还游戏，保留当前原版外观编号
            if (code >= 1 && code <= FishSync.VanillaCodeCount && role.NetData.BodyMeshIndex != code)
            {
                role.NetData.BodyMeshIndex = code;
            }
            // 交给游戏恢复唯一一套原版模型，避免多套部件同时激活
            unit.RefreshBodyMesh();
        }

        /// <summary>当前实际显示的原版样式编号，优先看当前激活的部件。</summary>
        private static int CurrentVanillaIndex(Unit unit)
        {
            Transform role00 = GetRole00(unit);
            if (role00 != null)
            {
                for (int i = 1; i <= FishSync.VanillaCodeCount; i++)
                {
                    Transform part = role00.Find("Body" + i);
                    if (part != null && part.gameObject.activeSelf)
                    {
                        return i;
                    }
                }
            }
            RoleData role = unit.GetData<RoleData>();
            int index = role != null ? role.NetData.BodyMeshIndex : 1;
            return index >= 1 && index <= FishSync.VanillaCodeCount ? index : 1;
        }

        /// <summary>
        /// 6/8 层进入课堂流程后游戏会强制换成教室服装，此时不要再覆盖，
        /// 否则会不停地与 RefreshBodyMesh 互相刷新。
        /// </summary>
        private static bool ClassroomOverridesAppearance()
        {
            if (!MonoSingletonT<ClassroomManager>.IsSingletonActive())
            {
                return false;
            }
            ClassroomManager manager = MonoSingletonT<ClassroomManager>.Instance;
            return (manager.currentFloor == 6 || manager.currentFloor == 8) && manager.curState != EClassroomState.BeforeClass;
        }

        /// <summary>核心切换学生外观时，把本地玩家切到大肥鱼或恢复原版。</summary>
        private static void OnSwitchAppearance(string typeId)
        {
            if (!MonoSingletonT<UnitManager>.IsSingletonActive())
            {
                return;
            }
            Unit local = MonoSingletonT<UnitManager>.Instance.localPlayer;
            if (local == null || !local.isActived || local.IsDead || !local.IsStudent)
            {
                return;
            }
            int code;
            if (string.Equals(typeId, ModEntry.Kind, System.StringComparison.Ordinal))
            {
                code = FishSync.FishCode;
            }
            else if (Core.IsVanillaAppearance(typeId))
            {
                // 核心已经把本地外观切成原版套数，这里同步给其他玩家
                code = Core.VanillaIndex(typeId);
            }
            else
            {
                code = 0;
            }
            FishSync.Set(local.UID, code);
            ApplyAppearance(local, code);
            BroadcastAppearance(local, code);
            FishSync.Log("自己的形象已切换为：" + FishSync.Describe(code));
        }

        /// <summary>把本地玩家的外观状态同步给其他玩家。</summary>
        private static void BroadcastAppearance(Unit local, int code)
        {
            if (!MonoSingletonT<NetManager>.IsSingletonActive())
            {
                return;
            }
            SetNameResponse_S2C response = default;
            response.UID = FishSync.BroadcastUid;
            response.Name = FishSync.EncodeAppearance(local.UID, code);

            RoomManager room = MonoSingletonT<RoomManager>.Instance;
            if (MonoSingletonT<NetManager>.Instance.IsHost())
            {
                room.BroadcastToAllExceptHost(response);
                return;
            }
            if (!NetworkClient.active)
            {
                return;
            }
            SetNameRequest_C2S request = default;
            request.UID = local.UID;
            request.Name = response.Name;
            room.SendToServer(request);
        }

        /// <summary>Host 发现新玩家时，把所有玩家的当前形象广播一次，保证新加入者看到的一致。</summary>
        private void SyncPlayersIfHost()
        {
            if (!MonoSingletonT<NetManager>.IsSingletonActive() || !MonoSingletonT<NetManager>.Instance.IsHost())
            {
                knownPlayers.Clear();
                return;
            }
            Room room = MonoSingletonT<RoomManager>.Instance.CurrentRoom;
            if (room == null)
            {
                return;
            }
            Dictionary<ulong, Unit> players = room.GetPlayers();
            if (players == null)
            {
                return;
            }

            // 只保留当前房间里仍然存在的玩家，避免切身份产生的旧 UID 越积越多，
            // 一次性广播上百条形象数据导致客户端超时/掉线。
            var active = new HashSet<ulong>();
            bool foundNew = false;
            foreach (KeyValuePair<ulong, Unit> pair in players)
            {
                if (pair.Value == null || !pair.Value.isPlayer || !pair.Value.isActived)
                {
                    continue;
                }
                active.Add(pair.Key);
                if (!knownPlayers.Contains(pair.Key))
                {
                    foundNew = true;
                }
            }
            knownPlayers.RemoveWhere(uid => !active.Contains(uid));
            foreach (ulong uid in active)
            {
                knownPlayers.Add(uid);
            }
            if (!foundNew)
            {
                return;
            }

            SetNameResponse_S2C message = default(SetNameResponse_S2C);
            message.UID = FishSync.BroadcastUid;
            message.Name = FishSync.EncodeAll(active);
            MonoSingletonT<RoomManager>.Instance.BroadcastToAllExceptHost(message);
            FishSync.Log("已向新玩家同步 " + active.Count + " 个玩家的形象");
        }

        private void OnEnable()
        {
            // 核心「多角色切换键」统一广播学生外观切换
            MsgCenter.Register<string>(Core.StudentAppearanceMessage, OnSwitchAppearance);
        }

        private void Update()
        {
            if (Time.unscaledTime >= nextPlayerScan)
            {
                nextPlayerScan = Time.unscaledTime + 1f;
                SyncPlayersIfHost();
            }

            if (Time.unscaledTime < nextCheck)
            {
                return;
            }
            nextCheck = Time.unscaledTime + 0.1f;

            if (!MonoSingletonT<UnitManager>.IsSingletonActive())
            {
                return;
            }

            var units = MonoSingletonT<UnitManager>.Instance.unitsDict;
            if (units == null)
            {
                return;
            }

            foreach (var pair in units)
            {
                Unit unit = pair.Value;
                if (unit == null || unit.IsDead || !unit.isActived)
                {
                    continue;
                }

                if (unit.UnitTable == null)
                {
                    continue;
                }

                Transform role00 = GetRole00(unit);
                if (role00 == null)
                {
                    continue;
                }

                // 学生玩家：显式选择（含联机同步结果）优先，否则回落到 UID 哈希；
                // 学生 NPC：只按 UID 哈希。
                int desired = DesiredCode(unit);

                if (desired == FishSync.FishCode)
                {
                    SyncFishVisual(unit);
                    continue;
                }

                if (desired >= 1)
                {
                    // 指定原版样式：先移除肥鱼，再让游戏显示出唯一一套目标样式
                    if (role00.Find("FatFishModel") != null)
                    {
                        FatFishVisual.Remove(unit);
                        continue;
                    }
                    if (ClassroomOverridesAppearance())
                    {
                        continue;
                    }
                    Transform body = role00.Find("Body" + desired);
                    if (body == null || !body.gameObject.activeSelf)
                    {
                        ApplyAppearance(unit, desired);
                    }
                    continue;
                }

                // 0：交还给游戏，按当前外观索引恢复原版模型
                if (role00.Find("FatFishModel") != null)
                {
                    FatFishVisual.Remove(unit);
                }
            }
        }
    }

    /// <summary>游戏刷新身体/换装后立即重新隐藏原版部件，避免课堂流程里与肥鱼重叠。</summary>
    [HarmonyPatch(typeof(Unit), "RefreshBodyMesh")]
    internal static class PatchRefreshBodyMesh
    {
        private static void Postfix(Unit __instance)
        {
            FatFishWatcher.SyncFishVisual(__instance);
        }
    }
}
