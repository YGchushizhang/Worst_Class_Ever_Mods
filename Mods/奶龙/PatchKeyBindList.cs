using System;
using System.Collections.Generic;
using HarmonyLib;
using UnityEngine;
using UnityEngine.UI;

namespace NailongTeacher;

/// <summary>在「键位设置」列表末尾追加一行「切换奶龙形象」（大肥鱼占第 1 行、凑企鹅占第 2 行，奶龙用第 3 行）。</summary>
[HarmonyPatch(typeof(UI_KeyBindSettingContainer), "RefreshKeyBindList")]
internal static class PatchKeyBindList
{
    public const eCmdType Placeholder = (eCmdType)9997;

    private static readonly AccessTools.FieldRef<UI_KeyBindSettingContainer, List<eCmdType>> currentCmdsRef =
        AccessTools.FieldRefAccess<UI_KeyBindSettingContainer, List<eCmdType>>("currentCmds");

    private static readonly AccessTools.FieldRef<UIKeyBindCell, Text> boundKeyNameRef =
        AccessTools.FieldRefAccess<UIKeyBindCell, Text>("boundKeyName");

    private static void Postfix(UI_KeyBindSettingContainer __instance)
    {
        try
        {
            if (__instance == null || __instance.keyBindList == null)
            {
                return;
            }
            List<eCmdType> cmds = currentCmdsRef.Invoke(__instance);
            if (cmds == null)
            {
                return;
            }
            // 依次尝试第 cmds.Count+2 / +1 / +0 行，兼容其它形象 mod 未安装的情况
            UILableCtrl ctrl = __instance.keyBindList.GetCtrlByIdx(cmds.Count + 2)
                ?? __instance.keyBindList.GetCtrlByIdx(cmds.Count + 1)
                ?? __instance.keyBindList.GetCtrlByIdx(cmds.Count);
            UIKeyBindCell cell = ctrl as UIKeyBindCell;
            if (cell != null && cell.keyBindCtrl != null)
            {
                cell.SetVisible(true);
                cell.UpdateCmdType(Placeholder);
                cell.keyBindCtrl.SetName("切换奶龙形象");
                Text keyName = boundKeyNameRef.Invoke(cell);
                if (keyName != null)
                {
                    keyName.text = NailongKeyConfig.DisplayName();
                    keyName.gameObject.SetActive(true);
                }
                if (cell.resetButton != null)
                {
                    cell.resetButton.SetActive(false);
                }
            }
        }
        catch (Exception ex)
        {
            Debug.LogWarning("[奶龙] 键位设置注入失败：" + ex.Message);
        }
    }
}
