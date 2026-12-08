using System;
using System.IO;
using UnityEngine;

namespace NailongTeacher;

/// <summary>切换形象的按键配置，注册进游戏「键位设置」界面。</summary>
public static class NailongKeyConfig
{
    [Serializable]
    private sealed class Data
    {
        public string toggleKey = "F10";
    }

    private static readonly KeyCode[] allKeys = BuildKeys();

    private static string configPath;

    private static KeyCode toggleKey = KeyCode.F10;

    private static bool capturing;

    public static KeyCode ToggleKey => toggleKey;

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
            Debug.LogWarning("[奶龙] 读取键位配置失败：" + ex.Message);
        }
        Debug.Log("[奶龙] 当前切换形象按键：" + toggleKey);
    }

    public static void BeginCapture()
    {
        capturing = true;
    }

    public static void CancelCapture()
    {
        capturing = false;
    }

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
            if (key != KeyCode.Escape && key != KeyCode.None && Input.GetKeyDown(key))
            {
                Apply(key);
                capturing = false;
                MsgCenter.Broadcast(292);
                return true;
            }
        }
        return false;
    }

    private static void Apply(KeyCode key)
    {
        toggleKey = key;
        Debug.Log("[奶龙] 切换形象按键已设为：" + key);
        try
        {
            if (!string.IsNullOrEmpty(configPath))
            {
                File.WriteAllText(configPath, JsonUtility.ToJson(new Data { toggleKey = key.ToString() }, true));
            }
        }
        catch (Exception ex)
        {
            Debug.LogWarning("[奶龙] 保存键位配置失败：" + ex.Message);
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

    public static string DisplayName()
    {
        return capturing ? "请按任意键…" : toggleKey.ToString();
    }
}
