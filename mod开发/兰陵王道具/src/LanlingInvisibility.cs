using System;
using System.Collections.Generic;
using System.Globalization;
using HarmonyLib;
using ModMessageHub;
using UnityEngine;

namespace LanlingStealth
{
    /// <summary>
    /// 「秘技隐匿」的完全隐身状态：只记录 UID、开始时间和结束时间，
    /// 不使用原版隐身药水的半透明/折射外观。联机消息统一走 ModMessageHub。
    /// </summary>
    public static class LanlingInvisibility
    {
        public const string Channel = "lanling.stealth";

        private struct State
        {
            public double Start;
            public double End;
        }

        private static readonly Dictionary<ulong, State> States = new Dictionary<ulong, State>();

        public static bool IsInvisible(ulong uid)
        {
            if (uid == 0uL || !States.TryGetValue(uid, out State state))
            {
                return false;
            }
            if (Time.timeAsDouble >= state.End)
            {
                States.Remove(uid);
                return false;
            }
            return true;
        }

        /// <summary>给左下角 buff 时间条使用：剩余时间、总时长、获得时间。</summary>
        public static bool TryGetRemaining(ulong uid, out double remaining, out double duration, out double acquiredAt)
        {
            remaining = 0.0;
            duration = 0.0;
            acquiredAt = 0.0;
            if (uid == 0uL || !States.TryGetValue(uid, out State state))
            {
                return false;
            }
            double now = Time.timeAsDouble;
            if (now >= state.End)
            {
                States.Remove(uid);
                return false;
            }
            remaining = state.End - now;
            duration = Math.Max(0.1, state.End - state.Start);
            acquiredAt = state.Start;
            return true;
        }

        public static void ApplyState(ulong uid, float duration)
        {
            if (uid == 0uL)
            {
                return;
            }
            double now = Time.timeAsDouble;
            float clamped = Mathf.Max(0.1f, duration);
            States[uid] = new State
            {
                Start = now,
                End = now + clamped,
            };
        }

        public static void Reset()
        {
            States.Clear();
        }

        /// <summary>道具生效：交给消息中枢，本机与联机客户端统一走同一个回调。</summary>
        public static void Activate(Unit user, float duration)
        {
            if (user == null || user.UID == 0uL)
            {
                return;
            }
            int milliseconds = Mathf.RoundToInt(Mathf.Max(0.1f, duration) * 1000f);
            ModNet.Broadcast(Channel, user.UID.ToString(CultureInfo.InvariantCulture)
                + "|" + milliseconds.ToString(CultureInfo.InvariantCulture));
        }

        /// <summary>消息中枢回调：uid|持续毫秒数。</summary>
        public static void OnMessage(ulong sender, string payload)
        {
            if (string.IsNullOrEmpty(payload))
            {
                return;
            }
            int split = payload.IndexOf('|');
            if (split <= 0)
            {
                return;
            }
            if (!ulong.TryParse(payload.Substring(0, split), NumberStyles.Integer, CultureInfo.InvariantCulture, out ulong uid)
                || uid == 0uL)
            {
                return;
            }
            if (!int.TryParse(payload.Substring(split + 1), NumberStyles.Integer, CultureInfo.InvariantCulture, out int milliseconds))
            {
                return;
            }
            ApplyState(uid, Mathf.Clamp(milliseconds / 1000f, 0.1f, 3600f));
        }
    }

    /// <summary>「秘技隐匿」的道具生效逻辑替换原版隐身药水，改为完全隐身。</summary>
    [HarmonyPatch(typeof(InvisibilityPotionComponent), "ApplyEffect")]
    internal static class PatchLanlingInvisibilityEffect
    {
        private static bool Prefix(InvisibilityPotionComponent __instance, Unit user)
        {
            if (__instance == null || __instance.owner == null || __instance.owner.ID != ModEntry.ItemId)
            {
                return true;
            }
            float duration = cfg.Tables.TbItem.GetOrDefault(__instance.owner.ID)?.BuffDuration ?? 10f;
            LanlingInvisibility.Activate(user, duration);
            return false;
        }
    }

    [HarmonyPatch(typeof(UnitManager), "ClearRoomState")]
    internal static class PatchLanlingInvisibilityReset
    {
        private static void Prefix()
        {
            LanlingInvisibility.Reset();
        }
    }
}
