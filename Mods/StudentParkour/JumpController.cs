using HarmonyLib;
using UnityEngine;

namespace StudentParkour;

/// <summary>
/// 跳跃核心。
/// 原版学生被 _isConstrainedToGround 锁在地面上（所有移动都是贴地吸附），
/// 而 InputComponent.PauseGroundConstraint(秒) 正是“临时解除地面锁定”的公开接口。
/// 做法：解除地面锁定 + 给刚体一个向上的速度 + 标记 inJump，空中就由原版的物理自己接管。
/// </summary>
internal static class JumpController
{
    private static float lastJumpTime = -99f;

    /// <summary>
    /// 跳跃高度换算成起跳初速度：v = sqrt(2 * g * h)。
    /// 用 Physics.gravity 而不是局部重力，因为游戏的下落加速(1.3x)只作用在下落段，
    /// 起跳段按标准重力算出来的高度最接近玩家预期。
    /// </summary>
    private static float JumpVelocity(Unit unit)
    {
        float gravity = Mathf.Abs(Physics.gravity.y);
        if (gravity < 0.01f)
        {
            gravity = 9.81f;
        }
        float height = Mathf.Clamp(ParkourConfig.Current.JumpHeightFor(unit), 0.3f, 5f);
        return Mathf.Sqrt(2f * gravity * height);
    }

    /// <summary>
    /// 哪些状态允许起跳。
    /// 学生：站立(0)、移动(1)、坐着(100，会先站起来)、锻炼(106)
    /// 老师：站立(0)、移动(1)、抓人(202，手里还拿着学生时跳会把人一起带走，所以这里**不放行 202**)
    /// 老师和学生共同排除：被抓(102)、上柱(103)、趴床(107) 等。
    /// </summary>
    private static bool AllowedState(Unit unit)
    {
        int state = unit.CurState();
        if (state == 0 || state == 1)
        {
            return true;
        }
        if (unit.IsStudent)
        {
            return state == 100 || state == 106;
        }
        // 老师在“抓人”(202) 和“看表”(203) 状态下不允许跳，避免把人质一起弹飞
        return false;
    }

    internal static bool TryJump(Unit unit)
    {
        ParkourConfig config = ParkourConfig.Current;
        if (!config.jumpEnabled || unit == null)
        {
            return false;
        }
        // 只处理玩家自己的学生/老师
        if (!unit.IsStudent && !unit.IsTeacher)
        {
            return false;
        }
        if (!unit.isActived || unit.IsDead || unit.IsStun)
        {
            return false;
        }
        if (!AllowedState(unit))
        {
            return false;
        }
        if (Time.time - lastJumpTime < Mathf.Max(0f, config.jumpCooldown))
        {
            return false;
        }

        InputComponent input = unit.GetComponent<InputComponent>();
        ForceComponent force = unit.GetComponent<ForceComponent>();
        if (input == null || force == null || force.rigidBody == null)
        {
            return false;
        }
        // 必须踩在地上才能起跳（空中不能连跳）
        if (!input.CheckIsOnGround())
        {
            return false;
        }
        // 坐姿先站起来（学生专用，老师不会有这个状态）
        if (unit.IsStudent && unit.CurState() == 100)
        {
            unit.ExitSitState();
        }
        // 匍匐：只有学生有 StudentCrawlComponent，老师那边是 null，必须判空
        StudentCrawlComponent crawl = unit.GetComponent<StudentCrawlComponent>();
        if (crawl != null && crawl.IsCrawling)
        {
            crawl.SetCrawlingFromInput(crawling: false);
            if (!config.jumpFromCrawl)
            {
                return false;
            }
        }

        float upward = JumpVelocity(unit);
        Vector3 velocity = force.rigidBody.velocity;
        if (!config.keepMomentum)
        {
            velocity.x = 0f;
            velocity.z = 0f;
        }
        velocity.y = upward;
        force.rigidBody.velocity = velocity;

        // 解除贴地锁定，给足滞空时间
        float airTime = 2f * upward / Mathf.Max(0.01f, Mathf.Abs(Physics.gravity.y));
        input.PauseGroundConstraint(Mathf.Max(0.15f, airTime));
        input.inJump = true;
        lastJumpTime = Time.time;

        PlayJumpSound(unit);
        return true;
    }

    /// <summary>落地后复位 inJump，避免一直停留在“跳跃中”。</summary>
    internal static void Tick(Unit unit)
    {
        if (unit == null)
        {
            return;
        }
        InputComponent input = unit.GetComponent<InputComponent>();
        if (input != null && input.inJump && input.CheckIsOnGround())
        {
            input.inJump = false;
        }
    }

    internal static void Reset()
    {
        lastJumpTime = -99f;
    }

    private static void PlayJumpSound(Unit unit)
    {
        if (!MonoSingletonT<AudioManager>.IsSingletonActive())
        {
            return;
        }
        try
        {
            // 复用游戏已有的物品落地音效作为起跳声，不额外引入资源
            MonoSingletonT<AudioManager>.Instance.PlayOneShot(AudioEvents.sfx_ItemDrop_sfx, unit.Position);
        }
        catch (System.Exception)
        {
            // 音效失败不影响跳跃
        }
    }
}
