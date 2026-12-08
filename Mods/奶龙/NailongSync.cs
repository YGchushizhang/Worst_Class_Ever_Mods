using System.Collections.Generic;
using UnityEngine;

namespace NailongTeacher;

/// <summary>
/// 玩家形象状态的联机同步：借用游戏改名消息携带零宽字符标记。
/// 标记用「零宽非连接符+零宽空格」，与大肥鱼（零宽空格×2）、凑企鹅（零宽非连接符×2）互不冲突。
/// </summary>
public static class NailongSync
{
    public const ulong BroadcastUid = ulong.MaxValue;

    private const string Magic = "\u200c\u200b";

    private static readonly Dictionary<ulong, bool> overrides = new Dictionary<ulong, bool>();

    public static void Set(ulong uid, bool nailong)
    {
        overrides[uid] = nailong;
    }

    /// <summary>老师形象：有覆盖值用覆盖值，默认原版。</summary>
    public static bool Resolve(ulong uid)
    {
        return overrides.TryGetValue(uid, out bool value) && value;
    }

    public static string EncodeToggle(ulong uid, bool nailong)
    {
        return Magic + "T" + (nailong ? "1" : "0") + uid;
    }

    public static string EncodeAll(ICollection<ulong> uids)
    {
        var sb = new System.Text.StringBuilder(Magic + "A");
        bool first = true;
        foreach (ulong uid in uids)
        {
            if (!first)
            {
                sb.Append(';');
            }
            sb.Append(uid.ToString()).Append(':').Append(Resolve(uid) ? '1' : '0');
            first = false;
        }
        return sb.ToString();
    }

    public static bool TryDecodeToggle(string name, out ulong uid, out bool nailong)
    {
        uid = 0uL;
        nailong = false;
        if (string.IsNullOrEmpty(name) || !name.StartsWith(Magic + "T", System.StringComparison.Ordinal) || name.Length < Magic.Length + 2)
        {
            return false;
        }
        nailong = name[Magic.Length + 1] == '1';
        if (ulong.TryParse(name.Substring(Magic.Length + 2), out uid))
        {
            return uid != 0;
        }
        return false;
    }

    public static bool TryApplyAll(string name)
    {
        if (string.IsNullOrEmpty(name) || !name.StartsWith(Magic + "A", System.StringComparison.Ordinal))
        {
            return false;
        }
        string body = name.Substring(Magic.Length + 1);
        if (body.Length == 0)
        {
            return true;
        }
        foreach (string part in body.Split(';'))
        {
            int idx = part.IndexOf(':');
            if (idx > 0 && idx + 1 < part.Length && ulong.TryParse(part.Substring(0, idx), out ulong result) && result != 0L)
            {
                Set(result, part[idx + 1] == '1');
            }
        }
        return true;
    }

    public static bool IsModMessage(string name)
    {
        return !string.IsNullOrEmpty(name) && name.StartsWith(Magic, System.StringComparison.Ordinal);
    }

    public static void Log(string message)
    {
        Debug.Log("[奶龙] " + message);
    }
}
