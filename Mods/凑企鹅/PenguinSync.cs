using System;
using System.Collections.Generic;
using System.Text;
using MultiRoleKey;
using UnityEngine;

namespace PenguinStudent;

/// <summary>
/// 玩家形象状态的联机同步：借用游戏自己的改名消息（Set Name）携带零宽字符标记。
/// 标记用「零宽非连接符×2」，与大肥鱼 mod 的标记（零宽空格×2）不冲突，两个 mod 可以共存。
/// </summary>
public static class PenguinSync
{
    public const ulong BroadcastUid = ulong.MaxValue;

    private const string Magic = "\u200c\u200c";

    private static readonly Dictionary<ulong, bool> overrides = new Dictionary<ulong, bool>();

    public static void Set(ulong uid, bool penguin)
    {
        overrides[uid] = penguin;
        // 把实际显示的类型告诉核心，老师技能按核心查询结果匹配
        if (penguin)
        {
            Core.SetDisplayKind(uid, ModEntry.Kind);
        }
        else if (Core.TryGetDisplayKind(uid, out string kind) && kind == ModEntry.Kind)
        {
            Core.SetDisplayKind(uid, null);
        }
    }

    /// <summary>玩家的最终形象：只有主动切换过才按覆盖值显示，否则默认原版学生（不会一进房间变企鹅）。</summary>
    public static bool Resolve(ulong uid)
    {
        return overrides.TryGetValue(uid, out bool value) && value;
    }

    public static string EncodeToggle(ulong uid, bool penguin)
    {
        return Magic + "T" + (penguin ? "1" : "0") + uid;
    }

    public static string EncodeAll(ICollection<ulong> uids)
    {
        StringBuilder sb = new StringBuilder(Magic + "A");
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

    public static bool TryDecodeToggle(string name, out ulong uid, out bool penguin)
    {
        uid = 0uL;
        penguin = false;
        if (string.IsNullOrEmpty(name) || !name.StartsWith(Magic + "T", StringComparison.Ordinal) || name.Length < Magic.Length + 2)
        {
            return false;
        }
        penguin = name[Magic.Length + 1] == '1';
        if (ulong.TryParse(name.Substring(Magic.Length + 2), out uid))
        {
            return uid != 0;
        }
        return false;
    }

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
        return !string.IsNullOrEmpty(name) && name.StartsWith(Magic, StringComparison.Ordinal);
    }

    public static void Log(string message)
    {
        Debug.Log("[凑企鹅] " + message);
    }
}
