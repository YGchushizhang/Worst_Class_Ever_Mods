using System.Collections.Generic;
using SimpleJSON;
using UnityEngine;

namespace LaoDa;

/// <summary>把「牢大水」和它的隐藏款写进游戏的 Unit / Item 配置表（运行期注入，所有客户端一致）。</summary>
internal static class ConfigInjector
{
    public const int ItemId = 990001;

    public const int HiddenItemId = 990002;

    public const string ItemName = "牢大水";

    private static bool injected;

    public static bool Injected => injected;

    public static bool IsLaoDaItem(int id)
    {
        return id == ItemId || id == HiddenItemId;
    }

    /// <summary>配置表就绪后注入一次，返回是否已经可用。</summary>
    public static bool TryInject()
    {
        if (injected)
        {
            return true;
        }
        if (cfg.Tables.TbUnit == null || cfg.Tables.TbItem == null)
        {
            return false;
        }
        if (cfg.Tables.TbUnit.GetOrDefault(ItemId) != null && cfg.Tables.TbItem.GetOrDefault(ItemId) != null
            && cfg.Tables.TbUnit.GetOrDefault(HiddenItemId) != null && cfg.Tables.TbItem.GetOrDefault(HiddenItemId) != null)
        {
            injected = true;
            return true;
        }
        try
        {
            cfg.Unit unitTemplate = FindUnitTemplate();
            if (unitTemplate == null)
            {
                ModEntry.Log("找不到可用的道具模板，注入失败");
                return false;
            }
            cfg.Item itemTemplate = cfg.Tables.TbItem.GetOrDefault(unitTemplate.Id);

            cfg.Item normal = InjectOne(unitTemplate, itemTemplate, ItemId);
            cfg.Item hidden = InjectOne(unitTemplate, itemTemplate, HiddenItemId);

            injected = true;
            ModEntry.Log($"已注入道具「{ItemName}」(ID {ItemId}) 与隐藏款(ID {HiddenItemId})，模型模板 {unitTemplate.Id}（{unitTemplate.ModelPath}），食用时长 {normal.UseType1Duration:0.00}s/{hidden.UseType1Duration:0.00}s");
            return true;
        }
        catch (System.Exception exception)
        {
            ModEntry.Log("注入道具配置失败：" + exception);
            return false;
        }
    }

    private static cfg.Item InjectOne(cfg.Unit unitTemplate, cfg.Item itemTemplate, int id)
    {
        cfg.Unit newUnit = cfg.Unit.DeserializeUnit(BuildUnitNode(unitTemplate, id));
        cfg.Item newItem = cfg.Item.DeserializeItem(BuildItemNode(itemTemplate, id));
        cfg.Tables.TbUnit.DataList.Add(newUnit);
        cfg.Tables.TbUnit.DataMap[id] = newUnit;
        cfg.Tables.TbItem.DataList.Add(newItem);
        cfg.Tables.TbItem.DataMap[id] = newItem;
        return newItem;
    }

    private static cfg.Unit FindUnitTemplate()
    {
        List<cfg.Unit> list = cfg.Tables.TbUnit.DataList;
        cfg.Unit fallback = null;
        for (int i = 0; i < list.Count; i++)
        {
            cfg.Unit unit = list[i];
            if (unit == null || string.IsNullOrEmpty(unit.ModelPath))
            {
                continue;
            }
            cfg.Item item = cfg.Tables.TbItem.GetOrDefault(unit.Id);
            if (item == null || item.MountPos != 1)
            {
                continue;
            }
            if (unit.SubType == (int)EUnitSubType.Food)
            {
                return unit;
            }
            fallback ??= unit;
        }
        return fallback;
    }

    private static JSONObject BuildUnitNode(cfg.Unit template, int id)
    {
        JSONObject node = new JSONObject();
        node["id"] = id;
        node["name"] = ItemName;
        node["Type"] = (int)EUnitType.StudentTrickItem;
        node["SubType"] = (int)EUnitSubType.None;
        node["modelPath"] = template.ModelPath;
        node["iconPath"] = template.IconPath;
        node["ExtraInterectDistance"] = template.ExtraInterectDistance;
        return node;
    }

    /// <summary>食用时长直接沿用零食模板（如干脆面），和普通零食一样需要按住吃一段时间。</summary>
    private static float ResolveEatDuration(cfg.Item template)
    {
        const float fallback = 1.5f;
        if (template == null)
        {
            return fallback;
        }
        float duration = template.UseType1Duration;
        if (duration <= 0f || float.IsNaN(duration) || float.IsInfinity(duration))
        {
            return fallback;
        }
        return duration;
    }

    private static JSONObject BuildItemNode(cfg.Item template, int id)
    {
        JSONObject node = new JSONObject();
        node["Id"] = id;
        node["Name"] = ItemName;
        node["UseType1"] = true;
        node["UseType2"] = false;
        node["UseType1Duration"] = ResolveEatDuration(template);
        node["UseType2Duration"] = 0f;
        node["Durability"] = 1f;
        node["Effect"] = new JSONArray();
        node["NeedLookToTarget"] = false;
        node["LockCameraOnUsing"] = false;
        node["MountPos"] = template != null ? template.MountPos : 1;
        node["OperationCmds"] = new JSONArray();
        return node;
    }
}
