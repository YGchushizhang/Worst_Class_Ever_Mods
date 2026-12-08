using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using MultiRoleKey;
using UnityEngine;

namespace ClaudeMod
{
    /// <summary>
    /// Claude 的右键技能「封号」：朝准星方向命中一名学生，
    /// 封掉与其同一种角色模型（核心类型 + 原版外观）的全部学生。
    /// 体力消耗与冷却由核心提供的独立房间设置项控制。
    /// </summary>
    internal static class ClaudeSkill
    {
        /// <summary>技能编号，向核心注册房间设置配置时使用。</summary>
        public const int SkillId = 1004001;

        /// <summary>技能默认体力消耗（房间设置未改动时）。</summary>
        public const float DefaultEnergy = 15f;

        /// <summary>技能默认冷却时间（房间设置未改动时）。</summary>
        public const float DefaultCooldown = 6f;

        private const float MaxAimDistance = 60f;

        public static void Cast(Unit teacher, SkillComponent skill)
        {
            if (teacher == null || skill == null)
            {
                return;
            }
            if (teacher.IsDead || teacher.IsStun || teacher.CurrentCatchUnit != null)
            {
                return;
            }
            InputComponent input = teacher.GetComponent<InputComponent>();
            if (input != null && input.IsControlLocked)
            {
                return;
            }
            if (skill.RightSkillRemaining > 0f)
            {
                if (MonoSingletonT<GameNotifyManager>.IsSingletonActive())
                {
                    MonoSingletonT<GameNotifyManager>.Instance.ShowRejected("Tips_SkillCooldown");
                }
                return;
            }
            // 体力：上课中免费，否则按技能自己的房间设置扣除
            bool classing = MonoSingletonT<ClassroomManager>.IsSingletonActive()
                && MonoSingletonT<ClassroomManager>.Instance.curState == EClassroomState.Classing;
            float cost = Core.GetSkillEnergyCost(SkillId, DefaultEnergy);
            if (!classing && !skill.DebugInfiniteEnergy && !skill.UseSkillEnergy(cost))
            {
                if (MonoSingletonT<GameNotifyManager>.IsSingletonActive())
                {
                    MonoSingletonT<GameNotifyManager>.Instance.ShowRejected("Unit_Skill_InsufficientEnergy");
                }
                return;
            }
            // 冷却：使用技能自己的独立配置，不与其他技能共用
            ApplyCooldown(skill, Core.GetSkillCooldown(SkillId, DefaultCooldown));

            teacher.GetComponent<AnimationComponent>()?.PlayAnimSync("Throw3");

            Vector3 origin;
            Vector3 direction;
            Camera camera = teacher.GetComponent<CameraComponent>()?.MainCamera;
            if (camera != null && camera.transform != null)
            {
                origin = camera.transform.position;
                direction = AimDirection(camera, origin);
            }
            else
            {
                origin = teacher.Position + Vector3.up * 1.4f;
                direction = teacher.transform != null ? teacher.transform.forward : Vector3.forward;
            }

            Unit target = FindTarget(origin, direction);
            if (target == null)
            {
                target = FindByCone(origin, direction);
            }
            if (target == null)
            {
                Notify("封号：没有瞄准到学生");
                return;
            }

            string kind = KindKey(target);
            int affected = 0;
            Dictionary<ulong, Unit> units = MonoSingletonT<UnitManager>.IsSingletonActive()
                ? MonoSingletonT<UnitManager>.Instance.unitsDict
                : null;
            if (units != null)
            {
                foreach (KeyValuePair<ulong, Unit> pair in units)
                {
                    Unit unit = pair.Value;
                    if (unit == null || unit == target || !unit.isActived || unit.IsDead || !unit.IsStudent)
                    {
                        continue;
                    }
                    if (!string.Equals(KindKey(unit), kind, StringComparison.Ordinal))
                    {
                        continue;
                    }
                    if (Stun(unit))
                    {
                        affected++;
                    }
                }
            }
            if (Stun(target))
            {
                affected++;
            }
            Notify(affected > 0 ? "封号：封掉 " + affected + " 名学生" : "封号：目标未被封号");
        }

