using System;
using System.Collections.Generic;
using HarmonyLib;
using UnityEngine;

namespace MultiRoleKey
{
    /// <summary>学生类型注册项：逻辑类型、显示名、标签/别名、对应单位 ID。</summary>
    public sealed class StudentTypeInfo
    {
        public string Id;
        public string DisplayName;
        public string[] Aliases;
        public int[] UnitIds;
    }

    /// <summary>
    /// 核心注册表：老师/学生类型/外观替换规则、查询接口、统一按键路由、开局替换调度。
    /// 具体老师和学生内容由各 mod 注册，核心不依赖任何内容 mod。
    /// 注册表在第一次查询或第一次按键时冻结，冻结后不再接受注册。
    /// </summary>
    public static class Core
    {
        /// <summary>原版学生（未被任何学生 mod 替换）。</summary>
        public const string VanillaKind = "vanilla";

        /// <summary>原版学生外观套数（Body/Hair/Cloth/Hand 各 1~N 套）。</summary>
        public const int VanillaAppearanceCount = 4;

        /// <summary>角色 mod 注册老师类型的消息 ID（参数：老师单位 ID）。</summary>
        public const int RegisterTeacherMessage = 8902;

        /// <summary>核心广播学生外观切换的消息 ID（参数：学生类型 ID）。</summary>
        public const int StudentAppearanceMessage = 8905;

        private static readonly List<int> teacherOrder = new List<int> { 1001, 1002 };
        private static readonly Dictionary<int, string> teacherNames = new Dictionary<int, string>();

        private static readonly Dictionary<string, StudentTypeInfo> studentTypes =
            new Dictionary<string, StudentTypeInfo>(StringComparer.Ordinal);
        private static readonly List<string> replaceRules = new List<string>();
        private static readonly Dictionary<string, float> replaceChance =
            new Dictionary<string, float>(StringComparer.Ordinal);
        private static readonly Dictionary<int, string> unitIdKinds = new Dictionary<int, string>();

        private static readonly Dictionary<ulong, string> displayKinds = new Dictionary<ulong, string>();
        private static readonly List<string> appearanceOrder = new List<string>();

        private static bool frozen;
        private static int pendingTeacherId;
        private static float pendingUntil;

        public static bool Frozen
        {
            get { return frozen; }
        }

        public static IList<int> TeacherOrder
        {
            get { return teacherOrder; }
        }

        public static IList<string> AppearanceOrder
        {
            get { return appearanceOrder; }
        }

        // ---------------- 注册 ----------------

        /// <summary>注册一个老师单位类型，按单位 ID 升序加入轮换。</summary>
        public static void RegisterTeacher(int unitId, string name = null)
        {
            if (frozen)
            {
                Warn("注册表已冻结，忽略老师注册：" + unitId);
                return;
            }
            if (unitId <= 0 || teacherOrder.Contains(unitId))
            {
                return;
            }
            teacherOrder.Add(unitId);
            teacherOrder.Sort();
            teacherNames[unitId] = string.IsNullOrEmpty(name) ? ("老师" + unitId) : name;
            Debug.Log("[多角色切换键] 注册老师 " + unitId + "，当前轮换："
                + string.Join(" -> ", teacherOrder));
        }

        /// <summary>
        /// 注册学生类型。typeId 用于跨 mod 匹配，aliases 是老师技能可以查询的标签/别名，
        /// unitIds 是该类型专用的单位 ID（例如大肥鱼 NPC 的 2101）。
        /// </summary>
        public static void RegisterStudentType(string typeId, string displayName,
            string[] aliases = null, int[] unitIds = null)
        {
            if (frozen)
            {
                Warn("注册表已冻结，忽略学生类型注册：" + typeId);
                return;
            }
            if (string.IsNullOrEmpty(typeId) || string.Equals(typeId, VanillaKind, StringComparison.Ordinal))
            {
                Warn("非法学生类型 ID：" + typeId);
                return;
            }
            if (studentTypes.ContainsKey(typeId))
            {
                Warn("学生类型重复注册：" + typeId);
                return;
            }
            var info = new StudentTypeInfo
            {
                Id = typeId,
                DisplayName = string.IsNullOrEmpty(displayName) ? typeId : displayName,
                Aliases = aliases ?? new string[0],
                UnitIds = unitIds ?? new int[0],
            };
            studentTypes[typeId] = info;
            foreach (int id in info.UnitIds)
            {
                if (unitIdKinds.ContainsKey(id))
                {
                    Warn("单位 ID " + id + " 已被 " + unitIdKinds[id] + " 占用，忽略 " + typeId + " 的映射");
                    continue;
                }
                unitIdKinds[id] = typeId;
            }
            Debug.Log("[多角色切换键] 注册学生类型 " + typeId + "（" + info.DisplayName + "），别名："
                + string.Join(",", info.Aliases));
        }

