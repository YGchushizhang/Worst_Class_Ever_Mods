using System;
using System.Collections.Generic;
using UnityEngine;

namespace LiangWufeng
{
    /// <summary>梁武锋的自定义走路、挥拳与锻炼动作（全部程序化，不依赖原版动画）。</summary>
    public sealed class WuFengBehaviour : MonoBehaviour
    {
        private const float PunchLungeDuration = 0.18f;
        private const float PunchLungeSpeed = 7.5f;
        private const float PunchLungeDelay = 0.1f;
        private const float PunchHitDelay = 0.1f;

        private const float ExerciseTickInterval = 1f;

        private Unit unit;
        private bool registered;
        private bool local;

        private float punchCooldown;
        private float lungeRemaining;
        private Vector3 lungeDirection;
        private float punchHitTime;
        private bool punchHitPending;
        private float punchPoseElapsed;
        private bool punchPoseActive;

        private bool exercising;
        private float exerciseElapsed;
        private float exerciseTickTimer;
        private int exerciseTicks;
        private float exerciseReadyTime;
        private float remoteExerciseElapsed;
        private WuFengSkin exerciseSkin;
        private Vector3[] exerciseBuf;
        private bool exerciseAnimActive;
        private static bool s_exerciseWarned;
        private static bool s_walkWarned;

        private WuFengSkin currentSkin;
        private bool hasLastPosition;
        private Vector3 lastPosition;
        private float walkSpeed;
        private float walkPhase;
        private float walkAmp;

        private bool walkAnimActive;
        private float walkAnimPhase;
        private WuFengSkin walkAnimSkin;
        private Vector3[] walkBuf;

        private bool walkBaseCaptured;
        private Transform walkChest;
        private Transform walkThighL;
        private Transform walkThighR;
        private Transform walkShinL;
        private Transform walkShinR;
        private Transform walkFootL;
        private Transform walkFootR;
        private Transform walkArmL;
        private Transform walkArmR;
        private Transform walkForearmL;
        private Transform walkForearmR;
        private Quaternion baseChest;
        private Quaternion baseThighL;
        private Quaternion baseThighR;
        private Quaternion baseShinL;
        private Quaternion baseShinR;
        private Quaternion baseFootL;
        private Quaternion baseFootR;
        private Quaternion baseArmL;
        private Quaternion baseArmR;
        private Quaternion baseForearmL;
        private Quaternion baseForearmR;

        private bool poseCaptured;
        private Transform poseRoot;
        private Transform poseArmL;
        private Transform poseArmR;
        private Transform poseChest;
        private Quaternion rootLocalRotation;
        private Vector3 rootLocalPosition;
        private Quaternion armLLocalRotation;
        private Quaternion armRLocalRotation;
        private Quaternion chestLocalRotation;

        private WuFengPunchData punchData;
        private WuFengSkin punchSkin;
        private Vector3[] punchVerts;
        private bool punchAnimActive;
        private bool punchCharging;
        private float punchLungeTime;
        private bool punchLungePending;

        /// <summary>左键按下的时间，用于判断普攻/杀鲸霸拳。</summary>
        private float chargeStartTime;
        private WuFengChargeEffect chargeFx;
        private WuFengSkin chargeFireSkin;
        private const float ChargeFxDelay = 0.5f;
        private const float ChargeFullTime = 3f;

        private void OnEnable()
        {
            RegisterInput();
        }

        /// <summary>由 Watcher 在模型加载后绑定逻辑单位（Unit 不是 Unity 组件，不能靠 GetComponent 获取）。</summary>
        public void Bind(Unit owner)
        {
            if (owner == null)
            {
                return;
            }
            if (unit == owner)
            {
                bool nowLocal = owner.isLocalPlayer;
                if (nowLocal != local)
                {
                    local = nowLocal;
                    if (local)
                    {
                        RegisterInput();
                    }
                    else
                    {
                        UnregisterInput();
                    }
                }
                return;
            }

            UnregisterInput();
            HideChargeFx();
            ResetPoseState();
            unit = owner;
            local = owner.isLocalPlayer;
            hasLastPosition = false;
            walkSpeed = 0f;
            walkAmp = 0f;
            if (local)
            {
                RegisterInput();
            }
            // 绑定时就预热走路动画，避免第一次迈步时卡顿
            if (WuFengAssets.Walk == null && !s_walkWarned)
            {
                s_walkWarned = true;
                Debug.LogWarning("[梁武锋] 未找到走路动画，使用程序化摆动");
            }
        }

