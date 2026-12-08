using System;
using System.IO;
using HarmonyLib;
using UnityEngine;
using WorstClassEver.ModAPI;

namespace LaoDa;

public sealed class ModEntry : IMod
{
    public static ModEntry Instance { get; private set; }

    public static string ModDirectory { get; private set; }

    public static string SignTexturePath { get; private set; }

    public static string HiddenSignTexturePath { get; private set; }

    public static Action<string> LogAction { get; private set; }

    public void OnLoad(ModContext context)
    {
        Instance = this;
        ModDirectory = Path.GetFullPath(context.ModDirectory);
        SignTexturePath = Path.Combine(ModDirectory, "牢大.png");
        HiddenSignTexturePath = Path.Combine(ModDirectory, "牢大隐藏款.png");
        LogAction = context.Log;

        new Harmony("worstclassever.laoda").PatchAll(typeof(ModEntry).Assembly);

        GameObject watcher = new GameObject("LaoDaWatcher");
        UnityEngine.Object.DontDestroyOnLoad(watcher);
        watcher.AddComponent<LaoDaWatcher>();
        LaoDaAudio.SetDirectory(ModDirectory);
        watcher.AddComponent<LaoDaAudio>();

        LaoDaNet.Register();

        context.Log("牢大水 mod 已加载，牌面图片：" + SignTexturePath
            + (File.Exists(SignTexturePath) ? "" : "（未找到，请确认文件名）")
            + "；冲刺按键默认 G，可在「键位设置」里修改");
    }

    public static void Log(string message)
    {
        try
        {
            LogAction?.Invoke(message);
        }
        catch
        {
        }
        Debug.Log("[牢大水] " + message);
    }
}
