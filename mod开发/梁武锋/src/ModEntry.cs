﻿﻿﻿﻿﻿﻿﻿using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using Mirror;
using UnityEngine;
using UnityEngine.UI;
using WorstClassEver.ModAPI;

namespace LiangWufeng
{
    public sealed class ModEntry : IMod
    {
        /// <summary>自定义老师单位编号（tbunit 覆盖表里新增）。</summary>
        public const int UnitId = 1003;

        public static ModEntry Instance { get; private set; }

        public void OnLoad(ModContext context)
        {
            Instance = this;
            WuFengAssets.Configure(context.ModDirectory);
            WuFengVfxAssets.Configure(context.ModDirectory);
            WuFengVfxAssets.Ensure();
            WuFengRules.Install();

            Harmony harmony = new Harmony("worstclassever.liangwufeng");
            harmony.PatchAll(typeof(ModEntry).Assembly);

            GameObject watcher = new GameObject("LiangWufengWatcher");
            UnityEngine.Object.DontDestroyOnLoad(watcher);
            watcher.AddComponent<WuFengWatcher>();
            watcher.AddComponent<WuFengCameraEffect>();
            watcher.AddComponent<WuFengVfxRunner>();
            WuFengHotkey.Register();

            context.Log("梁武锋老师已加载：普攻挥拳（蓄力 3 秒放杀鲸霸拳）、锻炼俯卧撑；切换键由前置「多角色切换键」管理");
        }
    }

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
            if (targetID != 1001 && targetID != 1002 && targetID != ModEntry.UnitId)
            {
                return;
            }
            if (!MonoSingletonT<ClassroomManager>.IsSingletonActive())
            {
                __result = true;
                return;
            }
            EClassroomState state = MonoSingletonT<ClassroomManager>.Instance.curState;
            if (state != EClassroomState.Classing)
            {
                __result = true;
            }
        }
    }

    /// <summary>
    /// 游戏对 1001/1002 玩家单位不广播 UnitBorn（改由身份切换消息创建单位）。
    /// 1003 必须同样跳过：否则客户端会先按 UnitBorn 建好该 UID，
    /// 再收到身份切换响应时判定 UID 冲突并直接断开连接。
    /// </summary>
    [HarmonyPatch(typeof(UnitManager), "SendUnitBornMessage")]
    internal static class PatchSkipWuFengBorn
    {
        private static bool Prefix(UnitDataNet data)
        {
            return data.ID != ModEntry.UnitId;
        }
    }

    /// <summary>原版只允许 1001/1002，这里放行 1003 并复用原版切身份流程。</summary>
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
                    Debug.LogError("[梁武锋] 本地切身份回调失败：" + ex);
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

    /// <summary>男老师衣柜追加「变身为梁武锋」选项。</summary>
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
                if (item.cmdType == eCmdType.Interect2)
                {
                    return;
                }
            }
            interectDatas.Add(new InterectData(eCmdType.Interect2, "变身为梁武锋"));
        }
    }

    [HarmonyPatch(typeof(Cabinet_TeacherComponent), "Interect")]
    internal static class PatchCabinetTeacherInterect
    {
        private static bool Prefix(eCmdType cmdType, eClickType eClickType)
        {
            if (cmdType != eCmdType.Interect2 || eClickType != eClickType.Down)
            {
                return true;
            }
            MonoSingletonT<RoomManager>.Instance.ChangeIdentify(isTeacher: true, ModEntry.UnitId);
            return false;
        }
    }

    /// <summary>梁武锋的 HUD：隐藏原版粉笔/黑板擦技能栏，体力显示改为“当前/上限”。</summary>
    [HarmonyPatch(typeof(UIBattleMainView), "OnSkillEnergyChanged")]
    internal static class PatchWuFengHud
    {
        private static void Postfix(UIBattleMainView __instance)
        {
            Unit local = MonoSingletonT<UnitManager>.IsSingletonActive()
                ? MonoSingletonT<UnitManager>.Instance.localPlayer
                : null;
            WuFengHudConfig.Apply(__instance, local);
        }
    }

    /// <summary>
    /// 把梁武锋的「挥拳 / 锻炼」接入右下角技能栏：
    /// 复用原版技能槽，改成技能名 + 左/右键提示，并隐藏原版老师的技能图标。
    /// </summary>
    internal static class WuFengHudConfig
    {
        public static void Apply(UIBattleMainView view, Unit local)
        {
            // 原版老师的技能提示由 GuideKeyItemPanel 显示，这里只负责体力数字；
            // 不再主动打开 SkillContainer，避免多出原版没有的 UI。
            if (view == null || local == null || local.ID != ModEntry.UnitId || view.EnergyCountText == null)
            {
                return;
            }
            SkillComponent skill = local.GetComponent<SkillComponent>();
            if (skill != null)
            {
                view.EnergyCountText.text = skill.currentSkillEnergy.ToString("F0") + "/"
                    + WuFengSync.MaxEnergy.ToString("F0");
            }
        }
    }

    /// <summary>把右下角原版「粉笔 / 黑板擦」提示替换为梁武锋的「挥拳 / 锻炼」。</summary>
    [HarmonyPatch(typeof(GuideKeyItemPanel), "AddHint", typeof(string), typeof(bool), typeof(string))]
    internal static class PatchWuFengGuideHint
    {
        private static void Prefix(ref string action, ref bool longPress, ref string name)
        {
            if (!WuFengLocal.IsLocalWuFengTeacher())
            {
                return;
            }
            if (action == "UseItem")
            {
                name = "挥拳";
                longPress = false;
            }
            else if (action == "UseItem2")
            {
                name = "锻炼";
                longPress = true;
            }
        }
    }

    /// <summary>隐藏右侧技能提示里原版黑板擦的冷却条（梁武锋不使用原版右键技能）。</summary>
    [HarmonyPatch(typeof(GuideKeyItem), "Update")]
    internal static class PatchWuFengGuideCooldown
    {
        private static readonly FieldInfo FillField = AccessTools.Field(typeof(GuideKeyItem), "rightSkillFill");
        private static readonly FieldInfo DataField = AccessTools.Field(typeof(GuideKeyItem), "data");

        private static void Postfix(GuideKeyItem __instance)
        {
            if (!WuFengLocal.IsLocalWuFengTeacher() || __instance == null)
            {
                return;
            }
            object data = DataField?.GetValue(__instance);
            if (data == null)
            {
                return;
            }
            FieldInfo actionKeyField = data.GetType().GetField("ActionKey");
            if (actionKeyField == null || (actionKeyField.GetValue(data) as string) != "UseItem2")
            {
                return;
            }
            Image fill = FillField?.GetValue(__instance) as Image;
            if (fill != null && fill.transform.parent != null)
            {
                fill.transform.parent.gameObject.SetActive(false);
            }
        }
    }

    /// <summary>
    /// 单人老师局没有学生玩家时，原版板书回体力配置取不到行会返回 0；
    /// 梁武锋独自玩时补上等效 1 名学生的回体力数值。
    /// </summary>
    [HarmonyPatch(typeof(StudentNumBalanceConfig), "GetBlackboardEnergyRecoveryPerTick")]
    internal static class PatchWuFengBlackboardTick
    {
        private static void Postfix(ref float __result)
        {
            if (__result <= 0.0001f && WuFengLocal.IsLocalWuFengTeacher())
            {
                __result = 0.6f;
            }
        }
    }

    [HarmonyPatch(typeof(StudentNumBalanceConfig), "GetBlackboardEnergyRecovery")]
    internal static class PatchWuFengBlackboardSuccess
    {
        private static void Postfix(ref float __result)
        {
            if (__result <= 0.0001f && WuFengLocal.IsLocalWuFengTeacher())
            {
                __result = 9f;
            }
        }
    }

    internal static class WuFengLocal
    {
        public static bool IsLocalWuFengTeacher()
        {
            if (!MonoSingletonT<UnitManager>.IsSingletonActive())
            {
                return false;
            }
            Unit local = MonoSingletonT<UnitManager>.Instance.localPlayer;
            return local != null && local.ID == ModEntry.UnitId && local.IsTeacher;
        }
    }

    /// <summary>体力增加时给出明确反馈（写板书、抓到学生等），锻炼自身的收益不重复提示。</summary>
    [HarmonyPatch(typeof(SkillComponent), "AddSkillEnergy")]
    internal static class PatchEnergyGainFeedback
    {
        private static float s_before;
        private static float s_nextNotify;

        private static void Prefix(SkillComponent __instance)
        {
            s_before = __instance != null ? __instance.currentSkillEnergy : 0f;
        }

        private static void Postfix(SkillComponent __instance)
        {
            if (WuFengSync.SuppressEnergyNotify || __instance == null || __instance.owner == null)
            {
                return;
            }
            Unit owner = __instance.owner;
            if (!owner.isLocalPlayer || owner.ID != ModEntry.UnitId)
            {
                return;
            }
            float delta = __instance.currentSkillEnergy - s_before;
            if (delta < 0.5f)
            {
                return;
            }
            float now = Time.time;
            if (now < s_nextNotify)
            {
                return;
            }
            s_nextNotify = now + 0.8f;
            try
            {
                if (MonoSingletonT<GameNotifyManager>.IsSingletonActive())
                {
                    MonoSingletonT<GameNotifyManager>.Instance.ShowCommonNotify("+" + Mathf.RoundToInt(delta) + " 体力", null, 1.2f);
                }
            }
            catch
            {
            }
        }
    }

    /// <summary>
    /// 梁武锋体力初始化：开局抽到老师/变身为梁武锋时把体力设为上限（初始 80 + 锻炼加成）；
    /// 开始上课从备课室出来时游戏会再次激活技能并重置体力，这里保留原值，不重复重置。
    /// </summary>
    [HarmonyPatch(typeof(SkillComponent), "OnActive")]
    internal static class PatchWuFengEnergyInit
    {
        private static void Prefix(SkillComponent __instance, out float __state)
        {
            __state = __instance != null ? __instance.currentSkillEnergy : 0f;
        }

        private static void Postfix(SkillComponent __instance, float __state)
        {
            if (__instance == null)
            {
                return;
            }
            Unit owner = __instance.owner;
            if (owner == null || owner.ID != ModEntry.UnitId)
            {
                return;
            }
            float max = WuFengSync.MaxEnergy;
            if (!WuFengSync.IsEnergyInitialized(owner.UID))
            {
                __instance.currentSkillEnergy = max;
                WuFengSync.MarkEnergyInitialized(owner.UID);
            }
            else
            {
                __instance.currentSkillEnergy = Mathf.Clamp(__state, 0f, max);
            }
            if (owner.isLocalPlayer)
            {
                MsgCenter.Broadcast(MsgID.OnSkillEnergyChanged);
            }
        }
    }

    /// <summary>梁武锋体力上限是 80（含锻炼加成），原版 AddSkillEnergy 按 100 封顶，这里提前截断。</summary>
    [HarmonyPatch(typeof(SkillComponent), "AddSkillEnergy")]
    internal static class PatchWuFengEnergyCap
    {
        private static void Prefix(SkillComponent __instance, ref float count)
        {
            if (__instance == null || __instance.owner == null || __instance.owner.ID != ModEntry.UnitId)
            {
                return;
            }
            float room = WuFengSync.MaxEnergy - __instance.currentSkillEnergy;
            if (room < 0f)
            {
                room = 0f;
            }
            if (count > room)
            {
                count = room;
            }
        }
    }

    /// <summary>梁武锋不用原版粉笔/黑板擦技能，左键交给挥拳处理。</summary>
    [HarmonyPatch(typeof(SkillComponent), "DealChalkEffect")]
    internal static class PatchNoChalk
    {
        private static bool Prefix(SkillComponent __instance, ref bool __result)
        {
            if (__instance != null && __instance.owner != null && __instance.owner.ID == ModEntry.UnitId)
            {
                __result = false;
                return false;
            }
            return true;
        }
    }

    [HarmonyPatch(typeof(SkillComponent), "ThrowEraser")]
    internal static class PatchNoEraser
    {
        private static bool Prefix(SkillComponent __instance)
        {
            return !(__instance != null && __instance.owner != null && __instance.owner.ID == ModEntry.UnitId);
        }
    }

    public sealed class WuFengWatcher : MonoBehaviour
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
                    Debug.LogError("[梁武锋] 同步模型失败：" + ex);
                }
            }

            ApplyHud();
        }

        /// <summary>每 0.25 秒强制同步一次 HUD，避免切换身份后仍显示原版老师的技能栏。</summary>
        private static void ApplyHud()
        {
            try
            {
                UIBattleMainView view = SingletonT<UIManager>.Instance.GetOpenUI(EUIWindowType.BattleMain) as UIBattleMainView;
                if (view == null)
                {
                    return;
                }
                Unit local = MonoSingletonT<UnitManager>.IsSingletonActive()
                    ? MonoSingletonT<UnitManager>.Instance.localPlayer
                    : null;
                WuFengHudConfig.Apply(view, local);
            }
            catch (Exception ex)
            {
                Debug.LogWarning("[梁武锋] HUD 同步失败：" + ex.Message);
            }
        }

        private void RefreshUnit(Unit unit)
        {
            WuFengSkin skin = unit.model.GetComponent<WuFengSkin>();
            if (unit.ID != ModEntry.UnitId)
            {
                if (skin != null)
                {
                    skin.Dispose();
                }
                return;
            }
            WuFengBehaviour behaviour = unit.gameObject.GetComponent<WuFengBehaviour>();
            if (behaviour == null)
            {
                behaviour = unit.gameObject.AddComponent<WuFengBehaviour>();
            }
            if (behaviour != null)
            {
                behaviour.Bind(unit);
            }
            if (skin != null && (!skin.BelongsTo(unit) || !skin.IsValid()))
            {
                skin.Dispose();
                skin = null;
            }
            if (skin == null)
            {
                skin = WuFengSkin.Attach(unit, unit.model);
            }
            if (skin != null)
            {
                skin.SyncOwner(unit);
                skin.KeepHidden();
            }
        }
    }
}

