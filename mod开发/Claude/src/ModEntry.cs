using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using Mirror;
using MultiRoleKey;
using UnityEngine;
using WorstClassEver.ModAPI;

namespace ClaudeMod
{
    public sealed class ModEntry : IMod
    {
        /// <summary>自定义老师单位编号（tbunit 覆盖表里新增）。</summary>
        public const int UnitId = 1004;

        /// <summary>向「多角色切换键」注册老师类型的消息 ID。</summary>
        private const int RegisterTeacherMessage = 8902;

        public static ModEntry Instance { get; private set; }

        public void OnLoad(ModContext context)
        {
            Instance = this;
            ClaudeAssets.Configure(context.ModDirectory);
            // 启动时预加载，避免第一次切到 Claude 时才解析模型和贴图导致卡顿
            ClaudeAssets.Acquire();

            Harmony harmony = new Harmony("worstclassever.claude");
            harmony.PatchAll(typeof(ModEntry).Assembly);

            GameObject watcher = new GameObject("ClaudeWatcher");
            UnityEngine.Object.DontDestroyOnLoad(watcher);
            watcher.AddComponent<ClaudeWatcher>();

            // 切换键的轮换逻辑由前置统一执行，这里只登记自己的老师类型与技能
            MsgCenter.Broadcast(RegisterTeacherMessage, UnitId);
            Core.RegisterSkill(ClaudeSkill.SkillId, "封号", UnitId,
                ClaudeSkill.DefaultEnergy, ClaudeSkill.DefaultCooldown);

            context.Log("Claude 老师已加载：左键粉笔、右键「封号」击晕同模型学生；切换由「多角色切换键」统一管理");
        }
    }

    /// <summary>每 0.25 秒把 Claude 模型挂到对应单位上，并移除其他单位上的残留。</summary>
    public sealed class ClaudeWatcher : MonoBehaviour
    {
        private float nextCheck;

        private void Update()
        {
            if (Time.unscaledTime < nextCheck)
            {
                return;
            }
            nextCheck = Time.unscaledTime + 0.25f;
            if (!MonoSingletonT<UnitManager>.IsSingletonActive())
            {
                return;
            }
            Dictionary<ulong, Unit> units = MonoSingletonT<UnitManager>.Instance.unitsDict;
            if (units == null)
            {
                return;
            }
            foreach (KeyValuePair<ulong, Unit> pair in units)
            {
                Unit unit = pair.Value;
                if (unit == null || !unit.isActived || unit.model == null)
                {
                    continue;
                }
                try
                {
                    RefreshUnit(unit);
                }
                catch (Exception ex)
                {
                    Debug.LogError("[Claude] 同步模型失败：" + ex);
                }
            }
        }

        private static void RefreshUnit(Unit unit)
        {
            ClaudeSkin skin = unit.model.GetComponent<ClaudeSkin>();
            if (unit.ID != ModEntry.UnitId)
            {
                if (skin != null)
                {
                    skin.Dispose();
                }
                return;
            }
            if (skin != null && (!skin.BelongsTo(unit) || !skin.IsValid()))
            {
                skin.Dispose();
                skin = null;
            }
            if (skin == null)
            {
                skin = ClaudeSkin.Attach(unit, unit.model);
            }
            if (skin != null)
            {
                skin.SyncOwner(unit);
                skin.KeepHidden();
            }
        }
    }

    /// <summary>原版只允许 1001/1002 切换身份，这里放行 1004。</summary>
    [HarmonyPatch(typeof(ClassroomManager), "CanChangeIdentify")]
    internal static class PatchCanChangeIdentify
    {
        private static void Postfix(Unit player, int targetID, ref bool __result)
        {
            if (__result || player == null || !player.IsTeacher || !player.isActived
                || player.IsDead || player.IsStun || player.CurrentCatchUnit != null)
            {
                return;
            }
            if (targetID != ModEntry.UnitId)
            {
                return;
            }
            if (!MonoSingletonT<ClassroomManager>.IsSingletonActive())
            {
                __result = true;
                return;
            }
            if (MonoSingletonT<ClassroomManager>.Instance.curState != EClassroomState.Classing)
            {
                __result = true;
            }
        }
    }

    /// <summary>
    /// 游戏对 1001/1002 玩家单位不广播 UnitBorn（改由身份切换消息创建单位）。
    /// 1004 必须同样跳过，否则客户端会先建好该 UID 再收到切换响应导致断线。
    /// </summary>
    [HarmonyPatch(typeof(UnitManager), "SendUnitBornMessage")]
    internal static class PatchSkipClaudeBorn
    {
        private static bool Prefix(UnitDataNet data)
        {
            return data.ID != ModEntry.UnitId;
        }
    }

    /// <summary>原版只允许 1001/1002，这里放行 1004 并复用原版切身份流程。</summary>
    [HarmonyPatch(typeof(RoomMessageHandler), "ChangePlayerIdentifyOnServer")]
    internal static class PatchChangeIdentifyOnServer
    {
        private static readonly MethodInfo OnIdentifyResponse =
            AccessTools.Method(typeof(RoomMessageHandler), "OnPlayerChangeIdentifyResponse");