        private void OnDisable()
        {
            UnregisterInput();
            ResetPoseState();
            if (local)
            {
                WuFengCameraEffect.Active = false;
            }
            if (punchCharging)
            {
                punchCharging = false;
                if (unit != null)
                {
                    WuFengSync.NotifyCharge(unit, false);
                }
            }
            if (exercising)
            {
                exercising = false;
                if (unit != null)
                {
                    WuFengSync.NotifyExercise(unit, false);
                }
            }
        }

        private void OnDestroy()
        {
            HideChargeFx();
            if (chargeFx != null)
            {
                UnityEngine.Object.Destroy(chargeFx.gameObject);
                chargeFx = null;
            }
        }

        private void RegisterInput()
        {
            if (registered || unit == null)
            {
                return;
            }
            local = unit.isLocalPlayer;
            if (!local)
            {
                return;
            }
            MsgCenter.Register<eCmdType, eClickType, float>(100, OnCommand);
            registered = true;
        }

        private void UnregisterInput()
        {
            if (!registered)
            {
                return;
            }
            MsgCenter.UnRegister(100, this);
            registered = false;
        }

        private void Update()
        {
            if (unit == null || unit.ID != ModEntry.UnitId)
            {
                return;
            }

            UpdateMovementSpeed();

            // local 缓存可能因单位回收/身份切换而失效，按当前单位实时纠正，避免远端单位误吃本地输入
            if (local != unit.isLocalPlayer)
            {
                local = unit.isLocalPlayer;
                if (local)
                {
                    RegisterInput();
                }
                else
                {
                    UnregisterInput();
                }
            }

            if (!local)
            {
                if (unit.isLocalPlayer)
                {
                    local = true;
                    RegisterInput();
                }
                return;
            }

            punchCooldown = Mathf.Max(0f, punchCooldown - Time.deltaTime);
            if (punchLungePending && Time.time >= punchLungeTime)
            {
                punchLungePending = false;
                lungeRemaining = PunchLungeDuration;
            }
            if (lungeRemaining > 0f)
            {
                UpdateLunge();
            }
            if (punchHitPending && Time.time >= punchHitTime)
            {
                punchHitPending = false;
                DoPunchHit();
            }
            if (punchPoseActive)
            {
                punchPoseElapsed += Time.deltaTime;
                if (punchPoseElapsed >= WuFengSync.PunchDuration)
                {
                    punchPoseActive = false;
                    RestorePunchPose();
                }
            }

            if (punchCharging && (!unit.isActived || unit.IsDead || unit.IsStun || unit.CurrentCatchUnit != null))
            {
                punchCharging = false;
                WuFengSync.NotifyCharge(unit, false);
                RestorePunchPose();
                HideChargeFx();
            }

            if (exercising)
            {
                UpdateExercise();
                if (Input.GetMouseButtonUp(1))
                {
                    StopExercise();
                }
            }
        }

        private void LateUpdate()
        {
            if (unit == null || unit.ID != ModEntry.UnitId)
            {
                return;
            }
            if (local)
            {
                WuFengCameraEffect.Active = exercising;
                WuFengCameraEffect.Phase01 = Mathf.Repeat(exerciseElapsed, 1f);
                WuFengCameraEffect.GroundY = unit.Position.y;
            }
            WuFengSkin skin = FindSkin();
            if (skin == null)
            {
                // 皮肤暂时缺失时蓄力特效仍要工作，不依赖骨骼
                UpdateChargeFx(null);
                return;
            }
            if (skin != currentSkin)
            {
                ResetPoseState();
                currentSkin = skin;
            }

            UpdateChargeFx(skin);

            bool exercisingNow = exercising || (!local && WuFengSync.IsExercising(unit.UID));
            if (exercisingNow)
            {
                RestoreWalkPose();
                if (!local)
                {
                    remoteExerciseElapsed += Time.deltaTime;
                }
                ApplyExercisePose(local ? exerciseElapsed : remoteExerciseElapsed);
                return;
            }
            if (poseCaptured || exerciseAnimActive)
            {
                RestoreExercisePose();
            }

            if (local && punchCharging)
            {
                RestoreWalkPose();
                ApplyPunchPose(0f);
                return;
            }

            bool punchingNow = false;
            float punchElapsed = 0f;
            if (local && punchPoseActive)
            {
                punchingNow = true;
                punchElapsed = punchPoseElapsed;
            }
            else if (!local && WuFengSync.TryGetPunchElapsed(unit.UID, out float remoteElapsed))
            {
                punchingNow = true;
                punchElapsed = remoteElapsed;
            }
            if (punchingNow)
            {
                RestoreWalkPose();
                ApplyPunchPose(punchElapsed);
                return;
            }

            // 远端左键按住蓄力时，播放出拳预备姿势
            if (!local && WuFengSync.IsCharging(unit.UID))
            {
                RestoreWalkPose();
                ApplyPunchPose(0f);
                return;
            }
            if (punchAnimActive)
            {
                RestorePunchPose();
            }

            ApplyWalkPose(skin);
        }

