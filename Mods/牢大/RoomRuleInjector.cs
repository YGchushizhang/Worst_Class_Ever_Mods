using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using UnityEngine;

namespace LaoDa;

/// <summary>在「自定义规则 → 道具出现概率」里加入「牢大水」滑块。</summary>
internal static class RoomRuleInjector
{
    private const int ItemId = ConfigInjector.ItemId;

    private static readonly FieldInfo RulesField =
        typeof(RoomRuleConfig).GetField("mRules", BindingFlags.Instance | BindingFlags.NonPublic);

    private static readonly FieldInfo PercentageField =
        typeof(RoomRuleData).GetField("mIsPercentage", BindingFlags.Instance | BindingFlags.NonPublic);

    private static readonly FieldInfo ItemRulesField =
        typeof(RoomRuleDataManager).GetField("mItemRuleDataDic", BindingFlags.Instance | BindingFlags.NonPublic);

    private static readonly MethodInfo RefreshMethod =
        typeof(RoomRuleDataManager).GetMethod("RefreshItemWeightMultipliers", BindingFlags.Instance | BindingFlags.NonPublic);

    private static bool installed;

    private static float nextRetryTime;

    public static void EnsureInstalled(bool force = false)
    {
        if (installed)
        {
            return;
        }
        if (!force && Time.unscaledTime < nextRetryTime)
        {
            return;
        }
        nextRetryTime = Time.unscaledTime + 1f;
        try
        {
            RoomRuleConfig config = ConfigManager.RoomRuleConfig;
            if (config == null)
            {
                return;
            }
            RoomRuleData rule = InjectToConfig(config);
            if (rule == null)
            {
                return;
            }
            RoomRuleDataManager manager = SingletonT<RoomRuleDataManager>.Instance;
            if (manager == null)
            {
                return;
            }
            if (ItemRulesField?.GetValue(manager) is Dictionary<int, RoomRuleData> rules)
            {
                if (!rules.ContainsKey(ItemId))
                {
                    rules[ItemId] = rule;
                }
                RefreshMethod?.Invoke(manager, null);
            }
            installed = true;
            ModEntry.Log($"已在「自定义规则 → 道具出现概率」中加入「{ConfigInjector.ItemName}」滑块（默认 100%）");
        }
        catch (System.Exception exception)
        {
            ModEntry.Log("加入道具出现概率设置失败：" + exception.Message);
        }
    }

    /// <summary>把规则写进脚本资产（UI 面板按这份列表创建滑块）。</summary>
    public static RoomRuleData InjectToConfig(RoomRuleConfig config)
    {
        if (config == null || RulesField == null)
        {
            return null;
        }
        if (!(RulesField.GetValue(config) is List<RoomRuleData> rules))
        {
            return null;
        }
        for (int i = 0; i < rules.Count; i++)
        {
            if (rules[i] != null && rules[i].Category == ERoomRuleCategory.Props && rules[i].ItemID == ItemId)
            {
                return rules[i];
            }
        }
        RoomRuleData rule = BuildRule(rules);
        rules.Add(rule);
        return rule;
    }

    private static RoomRuleData BuildRule(List<RoomRuleData> rules)
    {
        RoomRuleData template = null;
        for (int i = 0; i < rules.Count; i++)
        {
            RoomRuleData candidate = rules[i];
            if (candidate != null && candidate.Category == ERoomRuleCategory.Props && candidate.ItemID > 0
                && candidate.ValueType == ERoomRuleValueType.Slider)
            {
                template = candidate;
                break;
            }
        }

        RoomRuleData rule = new RoomRuleData
        {
            RuleId = ERoomRuleId.None,
            Category = ERoomRuleCategory.Props,
            ItemID = ItemId,
            NameKey = string.Empty,
            ValueType = ERoomRuleValueType.Slider,
            MinValue = template != null ? template.MinValue : 0f,
            MaxValue = template != null ? template.MaxValue : 100f,
            DefaultValue = template != null ? template.DefaultValue : 100f,
            WholeNumbers = template != null ? template.WholeNumbers : false,
            Options = new List<RoomRuleOption>()
        };
        if (PercentageField != null)
        {
            PercentageField.SetValue(rule, template != null ? PercentageField.GetValue(template) : true);
        }
        return rule;
    }
}

/// <summary>若规则管理器重新初始化，补上「牢大水」规则。</summary>
[HarmonyPatch(typeof(RoomRuleDataManager), nameof(RoomRuleDataManager.InitData))]
internal static class PatchRoomRuleInitData
{
    private static void Prefix(RoomRuleConfig ruleConfig)
    {
        RoomRuleInjector.InjectToConfig(ruleConfig);
    }
}

/// <summary>面板构建前确保管理器里已有「牢大水」规则。</summary>
[HarmonyPatch(typeof(RoomRulePanel), nameof(RoomRulePanel.InitData))]
internal static class PatchRoomRulePanelInitData
{
    private static void Prefix()
    {
        RoomRuleInjector.EnsureInstalled(force: true);
    }
}
