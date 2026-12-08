using UnityEngine;

namespace LaoDa;

/// <summary>「man！」能力状态（仅本机学生）：普通款与隐藏款时长、冲刺冷却不同。</summary>
internal static class LaoDaAbility
{
    public const float NormalDuration = 12f;

    public const float HiddenDuration = 15f;

    public const float DashDistance = 2f;

    public const float DashDuration = 0.25f;

    public const float NormalDashCooldown = 1.5f;

    public const float HiddenDashCooldown = 1f;

    public static float EndTime;

    public static bool IsHiddenVariant;

    private static Unit attachedUnit;

    public static bool IsActive => Time.unscaledTime < EndTime;

    /// <summary>当前能力的总时长（用于读条）。</summary>
    public static float CurrentDuration => IsHiddenVariant ? HiddenDuration : NormalDuration;

    /// <summary>当前能力的冲刺冷却。</summary>
    public static float CurrentDashCooldown => IsHiddenVariant ? HiddenDashCooldown : NormalDashCooldown;

    public static float Remaining
    {
        get
        {
            float value = EndTime - Time.unscaledTime;
            return value > 0f ? value : 0f;
        }
    }

    public static void Grant(bool hidden)
    {
        IsHiddenVariant = hidden;
        EndTime = Time.unscaledTime + CurrentDuration;
        EnsureDashComponent();
        LaoDaNet.BroadcastSound(LaoDaSoundKind.Laugh);
    }

    public static void Reset()
    {
        EndTime = 0f;
        IsHiddenVariant = false;
        attachedUnit = null;
    }

    public static void EnsureDashComponent()
    {
        if (!MonoSingletonT<UnitManager>.IsSingletonActive())
        {
            return;
        }
        Unit player = MonoSingletonT<UnitManager>.Instance.localPlayer;
        if (player == null || !player.IsStudent || !player.isActived)
        {
            return;
        }
        if (attachedUnit == player && player.GetComponent<LaoDaDashComponent>() != null)
        {
            return;
        }
        if (player.GetComponent<LaoDaDashComponent>() == null)
        {
            player.AddComponent(new LaoDaDashComponent());
        }
        attachedUnit = player;
    }
}