        private void OnCommand(eCmdType cmdType, eClickType clickType, float holdTime)
        {
            if (unit == null || unit.ID != ModEntry.UnitId || !local || !unit.isLocalPlayer)
            {
                return;
            }
            if (cmdType == eCmdType.UseItem)
            {
                if (clickType == eClickType.Down)
                {
                    BeginPunchCharge();
                }
                else if (clickType == eClickType.Release)
                {
                    ReleasePunchCharge();
                }
            }
            else if (cmdType == eCmdType.UseItem2)
            {
                if (clickType == eClickType.Down)
                {
                    TryStartExercise();
                }
                else if (clickType == eClickType.Release)
                {
                    StopExercise();
                }
            }
        }

        private bool CanAct()
        {
            return unit != null && unit.isActived && !unit.IsDead && !unit.IsStun
                && unit.CurrentCatchUnit == null && !exercising;
        }

        private void UpdateMovementSpeed()
        {
            Vector3 position = unit.Position;
            float dt = Time.deltaTime;
            if (hasLastPosition && dt > 0.0001f)
            {
                Vector3 delta = position - lastPosition;
                delta.y = 0f;
                float instant = delta.magnitude / dt;
                walkSpeed = Mathf.Lerp(walkSpeed, instant, 1f - Mathf.Exp(-10f * dt));
            }
            else
            {
                hasLastPosition = true;
                walkSpeed = 0f;
            }
            lastPosition = position;
        }

        /// <summary>左键按下：进入出拳预备姿势，等待松开。</summary>
        private void BeginPunchCharge()
        {
            if (punchCharging || punchPoseActive || exercising)
            {
                return;
            }
            if (!CanAct() || punchCooldown > 0f)
            {
                return;
            }
            if (unit.GetComponent<StudentItemUseComponent>()?.currentHoldUnit != null)
            {
                return;
            }
            punchCharging = true;
            chargeStartTime = Time.time;
            WuFengSync.NotifyCharge(unit, true);
            RestoreWalkPose();
            ApplyPunchPose(0f);
        }

        /// <summary>左键松开：满 3 秒放杀鲸霸拳，否则从预备姿势打出普通一拳。</summary>
        private void ReleasePunchCharge()
        {
            if (!punchCharging)
            {
                return;
            }
            punchCharging = false;
            float held = Time.time - chargeStartTime;
            WuFengSync.NotifyCharge(unit, false);
            HideChargeFx();
            bool ok = held >= ChargeFullTime ? TrySharkPunch() : TryPunch();
            if (!ok)
            {
                RestorePunchPose();
            }
        }

        /// <summary>满蓄力的杀鲸霸拳：朝鼠标方向放出鲸鱼虚影。</summary>
        private bool TrySharkPunch()
        {
            if (!CanAct() || punchCooldown > 0f || punchPoseActive)
            {
                return false;
            }
            if (unit.GetComponent<StudentItemUseComponent>()?.currentHoldUnit != null)
            {
                return false;
            }
            SkillComponent skill = unit.GetComponent<SkillComponent>();
            if (skill != null && MonoSingletonT<ClassroomManager>.IsSingletonActive()
                && !skill.TryUseAttackEnergy(WuFengRules.SharkEnergyCost))
            {
                return false;
            }

            Vector3 direction = WuFengVfx.GetMouseDirection(unit);
            // 出拳点在胸口正前方，然后沿瞄准方向（含俯仰）飞出
            Vector3 flat = direction;
            flat.y = 0f;
            if (flat.sqrMagnitude < 0.0001f)
            {
                flat = unit.transform.forward;
                flat.y = 0f;
            }
            flat.Normalize();
            Vector3 origin = unit.Position + Vector3.up * 1.2f - flat * 0.2f;
            WuFengSharkProjectile.Spawn(origin, direction, unit, 24f, false);
            WuFengTextBanner.Show(unit, direction);
            // 发射者屏幕轻微震动
            WuFengCameraEffect.Shake(0.05f, 0.16f);

            punchCooldown = Mathf.Max(0.05f,
                WuFengRules.GetFloat(WuFengRules.PunchCooldown, WuFengRules.DefaultPunchCooldown));
            punchPoseElapsed = 0f;
            punchPoseActive = true;
            RestoreWalkPose();
            WuFengSync.NotifyPunch(unit);
            WuFengSync.NotifyShark(unit, direction);
            unit.GetComponent<ForceComponent>()?.SetVelocity(Vector3.zero, includeY: false);
            return true;
        }

