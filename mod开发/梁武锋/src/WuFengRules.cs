using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using UnityEngine;

namespace LiangWufeng
{
    /// <summary>把挥拳/俯卧撑参数注入房间设置的「老师」分类，房主可在此调整。</summary>
    internal static class WuFengRules
    {
        public const ERoomRuleId PunchEnergyCost = (ERoomRuleId)9001;
        public const ERoomRuleId PunchCooldown = (ERoomRuleId)9002;
        public const ERoomRuleId ExerciseEnergyPerTick = (ERoomRuleId)9003;
        public const ERoomRuleId ExerciseMaxPerTick = (ERoomRuleId)9004;
        public const ERoomRuleId ExerciseMaxDuration = (ERoomRuleId)9005;
        public const ERoomRuleId SharkEnergyCost = (ERoomRuleId)9006;

        public const float DefaultPunchCooldown = 0.6f;
        public const float DefaultExerciseEnergyPerTick = 1f;
        public const float DefaultExerciseMaxPerTick = 1f;
        public const float DefaultExerciseMaxDuration = 20f;
        public const float DefaultSharkEnergyCost = 40f;
        /// <summary>梁武锋的初始体力上限（开局抽到老师时生效）。</summary>
        public const float DefaultMaxEnergy = 80f;

        private static readonly FieldInfo RulesField = AccessTools.Field(typeof(RoomRuleConfig), "mRules");

        /// <summary>在游戏初始化房间规则之后注入自定义规则，并重建规则字典，让设置界面能显示它们。</summary>
        public static void Install()
        {
            try
            {
                RoomRuleConfig config = ConfigManager.RoomRuleConfig;
                List<RoomRuleData> rules = RulesField != null && config != null
                    ? RulesField.GetValue(config) as List<RoomRuleData>
                    : null;
                if (rules == null)
                {
                    Debug.LogWarning("[梁武锋] 无法读取房间规则配置，挥拳/俯卧撑参数未注册");
                    return;
                }

                bool added = false;
                added |= AddRule(rules, PunchEnergyCost, "挥拳体力消耗", 0f, 100f, 8f, false);
                added |= AddRule(rules, PunchCooldown, "挥拳冷却时间", 0f, 5f, DefaultPunchCooldown, false);
                added |= AddRule(rules, ExerciseEnergyPerTick, "俯卧撑每秒体力", 0f, 10f,
                    DefaultExerciseEnergyPerTick, false);
                added |= AddRule(rules, ExerciseMaxPerTick, "俯卧撑每秒体力上限", 0f, 10f,
                    DefaultExerciseMaxPerTick, false);
                added |= AddRule(rules, ExerciseMaxDuration, "俯卧撑最长时间", 1f, 120f,
                    DefaultExerciseMaxDuration, true);
                added |= AddRule(rules, SharkEnergyCost, "杀鲸霸拳体力消耗", 0f, 100f,
                    DefaultSharkEnergyCost, true);
                if (!added)
                {
                    return;
                }

                SingletonT<RoomRuleDataManager>.Instance.InitData(config);
            }
            catch (Exception ex)
            {
                Debug.LogError("[梁武锋] 注册房间规则失败：" + ex);
            }
        }

        private static bool AddRule(List<RoomRuleData> rules, ERoomRuleId id, string name,
            float min, float max, float defaultValue, bool wholeNumbers)
        {
            foreach (RoomRuleData rule in rules)
            {
                if (rule != null && rule.RuleId == id)
                {
                    return false;
                }
            }
            rules.Add(new RoomRuleData
            {
                RuleId = id,
                Category = ERoomRuleCategory.Teacher,
                NameKey = name,
                ValueType = ERoomRuleValueType.Slider,
                MinValue = min,
                MaxValue = max,
                DefaultValue = defaultValue,
                WholeNumbers = wholeNumbers,
            });
            return true;
        }

        /// <summary>读取房间规则；规则未注册时返回默认值。</summary>
        public static float GetFloat(ERoomRuleId id, float fallback)
        {
            try
            {
                RoomRuleDataManager manager = SingletonT<RoomRuleDataManager>.Instance;
                if (manager == null || !manager.TryGetRuleData(id, out RoomRuleData data) || data == null)
                {
                    return fallback;
                }
                return manager.GetCurrentFloatValue(id);
            }
            catch (Exception)
            {
                return fallback;
            }
        }
    }
}