        /// <summary>注册开局随机替换规则：NPC 学生按 UID 统一分配，各类型互不覆盖。</summary>
        public static void RegisterReplaceRule(string typeId, float chancePercent)
        {
            if (frozen)
            {
                Warn("注册表已冻结，忽略替换规则：" + typeId);
                return;
            }
            if (!studentTypes.ContainsKey(typeId))
            {
                Warn("替换规则引用了未注册的学生类型：" + typeId);
                return;
            }
            if (chancePercent <= 0f)
            {
                return;
            }
            if (!replaceChance.ContainsKey(typeId))
            {
                replaceRules.Add(typeId);
            }
            replaceChance[typeId] = chancePercent;
            Debug.Log("[多角色切换键] 注册替换规则 " + typeId + "：" + chancePercent.ToString("0.##") + "%");
        }

        // ---------------- 冻结与查询 ----------------

        /// <summary>冻结注册表：排序替换规则、检查冲突、确定外观轮换顺序。</summary>
        public static void Freeze()
        {
            if (frozen)
            {
                return;
            }
            frozen = true;
            replaceRules.Sort(StringComparer.Ordinal);

            appearanceOrder.Clear();
            // 原版外观 1~N 先轮换，再轮到各学生 mod 注册的类型
            for (int i = 1; i <= VanillaAppearanceCount; i++)
            {
                appearanceOrder.Add(VanillaKind + ":" + i);
            }
            var ids = new List<string>(studentTypes.Keys);
            ids.Sort(StringComparer.Ordinal);
            appearanceOrder.AddRange(ids);

            float total = 0f;
            foreach (string id in replaceRules)
            {
                total += replaceChance[id];
            }
            if (total > 100f)
            {
                Warn("学生替换概率总和 " + total.ToString("0.##") + "% 超过 100%，超出部分不会生效");
            }

            Debug.Log("[多角色切换键] 注册表已冻结：老师 " + string.Join(",", teacherOrder)
                + "；学生外观 " + string.Join(",", appearanceOrder)
                + "；替换规则 " + DescribeRules());
        }

        private static void EnsureFrozen()
        {
            if (!frozen)
            {
                Freeze();
            }
        }

        private static string DescribeRules()
        {
            if (replaceRules.Count == 0)
            {
                return "无";
            }
            var parts = new List<string>();
            foreach (string id in replaceRules)
            {
                parts.Add(id + "=" + replaceChance[id].ToString("0.##") + "%");
            }
            return string.Join(",", parts);
        }

        /// <summary>
        /// 查询单位当前显示的学生外观：
        /// 被替换的类型返回类型 ID（fatfish/penguin），原版学生返回 vanilla:1~4。
        /// </summary>
        public static string GetStudentKind(Unit unit)
        {
            if (unit == null)
            {
                return VanillaKind + ":1";
            }
            EnsureFrozen();
            string display;
            if (displayKinds.TryGetValue(unit.UID, out display) && !string.IsNullOrEmpty(display))
            {
                return display;
            }
            string byId;
            if (unitIdKinds.TryGetValue(unit.ID, out byId))
            {
                return byId;
            }
            int subType = unit.UnitTable != null ? unit.UnitTable.SubType : 0;
            if (subType == (int)EUnitSubType.Student_NPC || subType == (int)EUnitSubType.Student)
            {
                if (subType == (int)EUnitSubType.Student_NPC)
                {
                    string kind = ResolveNpcKind(unit.UID);
                    if (!string.Equals(kind, VanillaKind, StringComparison.Ordinal))
                    {
                        return kind;
                    }
                }
                return VanillaKind + ":" + VanillaIndexOf(unit);
            }
            return VanillaKind;
        }

        /// <summary>按 UID/单位 ID/子类型查询学生类型（开局替换也走这里，保证各端一致）。</summary>
        public static string GetStudentKind(ulong uid, int unitId, int subType)
        {
            EnsureFrozen();
            string display;
            if (displayKinds.TryGetValue(uid, out display) && !string.IsNullOrEmpty(display))
            {
                return display;
            }
            string byId;
            if (unitIdKinds.TryGetValue(unitId, out byId))
            {
                return byId;
            }
            if (subType == (int)EUnitSubType.Student_NPC)
            {
                return ResolveNpcKind(uid);
            }
            return VanillaKind;
        }