        /// <summary>优先用准星（屏幕中心）射线方向，朝鼠标方向攻击。</summary>
        private static Vector3 AimDirection(Camera camera, Vector3 origin)
        {
            Vector3 direction = camera.transform.forward;
            var center = new Vector3(Screen.width * 0.5f, Screen.height * 0.5f, 0f);
            RaycastHit hit;
            if (Physics.Raycast(camera.ScreenPointToRay(center), out hit, MaxAimDistance,
                    ConstantDefine.MouseAimMask, QueryTriggerInteraction.Ignore))
            {
                Vector3 aimed = hit.point - origin;
                if (aimed.sqrMagnitude > 0.0001f)
                {
                    direction = aimed.normalized;
                }
            }
            return direction;
        }

        private static Unit FindTarget(Vector3 origin, Vector3 direction)
        {
            if (direction.sqrMagnitude < 0.0001f)
            {
                return null;
            }
            RaycastHit[] hits = Physics.RaycastAll(origin, direction.normalized, MaxAimDistance,
                ConstantDefine.MouseAimMask, QueryTriggerInteraction.Ignore);
            if (hits == null || hits.Length == 0)
            {
                return null;
            }
            Array.Sort(hits, (a, b) => a.distance.CompareTo(b.distance));
            for (int i = 0; i < hits.Length; i++)
            {
                Unit unit = hits[i].collider != null ? hits[i].collider.GetComponentInParent<Unit>() : null;
                if (unit != null && unit.isActived && !unit.IsDead && unit.IsStudent)
                {
                    return unit;
                }
            }
            return null;
        }

        /// <summary>射线打不到学生碰撞体时，按准星附近的小锥形取最近的学生。</summary>
        private static Unit FindByCone(Vector3 origin, Vector3 direction)
        {
            Dictionary<ulong, Unit> units = MonoSingletonT<UnitManager>.IsSingletonActive()
                ? MonoSingletonT<UnitManager>.Instance.unitsDict
                : null;
            if (units == null || direction.sqrMagnitude < 0.0001f)
            {
                return null;
            }
            Vector3 forward = direction.normalized;
            Unit best = null;
            float bestDistance = float.MaxValue;
            foreach (KeyValuePair<ulong, Unit> pair in units)
            {
                Unit unit = pair.Value;
                if (unit == null || !unit.isActived || unit.IsDead || !unit.IsStudent || unit.transform == null)
                {
                    continue;
                }
                Vector3 toBody = unit.Position + Vector3.up * 1f - origin;
                float distance = toBody.magnitude;
                if (distance < 0.3f || distance > MaxAimDistance)
                {
                    continue;
                }
                // 15 度以内的学生视为被瞄准
                if (Vector3.Dot(toBody / distance, forward) < 0.966f)
                {
                    continue;
                }
                if (distance < bestDistance)
                {
                    bestDistance = distance;
                    best = unit;
                }
            }
            return best;
        }

        /// <summary>
        /// 角色模型种类：核心返回的 fatfish/penguin 等直接作为一类；
        /// 原版学生返回 vanilla:外观编号，按编号区分。
        /// </summary>
        private static string KindKey(Unit unit)
        {
            return Core.GetStudentKind(unit);
        }

        private static bool Stun(Unit unit)
        {
            StudentStunComponent stun = unit.GetComponent<StudentStunComponent>();
            if (stun == null || stun.isStuned)
            {
                return false;
            }
            stun.GetStun(EStunType.Chalk);
            return true;
        }

        /// <summary>把技能冷却写进原版冷却字段，让右下角冷却条正常倒计时。</summary>
        private static void ApplyCooldown(SkillComponent skill, float cooldown)
        {
            float value = Mathf.Max(0f, cooldown);
            MethodInfo duration = AccessTools.PropertySetter(typeof(SkillComponent), "RightSkillDuration");
            MethodInfo remaining = AccessTools.PropertySetter(typeof(SkillComponent), "RightSkillRemaining");
            if (duration != null)
            {
                duration.Invoke(skill, new object[] { value });
            }
            if (remaining != null)
            {
                remaining.Invoke(skill, new object[] { value });
            }
        }

        private static void Notify(string text)
        {
            try
            {
                if (MonoSingletonT<GameNotifyManager>.IsSingletonActive())
                {
                    MonoSingletonT<GameNotifyManager>.Instance.ShowCommonNotify(text, null, 1.2f);
                }
            }
            catch
            {
            }
        }
    }
}
