using System;
using System.Collections.Generic;
using System.IO;
using HarmonyLib;
using UnityEngine;
using UnityEngine.UI;

namespace MultiRoleKey
{
    /// <summary>
    /// 「切换角色键」的配置、按键捕获与 UI；具体切换逻辑由 Core 统一调度。
    /// </summary>
    public static class RoleSwitchKey
    {
        /// <summary>按键触发时广播的消息 ID。</summary>
        public const int SwitchMessage = 8901;

        [Serializable]
        private sealed class Data
        {
            public string toggleKey = "F8";
        }

        private static readonly KeyCode[] allKeys = BuildKeys();

        private static string configPath;
        private static KeyCode toggleKey = KeyCode.F8;
        private static bool capturing;

        /// <summary>当前「切换角色键」。</summary>
        public static KeyCode ToggleKey => toggleKey;

        /// <summary>是否正在等待玩家按键。</summary>
        public static bool Capturing => capturing;

        public static void Load(string directory)
        {
            try
            {
                Directory.CreateDirectory(directory);
                configPath = Path.Combine(directory, "keybind.json");
                if (File.Exists(configPath))
                {
                    Data data = JsonUtility.FromJson<Data>(File.ReadAllText(configPath));
                    if (data != null && TryParse(data.toggleKey, out KeyCode key))
                    {
                        toggleKey = key;
                    }
                }
            }
            catch (Exception ex)
            {
                Debug.LogWarning("[多角色切换键] 读取键位配置失败：" + ex.Message);
            }
            Debug.Log("[多角色切换键] 当前切换角色键：" + toggleKey);
        }

        public static void BeginCapture()
        {
            capturing = true;
        }

        public static void CancelCapture()
        {
            capturing = false;
        }

        /// <summary>等待按键时在 Update 里调用；返回 true 表示本帧消费了输入。</summary>
        public static bool TickCapture()
        {
            if (!capturing)
            {
                return false;
            }

            if (Input.GetKeyDown(KeyCode.Escape))
            {
                capturing = false;
                MsgCenter.Broadcast(292);
                return true;
            }

            foreach (KeyCode key in allKeys)
            {
                if (key == KeyCode.Escape || key == KeyCode.None)
                {
                    continue;
                }
                if (!Input.GetKeyDown(key))
                {
                    continue;
                }
                Apply(key);
                capturing = false;
                MsgCenter.Broadcast(292);
                return true;
            }
            return false;
        }

        private static void Apply(KeyCode key)
        {
            toggleKey = key;
            Debug.Log("[多角色切换键] 切换角色键已设为：" + key);
            try
            {
                if (!string.IsNullOrEmpty(configPath))
                {
                    File.WriteAllText(configPath, JsonUtility.ToJson(new Data { toggleKey = key.ToString() }, true));
                }
            }
            catch (Exception ex)
            {
                Debug.LogWarning("[多角色切换键] 保存键位配置失败：" + ex.Message);
            }
        }

        private static bool TryParse(string name, out KeyCode key)
        {
            key = KeyCode.None;
            if (string.IsNullOrEmpty(name))
            {
                return false;
            }
            try
            {
                key = (KeyCode)Enum.Parse(typeof(KeyCode), name, true);
                return key != KeyCode.None;
            }
            catch
            {
                return false;
            }
        }

        private static KeyCode[] BuildKeys()
        {
            Array values = Enum.GetValues(typeof(KeyCode));
            KeyCode[] keys = new KeyCode[values.Length];
            int i = 0;
            foreach (object value in values)
            {
                keys[i++] = (KeyCode)value;
            }
            return keys;
        }

        /// <summary>供键位设置界面显示的按键名。</summary>
        public static string DisplayName()
        {
            return capturing ? "请按任意键…" : toggleKey.ToString();
        }

        /// <summary>切换键按下：广播按键事件，具体切换交给 Core。</summary>
        public static void HandleSwitch()
        {
            MsgCenter.Broadcast(SwitchMessage);
            Core.HandleSwitch();
        }
    }

    /// <summary>监听「切换角色键」，把按键交给前置统一调度。</summary>
    public sealed class RoleSwitchWatcher : MonoBehaviour
    {
        private void Update()
        {
            if (RoleSwitchKey.TickCapture())
            {
                return;
            }
            if (!Input.GetKeyDown(RoleSwitchKey.ToggleKey))
            {
                return;
            }
            if (MonoSingletonT<InputManager>.IsSingletonActive())
            {
                InputManager input = MonoSingletonT<InputManager>.Instance;
                if (input.isCursorShowing || input.FrozedPlayerInput)
                {
                    return;
                }
            }
            RoleSwitchKey.HandleSwitch();
        }
    }

    /// <summary>在游戏的「键位设置」列表末尾追加一行「切换角色键」。</summary>
    [HarmonyPatch(typeof(UI_KeyBindSettingContainer), "RefreshKeyBindList")]
    internal static class PatchKeyBindList
    {
        public const eCmdType Placeholder = (eCmdType)9999;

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
                List<eCmdType> currentCmds = currentCmdsRef(__instance);
                if (currentCmds == null)
                {
                    return;
                }

                UIKeyBindCell cell = __instance.keyBindList.GetCtrlByIdx(currentCmds.Count) as UIKeyBindCell;
                if (cell == null || cell.keyBindCtrl == null)
                {
                    return;
                }

                cell.SetVisible(true);
                cell.UpdateCmdType(Placeholder);
                cell.keyBindCtrl.SetName("切换角色键");

                Text boundKeyName = boundKeyNameRef(cell);
                if (boundKeyName != null)
                {
                    boundKeyName.text = RoleSwitchKey.DisplayName();
                    boundKeyName.gameObject.SetActive(true);
                }
                if (cell.resetButton != null)
                {
                    cell.resetButton.SetActive(false);
                }
            }
            catch (Exception ex)
            {
                Debug.LogWarning("[多角色切换键] 键位设置注入失败：" + ex.Message);
            }
        }
    }

    /// <summary>点击「切换角色键」时不打开原版重绑弹窗，改为捕获任意按键。</summary>
    [HarmonyPatch(typeof(UIKeyBindCell), "OnBindClick")]
    internal static class PatchKeyBindClick
    {
        private static bool Prefix(UIKeyBindCell __instance)
        {
            if (__instance == null || __instance.cmdType != PatchKeyBindList.Placeholder)
            {
                return true;
            }
            RoleSwitchKey.BeginCapture();
            MsgCenter.Broadcast(292);
            return false;
        }
    }
}