        /// <summary>判断外观键是否是原版外观（vanilla:N）。</summary>
        public static bool IsVanillaAppearance(string kind)
        {
            return !string.IsNullOrEmpty(kind)
                && kind.StartsWith(VanillaKind + ":", StringComparison.Ordinal);
        }

        /// <summary>取原版外观编号（1~VanillaAppearanceCount）。</summary>
        public static int VanillaIndex(string kind)
        {
            if (!IsVanillaAppearance(kind))
            {
                return 1;
            }
            int index;
            if (int.TryParse(kind.Substring(VanillaKind.Length + 1), out index))
            {
                return Mathf.Clamp(index, 1, VanillaAppearanceCount);
            }
            return 1;
        }

        private static int VanillaIndexOf(Unit unit)
        {
            RoleData role = unit != null ? unit.GetData<RoleData>() : null;
            int index = role != null ? role.NetData.BodyMeshIndex : 1;
            return Mathf.Clamp(index, 1, VanillaAppearanceCount);
        }

        /// <summary>判断类型是否匹配给定标签/别名（也接受类型 ID 与显示名）。</summary>
        public static bool KindMatches(string kind, string aliasOrId)
        {
            if (string.IsNullOrEmpty(kind) || string.IsNullOrEmpty(aliasOrId))
            {
                return false;
            }
            if (string.Equals(kind, aliasOrId, StringComparison.Ordinal))
            {
                return true;
            }
            if (string.Equals(kind, VanillaKind, StringComparison.Ordinal))
            {
                return false;
            }
            StudentTypeInfo info;
            if (!studentTypes.TryGetValue(kind, out info))
            {
                return false;
            }
            if (string.Equals(info.DisplayName, aliasOrId, StringComparison.Ordinal))
            {
                return true;
            }
            foreach (string alias in info.Aliases)
            {
                if (string.Equals(alias, aliasOrId, StringComparison.Ordinal))
                {
                    return true;
                }
            }
            return false;
        }

        public static string[] GetAliases(string typeId)
        {
            StudentTypeInfo info;
            if (!string.IsNullOrEmpty(typeId) && studentTypes.TryGetValue(typeId, out info))
            {
                return info.Aliases;
            }
            return new string[0];
        }

        /// <summary>学生 mod 报告某个 UID 实际显示的外观类型；原版外观或 null 表示不覆盖。</summary>
        public static void SetDisplayKind(ulong uid, string kind)
        {
            if (uid == 0uL)
            {
                return;
            }
            if (string.IsNullOrEmpty(kind)
                || string.Equals(kind, VanillaKind, StringComparison.Ordinal)
                || IsVanillaAppearance(kind))
            {
                displayKinds.Remove(uid);
                return;
            }
            displayKinds[uid] = kind;
        }

        public static void ClearDisplayKind(ulong uid)
        {
            displayKinds.Remove(uid);
        }

        /// <summary>只查学生 mod 上报的显示类型，不触发 NPC 替换规则。</summary>
        public static bool TryGetDisplayKind(ulong uid, out string kind)
        {
            return displayKinds.TryGetValue(uid, out kind);
        }

        /// <summary>外观轮换顺序里的下一个类型。</summary>
        public static string NextStudentKind(string current)
        {
            EnsureFrozen();
            int index = appearanceOrder.IndexOf(current);
            if (index < 0)
            {
                index = 0;
            }
            return appearanceOrder[(index + 1) % appearanceOrder.Count];
        }

        // ---------------- 统一按键路由 ----------------

        /// <summary>切换键按下时由核心统一调度：老师轮换，或学生外观轮换。</summary>
        public static void HandleSwitch()
        {
            if (!MonoSingletonT<UnitManager>.IsSingletonActive())
            {
                return;
            }
            Unit local = MonoSingletonT<UnitManager>.Instance.localPlayer;
            if (local == null || !local.isActived || local.IsDead)
            {
                return;
            }
            if (local.IsTeacher)
            {
                // 上一次切换尚未生效时忽略；目标身份一旦生效就立刻允许继续切换
                if (pendingTeacherId != 0)
                {
                    if (local.ID == pendingTeacherId || Time.unscaledTime >= pendingUntil)
                    {
                        pendingTeacherId = 0;
                    }
                    else
                    {
                        return;
                    }
                }
                SwitchTeacher(local);
            }
            else if (local.IsStudent)
            {
                SwitchStudentAppearance(local);
            }
        }

