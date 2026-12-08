using System.Collections.Generic;
using HarmonyLib;
using UnityEngine;

namespace LanlingStealth
{
    /// <summary>把「秘技隐匿」的剩余时间接进原版左下角的 buff 时间条。</summary>
    public static class LanlingHudDuration
    {
        public static void Install(Harmony harmony)
        {
            var sourceType = AccessTools.TypeByName("PlayerHudDurationSource");
            if (sourceType == null)
            {
                Debug.LogError("[秘技隐匿] 找不到 PlayerHudDurationSource，buff 时间条无法显示");
                return;
            }
            var collect = AccessTools.Method(sourceType, "Collect");
            if (collect == null)
            {
                Debug.LogError("[秘技隐匿] 找不到 PlayerHudDurationSource.Collect，buff 时间条无法显示");
                return;
            }
            harmony.Patch(collect, postfix: new HarmonyMethod(typeof(LanlingHudDuration), nameof(AppendEntry)));
        }

        private static void AppendEntry(Unit player, List<HudDurationEntry> entries, List<ExamInspirationNet> inspirations)
        {
            if (player == null || entries == null)
            {
                return;
            }
            if (!LanlingInvisibility.TryGetRemaining(player.UID, out double remaining, out double duration, out double acquiredAt))
            {
                return;
            }

            string title = null;
            cfg.Item item = cfg.Tables.TbItem.GetOrDefault(ModEntry.ItemId);
            if (item != null)
            {
                title = SingletonT<LocalizationMgr>.Instance.GetText(item.Name);
            }

            entries.Add(new HudDurationEntry
            {
                Kind = HudDurationKind.ItemEffect,
                ID = ModEntry.ItemId,
                Title = title,
                Remaining = remaining,
                Duration = duration,
                AcquiredAt = acquiredAt,
            });
        }
    }
}