        private bool TryPunch()
        {
            if (!CanAct() || punchCooldown > 0f || punchPoseActive)
            {
                return false;
            }
            if (unit.GetComponent<StudentItemUseComponent>()?.currentHoldUnit != null)
            {
                return false;
            }

            SkillComponent skill = unit.GetComponent<SkillComponent>();
            if (skill != null && MonoSingletonT<ClassroomManager>.IsSingletonActive()
                && !skill.TryUseAttackEnergy(WuFengRules.PunchEnergyCost))
            {
                return false;
            }

            Vector3 forward = unit.transform.forward;
            forward.y = 0f;
            if (forward.sqrMagnitude < 0.0001f)
            {
                forward = Vector3.forward;
            }
            forward.Normalize();

            punchCooldown = Mathf.Max(0.05f,
                WuFengRules.GetFloat(WuFengRules.PunchCooldown, WuFengRules.DefaultPunchCooldown));
            lungeDirection = forward;
            punchLungePending = true;
            punchLungeTime = Time.time + PunchLungeDelay;
            punchHitPending = true;
            punchHitTime = Time.time + PunchHitDelay;
            punchPoseElapsed = 0f;
            punchPoseActive = true;

            RestoreWalkPose();
            WuFengSync.NotifyPunch(unit);
            unit.GetComponent<ForceComponent>()?.SetVelocity(Vector3.zero, includeY: false);
            return true;
        }

        private void UpdateLunge()
        {
            float dt = Time.deltaTime;
            float step = Mathf.Min(PunchLungeSpeed * dt, lungeRemaining * PunchLungeSpeed);
            lungeRemaining = Mathf.Max(0f, lungeRemaining - dt);
            if (step <= 0.0001f)
            {
                return;
            }

            Vector3 origin = unit.Position + Vector3.up * 0.9f;
            if (Physics.Raycast(origin, lungeDirection, out RaycastHit hit, step + 0.25f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)
                && !hit.transform.IsChildOf(unit.transform))
            {
                lungeRemaining = 0f;
                return;
            }

            Vector3 position = unit.Position + lungeDirection * step;
            unit.SetPosition(position);
            ForceComponent force = unit.GetComponent<ForceComponent>();
            if (force != null && force.rigidBody != null)
            {
                force.rigidBody.position = position;
                force.SetVelocity(Vector3.zero, includeY: false);
            }
        }

        private void DoPunchHit()
        {
            if (!MonoSingletonT<UnitManager>.IsSingletonActive())
            {
                return;
            }
            Vector3 forward = unit.transform.forward;
            forward.y = 0f;
            if (forward.sqrMagnitude < 0.0001f)
            {
                forward = Vector3.forward;
            }
            forward.Normalize();

            Dictionary<ulong, Unit> units = MonoSingletonT<UnitManager>.Instance.unitsDict;
            if (units == null)
            {
                return;
            }
            foreach (KeyValuePair<ulong, Unit> pair in units)
            {
                Unit target = pair.Value;
                if (target == null || target == unit || !target.isActived || target.IsDead || !target.IsStudent)
                {
                    continue;
                }
                Vector3 delta = target.Position - unit.Position;
                delta.y = 0f;
                float distance = delta.magnitude;
                if (distance > 1.8f)
                {
                    continue;
                }
                if (distance > 0.05f && Vector3.Dot(delta / distance, forward) < 0.25f)
                {
                    continue;
                }
                target.GetComponent<StudentStunComponent>()?.GetStun(EStunType.Sword, 0f);
            }
        }

