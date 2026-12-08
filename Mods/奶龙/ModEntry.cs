using System;
using System.IO;
using HarmonyLib;
using UnityEngine;
using WorstClassEver.ModAPI;

namespace NailongTeacher;

public sealed class ModEntry : IMod
{
    public static ModEntry Instance { get; private set; }

    public void OnLoad(ModContext context)
    {
        Instance = this;
        string modelPath = Path.Combine(context.ModDirectory, "nailong.vrm");
        VrmAssets.Configure(modelPath);
        NailongKeyConfig.Load(context.ConfigDirectory);
        new Harmony("worstclassever.nailongteacher").PatchAll(typeof(ModEntry).Assembly);
        GameObject watcher = new GameObject("NailongTeacherWatcher");
        UnityEngine.Object.DontDestroyOnLoad(watcher);
        watcher.AddComponent<NailongWatcher>();
        context.Log("奶龙老师 mod 已加载，模型：" + modelPath + (File.Exists(modelPath) ? "" : "（尚未找到，请把转换好的 nailong.vrm 放到上面路径）") + "；切换按键可在「键位设置」里修改");
    }

    public static bool CanToggleAppearance()
    {
        if (!MonoSingletonT<ClassroomManager>.IsSingletonActive())
        {
            return true;
        }
        return (int)MonoSingletonT<ClassroomManager>.Instance.curState != 2;
    }
}
