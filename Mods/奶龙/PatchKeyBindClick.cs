using HarmonyLib;
using UnityEngine;

namespace NailongTeacher;

/// <summary>点击键位设置里的「切换奶龙形象」行时进入按键捕获。</summary>
[HarmonyPatch(typeof(UIKeyBindCell), "OnBindClick")]
internal static class PatchKeyBindClick
{
    private static bool Prefix(UIKeyBindCell __instance)
    {
        if (__instance == null || __instance.cmdType != PatchKeyBindList.Placeholder)
        {
            return true;
        }
        NailongKeyConfig.BeginCapture();
        MsgCenter.Broadcast(292);
        return false;
    }
}
