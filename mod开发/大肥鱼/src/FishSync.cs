using System;
using System.Collections.Generic;
using System.Text;
using MultiRoleKey;
using UnityEngine;

namespace FatFishStudent
{
    /// <summary>
    /// 学生外观状态的多端同步。
    /// 外观编号：1~4 为原版身体样式，5 为大肥鱼。
    /// 复用游戏自带的 SetNameRequest_C2S / SetNameResponse_S2C 通道携带数据，
    /// 前缀为两个零宽空格，未安装本 mod 的客户端只会把它当作一次无影响的改名请求。
    /// </summary>
    public static class FishSync
    {
        /// <summary>广播用的虚拟 UID：客户端找不到该实体，因此不会改动任何人的名字。</summary>
        public const ulong BroadcastUid = ulong.MaxValue;

        /// <summary>大肥鱼外观编号。</summary>
        public const int FishCode = 5;

        /// <summary>原版外观数量（Body/Hair/Cloth/Hand 各 1~4 套）。</summary>
        public const int VanillaCodeCount = 4;

        private const string Magic = "\u200B\u200B";

        private static readonly Dictionary<ulong, int> overrides = new Dictionary<ulong, int>();

        /// <summary>取某玩家显式选择的外观编号；没有记录时返回 false。</summary>
        public static bool TryGet(ulong uid, out int code)
        {
            return overrides.TryGetValue(uid, out code);
        }

        public static void Set(ulong uid, int code)
        {
            overrides[uid] = code;
            // 把实际显示的类型告诉核心，老师技能按核心查询结果匹配
            if (code == FishCode)
            {
                Core.SetDisplayKind(uid, ModEntry.Kind);
            }
            else if (code >= 1 && code <= VanillaCodeCount)
            {
                // 明确切到原版外观：清掉任何学生 mod 上报的类型
                Core.ClearDisplayKind(uid);
            }
            else if (Core.TryGetDisplayKind(uid, out string kind) && kind == ModEntry.Kind)
            {
                Core.SetDisplayKind(uid, null);
            }
        }

        /// <summary>单条：\u200B\u200BT{1~5}{uid}</summary>
        public static string EncodeAppearance(ulong uid, int code)
        {
            return Magic + "T" + code.ToString() + uid.ToString();
        }

        /// <summary>全量：\u200B\u200BA{uid}:{1~5};{uid}:{1~5}</summary>
        public static string EncodeAll(ICollection<ulong> uids)
        {
            var sb = new StringBuilder(Magic + "A");
            bool first = true;
            foreach (ulong uid in uids)
            {
                if (!overrides.TryGetValue(uid, out int code))
                {
                    continue;
                }
                if (!first)
                {
                    sb.Append(';');
                }
                sb.Append(uid.ToString()).Append(':').Append(code.ToString());
                first = false;
            }
            return sb.ToString();
        }

        /// <summary>尝试解析单条外观消息；不是 mod 消息返回 false。</summary>
        public static bool TryDecodeAppearance(string name, out ulong uid, out int code)
        {
            uid = 0uL;
            code = 0;
            if (string.IsNullOrEmpty(name) || !name.StartsWith(Magic + "T", StringComparison.Ordinal) || name.Length <= Magic.Length + 2)
            {
                return false;
            }
            char c = name[Magic.Length + 1];
            if (c < '1' || c > '0' + FishCode)
            {
                return false;
            }
            code = c - '0';
            return ulong.TryParse(name.Substring(Magic.Length + 2), out uid) && uid != 0uL;
        }

        /// <summary>尝试解析全量消息；会直接写入本地状态。</summary>
        public static bool TryApplyAll(string name)
        {
            if (string.IsNullOrEmpty(name) || !name.StartsWith(Magic + "A", StringComparison.Ordinal))
            {
                return false;
            }
            string body = name.Substring(Magic.Length + 1);
            if (body.Length == 0)
            {
                return true;
            }
            string[] items = body.Split(';');
            foreach (string item in items)
            {
                int colon = item.IndexOf(':');
                if (colon <= 0 || colon + 1 >= item.Length)
                {
                    continue;
                }
                if (ulong.TryParse(item.Substring(0, colon), out ulong uid) && uid != 0uL
                    && int.TryParse(item.Substring(colon + 1), out int code) && code >= 1 && code <= FishCode)
                {
                    Set(uid, code);
                }
            }
            return true;
        }

        public static bool IsModMessage(string name)
        {
            // 只认本 mod 自己的两种格式，避免拦截其他 mod（如梁武锋）同样使用零宽空格的消息
            return !string.IsNullOrEmpty(name)
                && (name.StartsWith(Magic + "T", StringComparison.Ordinal)
                    || name.StartsWith(Magic + "A", StringComparison.Ordinal));
        }

        public static string Describe(int code)
        {
            if (code == FishCode)
            {
                return "大肥鱼";
            }
            if (code >= 1 && code <= VanillaCodeCount)
            {
                return "原版样式" + code;
            }
            return "原版学生";
        }

        public static void Log(string message)
        {
            Debug.Log("[大肥鱼] " + message);
        }
    }
}
