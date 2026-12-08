using System;
using System.Collections.Generic;
using System.IO;
using Newtonsoft.Json;
using UnityEngine;

namespace KeepSelection;

/// <summary>单条规则的存档结构（用 Newtonsoft 序列化，避免 Unity JsonUtility 序列化嵌套列表失败）。</summary>
public sealed class RuleValueDto
{
    public int Category;
    public int RuleId;
    public int ItemID;
    public string Value;
}

/// <summary>房间规则存档。</summary>
public sealed class RuleSaveData
{
    public bool IsCustom;
    public List<RuleValueDto> Values = new List<RuleValueDto>();
}

/// <summary>把房主上一次使用的房间规则保存到本地文件，创建房间时自动恢复。</summary>
internal static class RuleMemory
{
    private static string sPath;

    public static void Configure(string directory)
    {
        try
        {
            Directory.CreateDirectory(directory);
            sPath = Path.Combine(directory, "last_rules.json");
        }
        catch (Exception ex)
        {
            Debug.LogWarning("[保持选择] 初始化配置目录失败：" + ex.Message);
        }
    }

    /// <summary>记录当前生效的房间规则（房主保存规则后调用）。</summary>
    public static void Capture(List<RoomRuleValue> values, bool isCustom)
    {
        if (values == null || string.IsNullOrEmpty(sPath))
        {
            return;
        }
        try
        {
            RuleSaveData data = new RuleSaveData { IsCustom = isCustom };
            for (int i = 0; i < values.Count; i++)
            {
                RoomRuleValue value = values[i];
                data.Values.Add(new RuleValueDto
                {
                    Category = (int)value.Category,
                    RuleId = (int)value.RuleId,
                    ItemID = value.ItemID,
                    Value = value.Value
                });
            }
            File.WriteAllText(sPath, JsonConvert.SerializeObject(data, Formatting.Indented));
            Debug.Log("[保持选择] 已记录本次房间规则，共 " + data.Values.Count + " 项，页签：" + (isCustom ? "自定义" : "默认"));
        }
        catch (Exception ex)
        {
            Debug.LogWarning("[保持选择] 记录房间规则失败：" + ex.Message);
        }
    }

    /// <summary>创建房间时恢复上一次的房间规则，并同步给已在房间内的客户端。</summary>
    public static void Restore()
    {
        if (string.IsNullOrEmpty(sPath) || !File.Exists(sPath))
        {
            return;
        }
        RuleSaveData data;
        try
        {
            data = JsonConvert.DeserializeObject<RuleSaveData>(File.ReadAllText(sPath));
        }
        catch (Exception ex)
        {
            Debug.LogWarning("[保持选择] 读取房间规则失败：" + ex.Message);
            return;
        }
        if (data == null || data.Values == null || data.Values.Count == 0)
        {
            Debug.LogWarning("[保持选择] 存档中没有规则数据，跳过恢复");
            return;
        }
        RoomRuleDataManager manager = SingletonT<RoomRuleDataManager>.Instance;
        if (manager == null)
        {
            return;
        }
        // 先把自定义值全部恢复默认，再逐项套用上次保存的值。
        // 本次新增的规则保持默认；上次有但本次已移除的规则直接跳过，不影响其余规则。
        manager.ResetCustomValuesToDefault();
        int matched = 0;
        int skipped = 0;
        for (int i = 0; i < data.Values.Count; i++)
        {
            RuleValueDto dto = data.Values[i];
            if (dto == null)
            {
                continue;
            }
            ERoomRuleCategory category = (ERoomRuleCategory)dto.Category;
            ERoomRuleId ruleId = (ERoomRuleId)dto.RuleId;
            if (!manager.TryGetRuleData(category, ruleId, dto.ItemID, out _))
            {
                skipped++;
                continue;
            }
            manager.SetCustomValue(category, ruleId, dto.ItemID, dto.Value);
            matched++;
        }
        manager.SetCurrentTab(data.IsCustom ? ERoomRuleTab.Custom : ERoomRuleTab.Default);
        Debug.Log("[保持选择] 已恢复上一次房间规则：套用 " + matched + " 项，跳过 " + skipped + " 项（本次新增/已移除），页签：" + (data.IsCustom ? "自定义" : "默认"));
        if (!MonoSingletonT<NetManager>.IsSingletonActive() || !MonoSingletonT<NetManager>.Instance.IsHost() || !MonoSingletonT<RoomManager>.IsSingletonActive())
        {
            return;
        }
        // 下发当前完整规则快照：新增规则以默认值补齐，客户端与服务端一致
        RoomRuleSettings_S2C message = default(RoomRuleSettings_S2C);
        message.NotifyRulesChanged = false;
        message.IsCustomRules = manager.CurrentTab == ERoomRuleTab.Custom;
        message.RuleValues = manager.GetRuleValuesSnapshot();
        MonoSingletonT<RoomManager>.Instance.BroadcastToAllExceptHost(message);
    }
}