        private static void SwitchTeacher(Unit local)
        {
            if (IsClassing())
            {
                Notify("上课中无法切换老师类型");
                return;
            }
            if (!MonoSingletonT<RoomManager>.IsSingletonActive())
            {
                return;
            }
            EnsureFrozen();
            int index = teacherOrder.IndexOf(local.ID);
            int next = index < 0 ? teacherOrder[0] : teacherOrder[(index + 1) % teacherOrder.Count];
            if (next == local.ID)
            {
                return;
            }
            Debug.Log("[多角色切换键] 切换老师类型：" + local.ID + " -> " + next);
            MonoSingletonT<RoomManager>.Instance.ChangeIdentify(isTeacher: true, teacherID: next);
            // 等目标身份真正生效后再解除，避免异步加载期间重复切换导致叠模型
            pendingTeacherId = next;
            pendingUntil = Time.unscaledTime + 1.5f;
        }

        private static void SwitchStudentAppearance(Unit local)
        {
            if (IsClassing())
            {
                Notify("上课中无法切换外观");
                return;
            }
            EnsureFrozen();
            string current = GetStudentKind(local);
            string next = NextStudentKind(current);
            if (string.Equals(next, current, StringComparison.Ordinal))
            {
                return;
            }
            if (IsVanillaAppearance(next))
            {
                // 原版外观由核心直接应用，不依赖任何学生 mod
                SetDisplayKind(local.UID, null);
                ApplyVanillaAppearance(local, VanillaIndex(next));
            }
            else
            {
                SetDisplayKind(local.UID, next);
            }
            Debug.Log("[多角色切换键] 切换学生外观：" + current + " -> " + next);
            // 学生 mod 监听后应用自己的模型并同步；原版外观也会通知它们移除自定义外观
            MsgCenter.Broadcast(StudentAppearanceMessage, next);
        }

        /// <summary>把本地学生的原版外观切到指定套数。</summary>
        private static void ApplyVanillaAppearance(Unit unit, int index)
        {
            RoleData role = unit != null ? unit.GetData<RoleData>() : null;
            if (role == null)
            {
                return;
            }
            int clamped = Mathf.Clamp(index, 1, VanillaAppearanceCount);
            if (role.NetData.BodyMeshIndex != clamped)
            {
                role.NetData.BodyMeshIndex = clamped;
            }
            unit.RefreshBodyMesh();
        }

        private static bool IsClassing()
        {
            return MonoSingletonT<ClassroomManager>.IsSingletonActive()
                && MonoSingletonT<ClassroomManager>.Instance.curState == EClassroomState.Classing;
        }

        private static void Notify(string text)
        {
            try
            {
                if (MonoSingletonT<GameNotifyManager>.IsSingletonActive())
                {
                    MonoSingletonT<GameNotifyManager>.Instance.ShowCommonNotify(text, null, 1.5f);
                }
            }
            catch
            {
            }
        }

        private static void Warn(string message)
        {
            Debug.LogWarning("[多角色切换键] " + message);
        }

        // ---------------- 开局替换 ----------------

        /// <summary>确定性哈希：同一 UID 在所有机器上结果一致，联机时 NPC 形象天然同步。</summary>
        private static uint StableHash(ulong uid)
        {
            uint h = (uint)(uid ^ (uid >> 32));
            h ^= h >> 16;
            h *= 0x7feb352du;
            h ^= h >> 15;
            h *= 0x846ca68bu;
            h ^= h >> 16;
            return h;
        }

        /// <summary>按注册顺序把 NPC 学生分配到互不重叠的类型区间。</summary>
        private static string ResolveNpcKind(ulong uid)
        {
            if (replaceRules.Count == 0)
            {
                return VanillaKind;
            }
            float bucket = StableHash(uid) % 10000u * 0.01f;
            float accumulated = 0f;
            foreach (string id in replaceRules)
            {
                accumulated += replaceChance[id];
                if (bucket < accumulated)
                {
                    return id;
                }
            }
            return VanillaKind;
        }

        // ---------------- 技能与房间设置 ----------------

        /// <summary>技能注册项：独立拥有体力消耗与冷却配置。</summary>
        public sealed class SkillInfo
        {
            public int SkillId;
            public string DisplayName;
            public int UnitId;
            public ERoomRuleId EnergyRule;
            public ERoomRuleId CooldownRule;
        }

