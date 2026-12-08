using System.Collections.Generic;
using HarmonyLib;
using UnityEngine;

namespace LanlingStealth
{
    /// <summary>把「秘技隐匿」登记进房间设置的道具权重列表，和其它道具共用同一个滑条。</summary>
    public static class LanlingRoomRule
    {
        private static bool s_installed;

        public static void Install()
        {
            if (s_installed)
            {
                return;
            }
            try
            {
                RoomRuleConfig config = ConfigManager.RoomRuleConfig;
                if (config == null)
                {
                    Debug.LogError("[秘技隐匿] 找不到房间规则配置");
                    return;
                }
                if (!(AccessTools.Field(typeof(RoomRuleConfig), "mRules")?.GetValue(config) is List<RoomRuleData> rules))
                {
                    Debug.LogError("[秘技隐匿] 找不到房间规则列表");
                    return;
                }
                foreach (RoomRuleData rule in rules)
                {
                    if (rule != null && rule.Category == ERoomRuleCategory.Props && rule.ItemID == ModEntry.ItemId)
                    {
                        s_installed = true;
                        return;
                    }
                }

                RoomRuleData template = null;
                foreach (RoomRuleData rule in rules)
                {
                    if (rule != null && rule.Category == ERoomRuleCategory.Props && rule.ValueType == ERoomRuleValueType.Slider)
                    {
                        template = rule;
                        break;
                    }
                }
                if (template == null)
                {
                    Debug.LogError("[秘技隐匿] 没有可参考的道具权重规则");
                    return;
                }

                var added = new RoomRuleData
                {
                    RuleId = ERoomRuleId.None,
                    Category = ERoomRuleCategory.Props,
                    ItemID = ModEntry.ItemId,
                    NameKey = string.Empty,
                    ValueType = template.ValueType,
                    MinValue = template.MinValue,
                    MaxValue = template.MaxValue,
                    DefaultValue = template.DefaultValue,
                    WholeNumbers = template.WholeNumbers,
                    Options = template.Options,
                };
                AccessTools.Field(typeof(RoomRuleData), "mIsPercentage")?.SetValue(added, template.IsPercentage);
                rules.Add(added);

                // 管理器在 mod 加载前已经读过规则表，这里重新建立索引让滑条和权重立即生效
                SingletonT<RoomRuleDataManager>.Instance.InitData(config);
                s_installed = true;
                Debug.Log("[秘技隐匿] 已加入房间设置道具权重");
            }
            catch (System.Exception ex)
            {
                Debug.LogError("[秘技隐匿] 加入房间设置失败：" + ex);
            }
        }
    }
}
