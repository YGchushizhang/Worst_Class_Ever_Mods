using UnityEngine;

namespace StudentParkour;

/// <summary>奔跑判定与动画（学生 + 老师）。</summary>
internal static class SprintController
{
    private static bool sprintAnimationOn;

    private static Unit animationUnit;

    /// <summary>
    /// 能不能跑：
    /// 必须按着冲刺键 + 在往前走（不能倒退跑）+ 没被控制锁定 + 状态正常。
    /// 学生和老师共用，区别只在允许的状态不同。
    /// </summary>
    internal static bool CanSprint(Unit unit, InputComponent input)
    {
        ParkourConfig config = ParkourConfig.Current;
        if (!config.runEnabled || unit == null || input == null)
        {
            return false;
        }
        if (!unit.isActived || unit.IsDead || unit.IsStun || unit.IsSitting || unit.IsOnBed)
        {
            return false;
        }
        if (unit.GetComponent<BeCatchedComponent>()?.catcher != null)
        {
            return false;
        }
        if (!AllowedState(unit))
        {
            return false;
        }
        if (input.IsControlLocked)
        {
            return false;
        }
        // 倒退时不触发奔跑（和老师原版一致）
        if (input.inputDir.z < 0f)
        {
            return false;
        }
        if (input.inputDir.sqrMagnitude <= 0.001f)
        {
            return false;
        }
        return SprintKeyHeld();
    }

    /// <summary>学生只能在站立/移动时跑；老师额外允许在“抓人”状态(202)下跑。</summary>
    private static bool AllowedState(Unit unit)
    {
        int state = unit.CurState();
        if (state == 0 || state == 1)
        {
            return true;
        }
        return unit.IsTeacher && state == 202;
    }

    /// <summary>
    /// 冲刺键是否按住。
    /// 优先用游戏自己的 Rewired 判定（左 Shift 就是 Sprint 键，且会自动避开 UI/输入框），
    /// 万一 Rewired 没就绪就退回直接读键盘。
    /// </summary>
    private static bool SprintKeyHeld()
    {
        if (MonoSingletonT<InputManager>.IsSingletonActive())
        {
            InputManager manager = MonoSingletonT<InputManager>.Instance;
            if (manager.CanReadGameplayInput)
            {
                return manager.IsSprintHeld;
            }
            return false;
        }
        return Input.GetKey(KeyCode.LeftShift);
    }

    /// <summary>
    /// 让冲刺动画和 isRunning 保持一致。
    /// 学生模型如果没有 Sprint 参数会抛异常，这里静默忽略，速度照常生效。
    /// </summary>
    internal static void SyncSprintAnimation(Unit unit, InputComponent input)
    {
        ParkourConfig config = ParkourConfig.Current;
        bool running = config.runAnimation && input.isRunning;
        if (animationUnit != unit)
        {
            sprintAnimationOn = false;
            animationUnit = unit;
        }
        if (sprintAnimationOn == running)
        {
            return;
        }
        AnimationComponent animation = unit.GetComponent<AnimationComponent>();
        if (animation == null)
        {
            return;
        }
        sprintAnimationOn = running;
        try
        {
            animation.PlayAnimSync("Sprint", ESyncAnimType.Bool, running ? "true" : "false");
        }
        catch
        {
            // 模型没有 Sprint 参数时静默忽略
            sprintAnimationOn = false;
        }
    }

    internal static void Reset()
    {
        sprintAnimationOn = false;
        animationUnit = null;
    }
}