        private static bool Prefix(RoomMessageHandler __instance, Unit unit, bool isTeacher, Vector3 overridePos, int teacherID, ref Unit __result)
        {
            if (teacherID != ModEntry.UnitId)
            {
                return true;
            }
            if (!NetRuntime.IsServer || unit == null || !unit.isPlayer || !unit.isActived)
            {
                __result = null;
                return false;
            }
            Room room = MonoSingletonT<RoomManager>.Instance.CurrentRoom;
            if (room == null || !room.GetPlayers().ContainsKey(unit.UID))
            {
                __result = null;
                return false;
            }

            NetworkConnectionToClient connection = MonoSingletonT<RoomManager>.Instance.GetConnectByPlayerUID(unit.UID);
            if (unit.IsTeacher && unit.ID == ModEntry.UnitId)
            {
                __result = unit;
                return false;
            }

            RoleData role = unit.GetData<RoleData>();
            UnitDataNet oldNetData = role.NetData;
            string playerID = role.PlayerID;
            string playerName = unit.GetPlayerUnitName();
            TransformData transformData = unit.GetData<TransformData>();
            Vector3 position = unit.transform != null ? unit.Position : (transformData?.Position ?? oldNetData.Position);
            Vector3 rotation = unit.transform != null ? unit.Rotation : (transformData?.Rotation ?? oldNetData.Rotation);

            Unit created = MonoSingletonT<UnitManager>.Instance.CreatePlayerDirectly(ModEntry.UnitId,
                overridePos == Vector3.zero ? position : overridePos, unit.isLocal,
                delegate (ref UnitDataNet data)
                {
                    data.BodyMeshIndex = UnityEngine.Random.Range(1, 5);
                    data.LastArrivedFloor = oldNetData.LastArrivedFloor;
                    data.HasArrivedFloor = oldNetData.HasArrivedFloor;
                    data.SteamID = oldNetData.SteamID;
                    data.Name = playerName;
                }, rotation, 0uL);
            if (created == null)
            {
                __result = null;
                return false;
            }
            created.GetData<RoleData>().PlayerID = playerID;
            room.ChangeLinkedPlayerUnit(connection, unit, created);
            unit.SyncBack();

            PlayerChangeIdentifyResponse_S2C response = default;
            response.netData = created.GetData<RoleData>().NetData;
            response.isTeacher = isTeacher;
            if (connection != null)
            {
                connection.Send(response);
            }
            else if (OnIdentifyResponse != null)
            {
                try
                {
                    OnIdentifyResponse.Invoke(__instance, new object[] { response });
                }
                catch (Exception ex)
                {
                    Debug.LogError("[Claude] 本地切身份回调失败：" + ex);
                }
            }

            OtherPlayerChangeIdentifyResponse_S2C others = default;
            others.netData = created.GetData<RoleData>().NetData;
            others.isTeacher = isTeacher;
            MonoSingletonT<RoomManager>.Instance.BroadcastToAllExcept(others, connection);
            MonoSingletonT<RoomManager>.Instance.PublishRoomSettings();

            __result = created;
            return false;
        }
    }

    /// <summary>老师衣柜追加「变身为 Claude」选项（切换键被梁武锋占用时的入口）。</summary>
    [HarmonyPatch(typeof(Cabinet_TeacherComponent), "GetInterectShow")]
    internal static class PatchCabinetTeacherShow
    {
        private static void Postfix(ref List<InterectData> interectDatas)
        {
            Unit localPlayer = MonoSingletonT<UnitManager>.IsSingletonActive()
                ? MonoSingletonT<UnitManager>.Instance.localPlayer
                : null;
            if (localPlayer == null || !localPlayer.IsTeacher)
            {
                return;
            }
            if (interectDatas == null)
            {
                interectDatas = new List<InterectData>();
            }
            foreach (InterectData item in interectDatas)
            {
                if (item.cmdType == eCmdType.Interect3)
                {
                    return;
                }
            }
            interectDatas.Add(new InterectData(eCmdType.Interect3, "变身为 Claude"));
        }
    }

    [HarmonyPatch(typeof(Cabinet_TeacherComponent), "Interect")]
    internal static class PatchCabinetTeacherInterect
    {
        private static bool Prefix(eCmdType cmdType, eClickType eClickType)
        {
            if (cmdType != eCmdType.Interect3 || eClickType != eClickType.Down)
            {
                return true;
            }
            MonoSingletonT<RoomManager>.Instance.ChangeIdentify(isTeacher: true, ModEntry.UnitId);
            return false;
        }
    }

    /// <summary>右键黑板擦换成 Claude 的「点名」技能。</summary>
    [HarmonyPatch(typeof(SkillComponent), "ThrowEraser")]
    internal static class PatchClaudeSkill
    {
        private static bool Prefix(SkillComponent __instance)
        {
            Unit owner = __instance != null ? __instance.owner : null;
            if (owner == null || owner.ID != ModEntry.UnitId)
            {
                return true;
            }
            ClaudeSkill.Cast(owner, __instance);
            return false;
        }
    }

    /// <summary>右下角右键技能提示改为「封号」。</summary>
    [HarmonyPatch(typeof(GuideKeyItemPanel), "AddHint", typeof(string), typeof(bool), typeof(string))]
    internal static class PatchClaudeGuideHint
    {
        private static void Prefix(ref string action, ref bool longPress, ref string name)
        {
            if (action != "UseItem2" || !IsLocalClaudeTeacher())
            {
                return;
            }
            name = "封号";
            longPress = false;
        }

        private static bool IsLocalClaudeTeacher()
        {
            if (!MonoSingletonT<UnitManager>.IsSingletonActive())
            {
                return false;
            }
            Unit local = MonoSingletonT<UnitManager>.Instance.localPlayer;
            return local != null && local.ID == ModEntry.UnitId && local.IsTeacher;
        }
    }
}