        /// <summary>蓄力特效：按住左键 0.5 秒后开始显示，随蓄力时间变大变亮。</summary>
        private void UpdateChargeFx(WuFengSkin skin)
        {
            float elapsed = -1f;
            bool localUnit = unit != null && unit.isLocalPlayer;
            if (localUnit && punchCharging)
            {
                elapsed = Time.time - chargeStartTime;
            }
            else if (!localUnit && WuFengSync.TryGetChargeElapsed(unit.UID, out float remote))
            {
                elapsed = remote;
            }
            if (elapsed < ChargeFxDelay)
            {
                HideChargeFx();
                return;
            }
            // 真气从四周汇聚到脚底
            Vector3 center = unit.Position;
            if (chargeFx == null)
            {
                chargeFx = WuFengChargeEffect.Create();
            }
            float level = Mathf.Clamp01((elapsed - ChargeFxDelay) / (ChargeFullTime - ChargeFxDelay));
            chargeFx.Show(level, center);
            ShowBodyFire(skin, level);
        }

        /// <summary>蓄力时把 blend 烘焙的火焰动画套在人物身上。</summary>
        private void ShowBodyFire(WuFengSkin skin, float level)
        {
            if (chargeFireSkin != null && chargeFireSkin != skin)
            {
                chargeFireSkin.HideBodyFire();
                chargeFireSkin = null;
            }
            chargeFireSkin = skin;
            if (skin != null)
            {
                skin.ShowBodyFire(level);
            }
        }

        private void HideChargeFx()
        {
            if (chargeFx != null)
            {
                chargeFx.Hide();
            }
            if (chargeFireSkin != null)
            {
                chargeFireSkin.HideBodyFire();
                chargeFireSkin = null;
            }
        }

        private void TryStartExercise()
        {
            if (exercising || !CanAct())
            {
                return;
            }
            if (punchCharging)
            {
                punchCharging = false;
                WuFengSync.NotifyCharge(unit, false);
                RestorePunchPose();
                HideChargeFx();
            }
            if (Time.time < exerciseReadyTime)
            {
                int remaining = Mathf.CeilToInt(exerciseReadyTime - Time.time);
                Notify("锻炼冷却中：" + remaining + " 秒");
                return;
            }

            exercising = true;
            exerciseElapsed = 0f;
            exerciseTickTimer = 0f;
            exerciseTicks = 0;
            remoteExerciseElapsed = 0f;
            RestoreWalkPose();
            WuFengSync.NotifyExercise(unit, true);
        }

        private void UpdateExercise()
        {
            if (!unit.isActived || unit.IsDead || unit.IsStun || unit.CurrentCatchUnit != null)
            {
                StopExercise();
                return;
            }

            unit.GetComponent<InputComponent>()?.ForceStopMove();
            unit.GetComponent<ForceComponent>()?.SetVelocity(Vector3.zero, includeY: false);

            float dt = Time.deltaTime;
            exerciseElapsed += dt;
            exerciseTickTimer += dt;
            float maxDuration = Mathf.Max(1f,
                WuFengRules.GetFloat(WuFengRules.ExerciseMaxDuration, WuFengRules.DefaultExerciseMaxDuration));
            while (exerciseTickTimer >= ExerciseTickInterval && exerciseTicks < Mathf.FloorToInt(maxDuration))
            {
                exerciseTickTimer -= ExerciseTickInterval;
                exerciseTicks++;
                WuFengSync.NotifyTick(unit);
            }
            if (exerciseElapsed >= maxDuration)
            {
                StopExercise();
            }
        }

        private void StopExercise()
        {
            if (!exercising)
            {
                return;
            }
            exercising = false;
            RestoreExercisePose();

            float maxDuration = Mathf.Max(1f,
                WuFengRules.GetFloat(WuFengRules.ExerciseMaxDuration, WuFengRules.DefaultExerciseMaxDuration));
            float duration = Mathf.Clamp(exerciseElapsed, 0f, maxDuration);
            exerciseReadyTime = Time.time + duration * 2f;
            WuFengSync.NotifyExercise(unit, false);
            Notify("锻炼结束：体力 +" + exerciseTicks + "，上限 +" + exerciseTicks + "，冷却 " + Mathf.CeilToInt(duration * 2f) + " 秒");
        }

        private static void Notify(string message)
        {
            try
            {
                if (MonoSingletonT<GameNotifyManager>.IsSingletonActive())
                {
                    MonoSingletonT<GameNotifyManager>.Instance.ShowCommonNotify(message, null, 2f);
                }
            }
            catch (Exception ex)
            {
                Debug.LogWarning("[梁武锋] 提示显示失败：" + ex.Message);
            }
        }

