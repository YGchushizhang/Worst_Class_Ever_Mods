using System.Collections.Generic;
using Rewired;
using UnityEngine;

namespace LaoDa;

/// <summary>挂在本机学生身上的「man！」冲刺逻辑。</summary>
internal sealed class LaoDaDashComponent : UnitComponent
{
    private const float HitRadius = 1.3f;

    private bool dashing;

    private float dashEndTime;

    private float nextDashTime;

    private Vector3 dashDirection;

    private readonly HashSet<ulong> hitUnits = new HashSet<ulong>();

    public override void OnUpdate(float iDt)
    {
        Unit player = owner;
        if (player == null || !player.isActived)
        {
            dashing = false;
            return;
        }

        if (dashing)
        {
            if (Time.unscaledTime >= dashEndTime)
            {
                dashing = false;
            }
            else
            {
                CheckUnitHit(player);
            }
        }

        if (!LaoDaAbility.IsActive || dashing || player.IsDead || player.IsStun || player.IsSitting)
        {
            return;
        }
        if (Time.unscaledTime < nextDashTime)
        {
            return;
        }
        if (!DashPressed())
        {
            return;
        }
        StartDash(player);
    }

    public override void OnFixedUpdate(float iDt)
    {
        if (!dashing)
        {
            return;
        }
        Unit player = owner;
        if (player == null || !player.isActived || player.IsDead)
        {
            dashing = false;
            return;
        }
        ForceComponent force = player.GetComponent<ForceComponent>();
        if (force == null)
        {
            dashing = false;
            return;
        }
        player.GetComponent<InputComponent>()?.ForceStopMove();
        force.SetVelocity(dashDirection * (LaoDaAbility.DashDistance / LaoDaAbility.DashDuration), includeY: false);
    }

    private void StartDash(Unit player)
    {
        Vector3 direction = Vector3.forward;
        Camera camera = Camera.main;
        if (camera != null)
        {
            direction = camera.transform.forward;
        }
        direction.y = 0f;
        if (direction.sqrMagnitude < 0.0001f)
        {
            Vector3 euler = player.Rotation;
            direction = Quaternion.Euler(0f, euler.y, 0f) * Vector3.forward;
        }
        dashDirection = direction.normalized;

        dashing = true;
        dashEndTime = Time.unscaledTime + LaoDaAbility.DashDuration;
        nextDashTime = Time.unscaledTime + LaoDaAbility.CurrentDashCooldown;
        hitUnits.Clear();
        LaoDaNet.BroadcastSound(LaoDaSoundKind.Dash);
    }

    /// <summary>冲刺途中撞到老师或学生都会将其击晕；同一次冲刺对同一目标只触发一次，冲刺本身不会被撞人打断。</summary>
    private void CheckUnitHit(Unit player)
    {
        if (!MonoSingletonT<UnitManager>.IsSingletonActive())
        {
            return;
        }
        List<Unit> hits = null;
        foreach (KeyValuePair<ulong, Unit> pair in MonoSingletonT<UnitManager>.Instance.unitsDict)
        {
            Unit unit = pair.Value;
            if (unit == null || unit == player || !unit.isActived || unit.IsDead)
            {
                continue;
            }
            if (!unit.IsTeacher && !unit.IsStudent)
            {
                continue;
            }
            if (hitUnits.Contains(unit.UID))
            {
                continue;
            }
            if ((unit.Position - player.Position).sqrMagnitude > HitRadius * HitRadius)
            {
                continue;
            }
            hits ??= new List<Unit>();
            hits.Add(unit);
        }
        if (hits == null)
        {
            return;
        }
        for (int i = 0; i < hits.Count; i++)
        {
            Unit target = hits[i];
            hitUnits.Add(target.UID);
            LaoDaNet.SendStun(player, target.UID);
        }
    }

    private static bool DashPressed()
    {
        try
        {
            if (!ReInput.isReady)
            {
                return false;
            }
            Player rewiredPlayer = ReInput.players.GetPlayer(0);
            if (rewiredPlayer == null)
            {
                return false;
            }
            int actionId = ReInput.mapping.GetActionId("ActiveMac");
            if (actionId >= 0)
            {
                return IsGameplayInputReadable() && rewiredPlayer.GetButtonDown(actionId);
            }
        }
        catch (System.Exception)
        {
        }
        return IsGameplayInputReadable() && Input.GetKeyDown(KeyCode.G);
    }

    private static bool IsGameplayInputReadable()
    {
        if (!MonoSingletonT<InputManager>.IsSingletonActive())
        {
            return true;
        }
        return MonoSingletonT<InputManager>.Instance.CanReadGameplayInput;
    }
}
