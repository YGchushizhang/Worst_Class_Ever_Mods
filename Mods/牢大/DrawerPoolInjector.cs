using System.Collections.Generic;
using SimpleJSON;
using UnityEngine;

namespace LaoDa;

/// <summary>把「牢大水」按普通道具同权加入各教室抽屉的随机池（初始池 + 补货池）。</summary>
internal static class DrawerPoolInjector
{
    private const int ItemId = ConfigInjector.ItemId;

    private static bool injected;

    public static bool Injected => injected;

    public static void TryInject()
    {
        if (injected)
        {
            return;
        }
        if (cfg.Tables.TbRandomPool == null || cfg.Tables.TbUnit == null || cfg.Tables.TbGameSetting == null)
        {
            return;
        }
        if (cfg.Tables.TbUnit.GetOrDefault(ItemId) == null)
        {
            return;
        }
        try
        {
            int patched = 0;
            List<cfg.RandomPool> list = cfg.Tables.TbRandomPool.DataList;
            Dictionary<int, cfg.RandomPool> map = cfg.Tables.TbRandomPool.DataMap;
            for (int i = 0; i < list.Count; i++)
            {
                cfg.RandomPool pool = list[i];
                if (!IsDrawerPool(pool) || ContainsItem(pool))
                {
                    continue;
                }
                cfg.RandomPool rebuilt = RebuildWithItem(pool);
                if (rebuilt == null)
                {
                    continue;
                }
                list[i] = rebuilt;
                map[rebuilt.Id] = rebuilt;
                patched++;
            }

            cfg.GameSetting setting = ConfigManager.GameSetting;
            if (setting != null && !setting.ItemWeightNormalItemIds.Contains(ItemId))
            {
                setting.ItemWeightNormalItemIds.Add(ItemId);
            }

            injected = true;
            ModEntry.Log($"「{ConfigInjector.ItemName}」已加入 {patched} 个抽屉随机池（初始 + 补货，与普通道具同权），并计入普通道具动态权重");
        }
        catch (System.Exception exception)
        {
            ModEntry.Log("加入抽屉随机池失败：" + exception);
        }
    }

    /// <summary>抽屉池 ID = 教室楼层 * 10000 + 序号（1/2 初始、3 补货）；1 楼和 5 楼没有抽屉池。</summary>
    private static bool IsDrawerPool(cfg.RandomPool pool)
    {
        if (pool == null)
        {
            return false;
        }
        int floor = pool.Id / 10000;
        int sequence = pool.Id % 10000;
        if (floor < 1 || floor > 10 || floor == 1 || floor == 5)
        {
            return false;
        }
        return sequence >= 1 && sequence <= 3;
    }

    private static bool ContainsItem(cfg.RandomPool pool)
    {
        return (pool.Pool != null && pool.Pool.Contains(ItemId))
            || (pool.Pool2 != null && pool.Pool2.Contains(ItemId));
    }

    private static cfg.RandomPool RebuildWithItem(cfg.RandomPool pool)
    {
        bool mainUsable = pool.RewardCountMax > 0 && pool.Pool != null && pool.Pool.Count > 0;
        bool secondUsable = pool.RewardCountMax2 > 0 && pool.Pool2 != null && pool.Pool2.Count > 0;
        bool addMain;
        if (mainUsable)
        {
            addMain = true;
        }
        else if (secondUsable)
        {
            addMain = false;
        }
        else
        {
            return null;
        }

        List<int> targets = addMain ? pool.Pool : pool.Pool2;
        List<int> weights = addMain ? pool.Weights : pool.Weights2;
        bool weighted = weights != null && weights.Count == targets.Count && weights.Count > 0;

        JSONObject node = new JSONObject();
        node["Id"] = pool.Id;
        node["RewardCountMin"] = pool.RewardCountMin;
        node["RewardCountMax"] = pool.RewardCountMax;
        node["RewardCountMin2"] = pool.RewardCountMin2;
        node["RewardCountMax2"] = pool.RewardCountMax2;
        node["Pool"] = BuildArray(pool.Pool, addMain ? ItemId : (int?)null);
        node["Pool2"] = BuildArray(pool.Pool2, !addMain ? ItemId : (int?)null);
        node["Weights"] = BuildWeights(pool.Weights, addMain && weighted);
        node["Weights2"] = BuildWeights(pool.Weights2, !addMain && weighted);
        return cfg.RandomPool.DeserializeRandomPool(node);
    }

    private static JSONArray BuildArray(List<int> source, int? extra)
    {
        JSONArray array = new JSONArray();
        if (source != null)
        {
            for (int i = 0; i < source.Count; i++)
            {
                array.Add(source[i]);
            }
        }
        if (extra.HasValue)
        {
            array.Add(extra.Value);
        }
        return array;
    }

    /// <summary>
    /// 原池按权重抽取时，给新道具一个与池内平均值相同的权重；
    /// 原池本身不用权重（Weights 为空或长度不匹配）时保持不填权重，让新道具同样按均匀概率出现。
    /// </summary>
    private static JSONArray BuildWeights(List<int> weights, bool append)
    {
        JSONArray array = new JSONArray();
        if (weights != null)
        {
            for (int i = 0; i < weights.Count; i++)
            {
                array.Add(weights[i]);
            }
        }
        if (!append)
        {
            return array;
        }
        array.Add(AverageWeight(weights));
        return array;
    }

    private static int AverageWeight(List<int> weights)
    {
        if (weights == null || weights.Count == 0)
        {
            return 1;
        }
        long total = 0L;
        for (int i = 0; i < weights.Count; i++)
        {
            total += Mathf.Max(0, weights[i]);
        }
        int average = Mathf.RoundToInt((float)total / weights.Count);
        return Mathf.Max(1, average);
    }
}