        private void ApplyWalkPose(WuFengSkin skin)
        {
            bool canWalk = !unit.IsSitting && !unit.IsStun && unit.CurrentCatchUnit == null && !unit.IsDead;

            // 用游戏自己的移动状态判断：顶着墙时位置不变但仍在移动，
            // 否则会退回原版走路动画
            bool gameMoving = false;
            AnimationComponent animComp = unit.GetComponent<AnimationComponent>();
            if (animComp != null && animComp.animator != null)
            {
                gameMoving = animComp.animator.GetBool("IsMoving");
            }
            bool moving = walkSpeed > 0.2f || (local && gameMoving);
            float targetAmp = canWalk && moving ? Mathf.Clamp01(Mathf.Max(walkSpeed / 3.5f, 0.4f)) : 0f;

            // 优先播放 Blender 制作的走路动作；没有该文件时回退到程序化摆动
            WuFengPunchData walkData = WuFengAssets.Walk;
            if (walkData != null && walkData.Vertices != null && walkData.Vertices.Length > 0)
            {
                if (targetAmp <= 0.02f)
                {
                    RestoreWalkAnim();
                    return;
                }
                ApplyWalkAnim(skin, walkData, gameMoving);
                return;
            }

            if (!walkBaseCaptured)
            {
                // 只在真正开始走动时记录基准姿态，避免把写字/受击等姿势记成走路基准
                if (targetAmp <= 0.05f)
                {
                    return;
                }
                CaptureWalkBase(skin);
                if (!walkBaseCaptured)
                {
                    return;
                }
            }

            walkAmp = Mathf.MoveTowards(walkAmp, targetAmp, Time.deltaTime * 5f);
            if (walkAmp <= 0.02f)
            {
                // 停止时交还给游戏动画（写字、受击、待机等），不要一直压着骨骼
                return;
            }

            walkPhase += Time.deltaTime * Mathf.Lerp(5.5f, 9.5f, Mathf.Clamp01(walkSpeed / 5f));
            ApplyWalkBase();

            Vector3 right = unit.transform.right;
            Vector3 up = unit.transform.up;
            float s = Mathf.Sin(walkPhase);
            float amp = walkAmp;
            float leg = 26f * amp * s;

            if (walkThighL != null)
            {
                walkThighL.rotation = Quaternion.AngleAxis(-leg, right) * walkThighL.rotation;
            }
            if (walkThighR != null)
            {
                walkThighR.rotation = Quaternion.AngleAxis(leg, right) * walkThighR.rotation;
            }

            // 小腿在抬脚阶段弯曲，脚踝反向补偿让鞋底保持接近水平
            float shinL = Mathf.Max(0f, -s) * 42f * amp;
            float shinR = Mathf.Max(0f, s) * 42f * amp;
            if (walkShinL != null)
            {
                walkShinL.rotation = Quaternion.AngleAxis(shinL, right) * walkShinL.rotation;
            }
            if (walkShinR != null)
            {
                walkShinR.rotation = Quaternion.AngleAxis(shinR, right) * walkShinR.rotation;
            }
            if (walkFootL != null)
            {
                walkFootL.rotation = Quaternion.AngleAxis(-shinL * 0.55f, right) * walkFootL.rotation;
            }
            if (walkFootR != null)
            {
                walkFootR.rotation = Quaternion.AngleAxis(-shinR * 0.55f, right) * walkFootR.rotation;
            }

            if (walkArmL != null)
            {
                walkArmL.rotation = Quaternion.AngleAxis(leg * 0.9f, right) * walkArmL.rotation;
            }
            if (walkArmR != null)
            {
                walkArmR.rotation = Quaternion.AngleAxis(-leg * 0.9f, right) * walkArmR.rotation;
            }

            // 手肘随摆臂自然弯曲
            float elbow = 10f * amp;
            if (walkForearmL != null)
            {
                walkForearmL.rotation = Quaternion.AngleAxis(-elbow * (0.6f + 0.5f * Mathf.Max(0f, s)), right)
                    * walkForearmL.rotation;
            }
            if (walkForearmR != null)
            {
                walkForearmR.rotation = Quaternion.AngleAxis(-elbow * (0.6f + 0.5f * Mathf.Max(0f, -s)), right)
                    * walkForearmR.rotation;
            }

            if (walkChest != null)
            {
                walkChest.rotation = Quaternion.AngleAxis(7f * amp * s, up) * walkChest.rotation;
                walkChest.rotation = Quaternion.AngleAxis(2.5f * amp, right) * walkChest.rotation;
            }
        }

