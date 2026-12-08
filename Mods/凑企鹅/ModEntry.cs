using System;
using System.IO;
using HarmonyLib;
using MultiRoleKey;
using UnityEngine;
using WorstClassEver.ModAPI;

namespace PenguinStudent;

public sealed class ModEntry : IMod
{
    /// <summary>向核心注册的学生类型 ID，老师技能按它匹配。</summary>
    public const string Kind = "penguin";

    public static ModEntry Instance { get; private set; }

    public void OnLoad(ModContext context)
    {
        Instance = this;
        string modelPath = Path.Combine(context.ModDirectory, "penguin.vrm");
        VrmAssets.Configure(modelPath);
        PenguinConfig.Load(context.ConfigDirectory);

        // 学生 mod 只注册自己的类型、外观与开局替换规则，开局分配由核心统一执行
        Core.RegisterStudentType(Kind, "凑企鹅", new[] { "凑企鹅", "企鹅" });
        Core.RegisterReplaceRule(Kind, PenguinConfig.NpcChance * 100f);

        new Harmony("worstclassever.penguinstudent").PatchAll(typeof(ModEntry).Assembly);
        GameObject watcher = new GameObject("PenguinStudentWatcher");
        UnityEngine.Object.DontDestroyOnLoad(watcher);
        watcher.AddComponent<PenguinWatcher>();
        PenguinAudio.SetDirectory(Path.Combine(context.ModDirectory, "音效"));
        watcher.AddComponent<PenguinAudio>();
        context.Log("凑企鹅学生 mod 已加载，模型：" + modelPath + (File.Exists(modelPath) ? "" : "（尚未找到，请把转换好的 penguin.vrm 放到上面路径）") + "；切换由核心「多角色切换键」统一调度");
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
