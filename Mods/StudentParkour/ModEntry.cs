using HarmonyLib;
using UnityEngine;
using WorstClassEver.ModAPI;

namespace StudentParkour;

public sealed class ModEntry : IMod
{
    public void OnLoad(ModContext context)
    {
        ParkourConfig.Load(context.ConfigDirectory);

        new Harmony("worstclassever.studentparkour").PatchAll(typeof(ModEntry).Assembly);

        GameObject host = new GameObject("StudentParkourHost");
        Object.DontDestroyOnLoad(host);
        host.AddComponent<ParkourTicker>();

        ParkourConfig config = ParkourConfig.Current;
        context.Log(
            $"学生老师跑跳已加载：学生奔跑 x{config.runSpeedMultiplier:0.00}、跳跃 {config.jumpHeight:0.0} 米；" +
            $"老师跳跃 {config.teacherJumpHeight:0.0} 米（老师奔跑保持原版，不加速）");
    }
}