        private void CaptureWalkBase(WuFengSkin skin)
        {
            walkChest = skin.Chest;
            walkThighL = skin.ThighL;
            walkThighR = skin.ThighR;
            walkShinL = skin.ShinL;
            walkShinR = skin.ShinR;
            walkFootL = skin.FootL;
            walkFootR = skin.FootR;
            walkArmL = skin.UpperArmL;
            walkArmR = skin.UpperArmR;
            walkForearmL = skin.ForearmL;
            walkForearmR = skin.ForearmR;
            if (walkChest == null || walkThighL == null || walkThighR == null)
            {
                return;
            }
            baseChest = walkChest.localRotation;
            baseThighL = walkThighL.localRotation;
            baseThighR = walkThighR.localRotation;
            baseShinL = walkShinL != null ? walkShinL.localRotation : Quaternion.identity;
            baseShinR = walkShinR != null ? walkShinR.localRotation : Quaternion.identity;
            baseFootL = walkFootL != null ? walkFootL.localRotation : Quaternion.identity;
            baseFootR = walkFootR != null ? walkFootR.localRotation : Quaternion.identity;
            baseArmL = walkArmL != null ? walkArmL.localRotation : Quaternion.identity;
            baseArmR = walkArmR != null ? walkArmR.localRotation : Quaternion.identity;
            baseForearmL = walkForearmL != null ? walkForearmL.localRotation : Quaternion.identity;
            baseForearmR = walkForearmR != null ? walkForearmR.localRotation : Quaternion.identity;
            walkBaseCaptured = true;
        }

        private void ApplyWalkBase()
        {
            if (walkChest != null) walkChest.localRotation = baseChest;
            if (walkThighL != null) walkThighL.localRotation = baseThighL;
            if (walkThighR != null) walkThighR.localRotation = baseThighR;
            if (walkShinL != null) walkShinL.localRotation = baseShinL;
            if (walkShinR != null) walkShinR.localRotation = baseShinR;
            if (walkFootL != null) walkFootL.localRotation = baseFootL;
            if (walkFootR != null) walkFootR.localRotation = baseFootR;
            if (walkArmL != null) walkArmL.localRotation = baseArmL;
            if (walkArmR != null) walkArmR.localRotation = baseArmR;
            if (walkForearmL != null) walkForearmL.localRotation = baseForearmL;
            if (walkForearmR != null) walkForearmR.localRotation = baseForearmR;
        }

        private void RestoreWalkPose()
        {
            walkAmp = 0f;
            if (walkBaseCaptured)
            {
                ApplyWalkBase();
            }
            RestoreWalkAnim();
        }

        /// <summary>播放走路顶点动画（循环，步频跟着移动速度变化）。</summary>
        private void ApplyWalkAnim(WuFengSkin skin, WuFengPunchData data, bool gameMoving)
        {
            walkAnimSkin = skin;
            skin.BeginPunchAnim(WuFengAssets.Acquire());

            // 步频随速度加快，避免脚步明显打滑；顶着墙时保持正常步频
            float rateSpeed = gameMoving && walkSpeed < 2f ? 2f : walkSpeed;
            float rate = Mathf.Lerp(0.85f, 1.85f, Mathf.Clamp01(rateSpeed / 5f));
            walkAnimPhase = Mathf.Repeat(walkAnimPhase + Time.deltaTime * rate, 1f);

            int last = data.Vertices.Length - 1;
            float f = walkAnimPhase * last;
            int f0 = Mathf.Clamp(Mathf.FloorToInt(f), 0, last);
            int f1 = Mathf.Min(f0 + 1, last);
            float k = Mathf.Clamp01(f - f0);
            Vector3[] a = data.Vertices[f0];
            Vector3[] b = data.Vertices[f1];
            if (walkBuf == null || walkBuf.Length != a.Length)
            {
                walkBuf = new Vector3[a.Length];
            }
            for (int i = 0; i < a.Length; i++)
            {
                walkBuf[i] = Vector3.LerpUnclamped(a[i], b[i], k);
            }
            skin.SetPunchVertices(walkBuf);
            walkAnimActive = true;
        }

        private void RestoreWalkAnim()
        {
            if (walkAnimActive && walkAnimSkin != null)
            {
                walkAnimSkin.EndPunchAnim();
            }
            walkAnimActive = false;
            walkAnimSkin = null;
            walkBuf = null;
        }

