using System.Collections.Generic;
using UnityEngine;

namespace VoidCollision;

/// <summary>
/// 周期性让所有角色（学生/老师，含 NPC）无视掉落在地上的零食（Food 601）碰撞。
/// 只关闭「零食 vs 角色」这一对碰撞，零食之间、零食与场景、以及瞄准拾取都不受影响。
/// </summary>
public sealed class SnackCollisionWatcher : MonoBehaviour
{
    private const float Interval = 0.25f;

    /// <summary>明显飞行中的零食不算「掉在地上」（客户端零食为运动学同步、读不到速度，跳过该判断）。</summary>
    private const float FlyingSpeedSqr = 1f;

    private readonly List<CapsuleCollider> characters = new List<CapsuleCollider>();

    private readonly List<Collider> snacks = new List<Collider>();

    private float nextTick;

    private void Update()
    {
        if (Time.unscaledTime < nextTick)
        {
            return;
        }
        nextTick = Time.unscaledTime + Interval;
        if (!MonoSingletonT<UnitManager>.IsSingletonActive())
        {
            return;
        }
        Dictionary<ulong, Unit> units = MonoSingletonT<UnitManager>.Instance.unitsDict;
        if (units == null)
        {
            return;
        }
        characters.Clear();
        snacks.Clear();
        foreach (KeyValuePair<ulong, Unit> pair in units)
        {
            Unit unit = pair.Value;
            if (unit == null || !unit.isActived || unit.IsDead)
            {
                continue;
            }
            ObjectModel model = unit.model;
            if (model == null)
            {
                continue;
            }
            if (unit.IsStudent || unit.IsTeacher)
            {
                CapsuleCollider capsule = FindCapsule(unit, model);
                if (capsule != null)
                {
                    characters.Add(capsule);
                }
            }
            else if (unit.UnitSubType == EUnitSubType.Food && IsLoose(unit))
            {
                CollectSnackColliders(model);
            }
        }
        for (int i = 0; i < snacks.Count; i++)
        {
            Collider snack = snacks[i];
            if (snack == null)
            {
                continue;
            }
            for (int j = 0; j < characters.Count; j++)
            {
                CapsuleCollider capsule = characters[j];
                if (capsule == null)
                {
                    continue;
                }
                if (!Physics.GetIgnoreCollision(snack, capsule))
                {
                    Physics.IgnoreCollision(snack, capsule, true);
                }
            }
        }
    }

    private void CollectSnackColliders(ObjectModel model)
    {
        Collider[] colliders = model.GetComponentsInChildren<Collider>(true);
        for (int i = 0; i < colliders.Length; i++)
        {
            Collider collider = colliders[i];
            if (collider == null || collider.isTrigger)
            {
                continue;
            }
            // 只取属于该零食自身的碰撞体，避免把挂在其上的其它单位算进来
            if (collider.GetComponentInParent<ObjectModel>(true) != model)
            {
                continue;
            }
            snacks.Add(collider);
        }
    }

    /// <summary>是否「掉落在地上」：未被任何人持有/未装在容器里，且不是正在高速飞行。</summary>
    private static bool IsLoose(Unit unit)
    {
        RoleData role = unit.GetData<RoleData>();
        if (role == null)
        {
            return false;
        }
        if (role.NetData.MountingPointNet.MountingUID != 0)
        {
            return false;
        }
        ForceComponent force = unit.GetComponent<ForceComponent>();
        Rigidbody body = force != null ? force.rigidBody : null;
        if (body != null && !body.isKinematic && body.velocity.sqrMagnitude > FlyingSpeedSqr)
        {
            return false;
        }
        return true;
    }

    /// <summary>取角色自身的胶囊碰撞体（与游戏 InputComponent 一致，位于 ObjectModel 上）。</summary>
    private static CapsuleCollider FindCapsule(Unit unit, ObjectModel model)
    {
        CapsuleCollider capsule = model.GetComponent<CapsuleCollider>();
        if (capsule != null)
        {
            return capsule;
        }
        CapsuleCollider[] capsules = model.GetComponentsInChildren<CapsuleCollider>(true);
        for (int i = 0; i < capsules.Length; i++)
        {
            CapsuleCollider candidate = capsules[i];
            if (candidate != null && candidate.GetComponentInParent<ObjectModel>(true) == model)
            {
                return candidate;
            }
        }
        return unit.gameObject.GetComponent<CapsuleCollider>();
    }
}