        /// <summary>技能专用房间规则 ID 的起始值，避开原版枚举。</summary>
        private const int SkillRuleBase = 900000;

        private static readonly Dictionary<int, SkillInfo> skills = new Dictionary<int, SkillInfo>();

        /// <summary>
        /// 注册老师技能：在房间设置为技能创建独立的「体力消耗 / 冷却时间」条目，
        /// 不与其他技能或原版冷却共用。
        /// </summary>
        public static void RegisterSkill(int skillId, string displayName, int unitId,
            float defaultEnergy, float defaultCooldown)
        {
            if (frozen)
            {
                Warn("注册表已冻结，忽略技能注册：" + skillId);
                return;
            }
            if (skillId <= 0 || string.IsNullOrEmpty(displayName))
            {
                Warn("非法技能注册：" + skillId);
                return;
            }
            if (skills.ContainsKey(skillId))
            {
                Warn("技能重复注册：" + skillId);
                return;
            }

            ERoomRuleId energyRule = (ERoomRuleId)(SkillRuleBase + skillId * 10 + 1);
            ERoomRuleId cooldownRule = (ERoomRuleId)(SkillRuleBase + skillId * 10 + 2);
            skills[skillId] = new SkillInfo
            {
                SkillId = skillId,
                DisplayName = displayName,
                UnitId = unitId,
                EnergyRule = energyRule,
                CooldownRule = cooldownRule,
            };

            AddSkillRule(energyRule, displayName + "体力消耗", 0f, 100f,
                Mathf.Clamp(defaultEnergy, 0f, 100f), true);
            AddSkillRule(cooldownRule, displayName + "冷却时间", 0f, 60f,
                Mathf.Clamp(defaultCooldown, 0f, 60f), true);
            Debug.Log("[多角色切换键] 注册技能 " + skillId + "（" + displayName + "），老师 " + unitId
                + "，独立体力规则 " + energyRule + "，独立冷却规则 " + cooldownRule);
        }

        /// <summary>把一条技能配置加进房间设置（教师分类，使用独立 RuleId）。</summary>
        private static void AddSkillRule(ERoomRuleId ruleId, string name,
            float minValue, float maxValue, float defaultValue, bool wholeNumbers)
        {
            try
            {
                RoomRuleConfig config = ConfigManager.RoomRuleConfig;
                if (config == null)
                {
                    Warn("找不到房间规则配置，技能配置暂不生效");
                    return;
                }
                var rules = AccessTools.Field(typeof(RoomRuleConfig), "mRules")?.GetValue(config) as List<RoomRuleData>;
                if (rules == null)
                {
                    Warn("找不到房间规则列表");
                    return;
                }
                foreach (RoomRuleData rule in rules)
                {
                    if (rule != null && rule.RuleId == ruleId)
                    {
                        return;
                    }
                }
                rules.Add(new RoomRuleData
                {
                    RuleId = ruleId,
                    Category = ERoomRuleCategory.Teacher,
                    ItemID = 0,
                    NameKey = name,
                    ValueType = ERoomRuleValueType.Slider,
                    MinValue = minValue,
                    MaxValue = maxValue,
                    DefaultValue = defaultValue,
                    WholeNumbers = wholeNumbers,
                });
                SingletonT<RoomRuleDataManager>.Instance.InitData(config);
                Debug.Log("[多角色切换键] 技能配置「" + name + "」已加入房间设置");
            }
            catch (Exception ex)
            {
                Warn("技能配置加入房间设置失败：" + ex);
            }
        }

        /// <summary>技能体力消耗。</summary>
        public static float GetSkillEnergyCost(int skillId, float fallback)
        {
            return GetSkillRuleValue(skillId, true, fallback);
        }

        /// <summary>技能冷却时间。</summary>
        public static float GetSkillCooldown(int skillId, float fallback)
        {
            return GetSkillRuleValue(skillId, false, fallback);
        }

        private static float GetSkillRuleValue(int skillId, bool energy, float fallback)
        {
            SkillInfo skill;
            if (!skills.TryGetValue(skillId, out skill))
            {
                return fallback;
            }
            ERoomRuleId rule = energy ? skill.EnergyRule : skill.CooldownRule;
            if (rule == ERoomRuleId.None)
            {
                return fallback;
            }
            return SingletonT<RoomRuleDataManager>.Instance.GetCurrentFloatValue(rule);
        }
    }
}