        private void CaptureExercisePose(WuFengSkin skin)
        {
            poseRoot = skin.SkeletonRoot;
            poseArmL = skin.UpperArmL;
            poseArmR = skin.UpperArmR;
            poseChest = skin.Chest;
            if (poseRoot == null)
            {
                return;
            }
            rootLocalRotation = poseRoot.localRotation;
            rootLocalPosition = poseRoot.localPosition;
            if (poseArmL != null)
            {
                armLLocalRotation = poseArmL.localRotation;
            }
            if (poseArmR != null)
            {
                armRLocalRotation = poseArmR.localRotation;
            }
            if (poseChest != null)
            {
                chestLocalRotation = poseChest.localRotation;
            }
            poseCaptured = true;
        }

        private void ApplyExercisePose(float elapsed)
        {
            WuFengPunchData data = WuFengAssets.Exercise;
            WuFengSkin skin = FindSkin();
            if (skin == null || data == null || data.Vertices == null || data.Vertices.Length == 0)
            {
                if (skin != null && !s_exerciseWarned)
                {
                    s_exerciseWarned = true;
                    Debug.LogWarning("[梁武锋] 俯卧撑动画数据缺失，多人模式下别人会看到站立");
                }
                return;
            }
            exerciseSkin = skin;
            skin.BeginPunchAnim(WuFengAssets.Acquire());

            // 一秒一个俯卧撑，和体力增长节奏一致
            float t = Mathf.Repeat(Mathf.Max(0f, elapsed), 1f);
            float frame = t * (data.Vertices.Length - 1);
            int last = data.Vertices.Length - 1;
            int f0 = Mathf.Clamp(Mathf.FloorToInt(frame), 0, last);
            int f1 = Mathf.Min(f0 + 1, last);
            float k = Mathf.Clamp01(frame - f0);
            Vector3[] a = data.Vertices[f0];
            Vector3[] b = data.Vertices[f1];
            if (exerciseBuf == null || exerciseBuf.Length != a.Length)
            {
                exerciseBuf = new Vector3[a.Length];
            }
            for (int i = 0; i < a.Length; i++)
            {
                exerciseBuf[i] = Vector3.LerpUnclamped(a[i], b[i], k);
            }
            skin.SetPunchVertices(exerciseBuf);
            exerciseAnimActive = true;
        }

        private void RestoreExercisePose()
        {
            if (exerciseAnimActive && exerciseSkin != null)
            {
                exerciseSkin.EndPunchAnim();
            }
            exerciseSkin = null;
            exerciseBuf = null;
            exerciseAnimActive = false;
            poseCaptured = false;
        }

        private void ApplyPunchPose(float elapsed)
        {
            WuFengPunchData data = WuFengAssets.Punch;
            WuFengSkin skin = FindSkin();
            if (skin == null || data == null || data.Vertices == null || data.Vertices.Length == 0)
            {
                return;
            }
            punchData = data;
            punchSkin = skin;
            skin.BeginPunchAnim(WuFengAssets.Acquire());

            float frame = Mathf.Clamp01(elapsed / WuFengSync.PunchDuration) * (data.Vertices.Length - 1);
            int last = data.Vertices.Length - 1;
            int f0 = Mathf.Clamp(Mathf.FloorToInt(frame), 0, last);
            int f1 = Mathf.Min(f0 + 1, last);
            float t = Mathf.Clamp01(frame - f0);
            Vector3[] a = data.Vertices[f0];
            Vector3[] b = data.Vertices[f1];
            if (punchVerts == null || punchVerts.Length != a.Length)
            {
                punchVerts = new Vector3[a.Length];
            }
            for (int i = 0; i < a.Length; i++)
            {
                punchVerts[i] = Vector3.LerpUnclamped(a[i], b[i], t);
            }
            skin.SetPunchVertices(punchVerts);
            punchAnimActive = true;
        }

        private void RestorePunchPose()
        {
            if (punchSkin != null)
            {
                punchSkin.EndPunchAnim();
            }
            punchSkin = null;
            punchVerts = null;
            punchData = null;
            punchAnimActive = false;
        }

        private void ResetPoseState()
        {
            RestoreExercisePose();
            RestorePunchPose();
            RestoreWalkAnim();
            HideChargeFx();
            walkBaseCaptured = false;
            walkAmp = 0f;
            walkChest = null;
            walkThighL = null;
            walkThighR = null;
            walkShinL = null;
            walkShinR = null;
            walkFootL = null;
            walkFootR = null;
            walkArmL = null;
            walkArmR = null;
            walkForearmL = null;
            walkForearmR = null;
            currentSkin = null;
        }

        private WuFengSkin FindSkin()
        {
            if (unit == null || unit.model == null)
            {
                return null;
            }
            return unit.model.GetComponentInChildren<WuFengSkin>(true);
        }
    }
}
