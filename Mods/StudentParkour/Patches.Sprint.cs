using HarmonyLib;
using UnityEngine;

namespace StudentParkour;

/// <summary>
/// 学生奔跑判定。
/// 原版：isRunning = owner.GetComponent&lt;TeacherSprintComponent&gt;()?.CanSprint ?? false;
///
/// 学生没有 TeacherSprintComponent，所以永远跑不起来 —— 这里用 Prefix 接管。
/// 老师本来就能跑，而且原版判定绑着体力消耗等平衡规则，
/// 所以老师**完全不做干预**（包括不加任何速度加成）。
/// </summary>
[HarmonyPatch(typeof(InputComponent), "UpdateSprintState")]
internal static class StudentSprintPatch
{
    private static bool Prefix(InputComponent __instance)
    {
        Unit unit = __instance.owner;
        // 老师和其他单位走原版逻辑
        if (unit == null || !unit.isLocalPlayer || !unit.IsStudent)
        {
            return true;
        }
        if (!__instance.IsActive)
        {
            __instance.isRunning = false;
            return false;
        }
        __instance.isRunning = SprintController.CanSprint(unit, __instance);
        return false;
    }
}

/// <summary>
/// 学生奔跑速度：原版乘的是 runningFactor（房间规则里的「奔跑速度倍率」，默认 1.45）。
/// 这里把那一份换算成配置里的倍率，学生填多少就是多少。
/// 老师不加任何速度加成，所以这里只处理学生。
/// </summary>
[HarmonyPatch(typeof(InputComponent), "GetCurrentMoveSpeed")]
internal static class SprintSpeedPatch
{
    private static void Postfix(InputComponent __instance, ref float __result)
    {
        Unit unit = __instance.owner;
        if (unit == null || !unit.isLocalPlayer || !unit.IsStudent || !__instance.isRunning)
        {
            return;
        }
        float applied;
        try
        {
            applied = Mathf.Max(1f, ConfigManager.MovementSetting.runningFactor);
        }
        catch (System.Exception)
        {
            // 房间规则还没初始化时，按游戏默认值算
            applied = 1.45f;
        }
        float target = Mathf.Max(1f, ParkourConfig.Current.runSpeedMultiplier);
        if (applied > 0.001f)
        {
            __result = __result / applied * target;
        }
    }
}

/// <summary>
/// 学生奔跑动画同步。
/// 老师原版有自己的冲刺动画逻辑，这里只处理学生，避免和 TeacherSprintComponent 打架。
/// </summary>
[HarmonyPatch(typeof(InputComponent), "OnUpdate")]
internal static class StudentSprintAnimationPatch
{
    private static void Postfix(InputComponent __instance)
    {
        Unit unit = __instance.owner;
        if (unit == null || !unit.isLocalPlayer || !unit.IsStudent || !__instance.IsActive)
        {
            return;
        }
        SprintController.SyncSprintAnimation(unit, __instance);
    }
}
