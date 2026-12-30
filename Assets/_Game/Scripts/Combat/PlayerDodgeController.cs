using UnityARPG.Input;
using UnityARPG.Player;
using UnityEngine;

namespace UnityARPG.Combat
{
    public enum DodgePhase { Idle, Moving, Recovery }

    [DefaultExecutionOrder(-45)]
    [DisallowMultipleComponent]
    [RequireComponent(typeof(PlayerMotor), typeof(PlayerAttackController), typeof(DamageReceiver))]
    public sealed class PlayerDodgeController : MonoBehaviour
    {
        [SerializeField, Min(0.01f)] private float distance = 3;
        [SerializeField, Min(0.01f)] private float moveDuration = PlayerDodgeConfig.DefaultMoveDuration;
        [SerializeField, Min(0)] private float recoveryDuration = 0.15f;
        [SerializeField, Min(0)] private float cooldown = 0.35f;
        [SerializeField, Min(0)] private float invulnerabilityStart = PlayerDodgeConfig.DefaultStart;
        [SerializeField, Min(0)] private float invulnerabilityEnd = PlayerDodgeConfig.DefaultEnd;
        private PlayerInputReader input;
        private PlayerMotor motor;
        private CharacterController controller;
        private PlayerAttackController attacks;
        private PlayerHitReaction hitReaction;
        private DamageReceiver receiver;
        private float elapsed;
        private double nextAllowedTime;
        private double requestDeadline;
        private int requestBinding;
        private PlayerDodgeConfig Config => attacks?.Snapshot?.Dodge;

        public DodgePhase Phase { get; private set; }
        internal event System.Action DodgeStarted;
        public bool IsDodging => isActiveAndEnabled && Phase != DodgePhase.Idle;
        public Vector3 Direction { get; private set; }
        public Vector3 FrameDisplacement { get; private set; }
        public bool FaceTravelDirection { get; private set; }
        public float Distance => Config?.Distance ?? distance;
        public float MoveDuration => Config?.MoveDuration ?? moveDuration;
        public float RecoveryDuration => Config?.RecoveryDuration ?? recoveryDuration;
        public float Cooldown => Config?.Cooldown ?? cooldown;
        public float InputBufferDuration => Config?.InputBuffer ?? PlayerDodgeConfig.DefaultInputBuffer;
        public bool HasBufferedDodge => requestDeadline > Time.timeAsDouble && requestBinding == input.BindingRevision;
        public float Elapsed => elapsed;
        public float InvulnerabilityStart => Mathf.Clamp(Config?.InvulnerabilityStart ?? invulnerabilityStart, 0, MoveDuration);
        public float InvulnerabilityEnd => Mathf.Clamp(Config?.InvulnerabilityEnd ?? invulnerabilityEnd, InvulnerabilityStart, MoveDuration);
        // 以伤害结算时的动作进度为准；结束端不包含在内，跨窗口的大帧不整帧免伤。
        public bool IsInvulnerable => IsDodging && CanControl
            && elapsed >= InvulnerabilityStart && elapsed < InvulnerabilityEnd;
        public float CooldownRemaining => Mathf.Max(0, (float)(nextAllowedTime - Time.timeAsDouble));
        private bool MovementAvailable => motor.enabled && controller.enabled
            && receiver.Health.isActiveAndEnabled && receiver.Health.IsAlive;
        private bool CanControl => PlayerActionRules.ControlBlock(input, hitReaction) == ActionBlockReason.None
            && MovementAvailable;
        public bool CanStartDodge => StartBlockReason == ActionBlockReason.None;
        public ActionBlockReason StartBlockReason
        {
            get
            {
                if (!isActiveAndEnabled) return ActionBlockReason.Disabled;
                var blocked = PlayerActionRules.ControlBlock(input, hitReaction);
                if (blocked != ActionBlockReason.None) return blocked;
                if (!MovementAvailable) return ActionBlockReason.MovementUnavailable;
                if (IsDodging) return ActionBlockReason.AlreadyDodging;
                if (!controller.isGrounded) return ActionBlockReason.Airborne;
                if (!attacks.Stamina.CanAct) return ActionBlockReason.Exhausted;
                if (CooldownRemaining > 0) return ActionBlockReason.Cooldown;
                if (attacks.IsExecuting || attacks.IsGrabbed) return ActionBlockReason.AttackLocked;
                if (attacks.Healing.Active && !attacks.Healing.CanDodge) return ActionBlockReason.AttackLocked;
                if (attacks.Stance is { Active: true, Ready: false }) return ActionBlockReason.AttackLocked;
                if (attacks.IsAttacking && !attacks.CanCancelIntoDodge) return ActionBlockReason.AttackLocked;
                return ActionBlockReason.None;
            }
        }

        // 加载发生在本组件 Awake 之前，只读取反序列化的初始值。
        internal (float duration, float start, float end) DefaultWindow =>
            (moveDuration, invulnerabilityStart, invulnerabilityEnd);

        private void Awake()
        {
            input = GetComponent<PlayerInputReader>();
            motor = GetComponent<PlayerMotor>();
            controller = GetComponent<CharacterController>();
            attacks = GetComponent<PlayerAttackController>();
            hitReaction = GetComponent<PlayerHitReaction>();
            receiver = GetComponent<DamageReceiver>();
        }

        private void OnEnable()
        {
            input.GameplayDeactivated += CancelDodge;
            receiver.Interrupted += CancelDodge;
            receiver.Health.Died += CancelDodge;
            receiver.Health.Reset += ResetDodge;
        }

        internal void ClearDodgeBuffer() => requestDeadline = 0;

        internal bool TryConsumeRequest()
        {
            if (!input.DodgePressed && !HasBufferedDodge) return false;
            var reason = StartBlockReason;
            if (reason == ActionBlockReason.None)
            {
                ClearDodgeBuffer();
                return TryBeginDodge();
            }
            // 只等即将结束的冷却或即将打开的取消窗。重试时不延长截止时间。
            var duration = InputBufferDuration;
            if (reason is not (ActionBlockReason.Cooldown or ActionBlockReason.AttackLocked)
                || duration <= CooldownRemaining || !CanReachCancelWindow(duration))
            {
                ClearDodgeBuffer();
                return false;
            }
            if (input.DodgePressed)
            {
                requestBinding = input.BindingRevision;
                requestDeadline = Time.timeAsDouble + duration;
            }
            return false;
        }

        private bool CanReachCancelWindow(float duration)
        {
            if (!attacks.IsAttacking) return true;
            var timing = attacks.Timing;
            return !attacks.IsCharging && timing.DodgeCancelEnabled
                && timing.DodgeCancelStartTime < timing.Duration
                && timing.DodgeCancelStartTime - attacks.Elapsed < duration;
        }

        private bool TryBeginDodge()
        {
            // 攻击中由取消入口再次保护完整的闪避条件，失败时不触碰缓存与续势。
            if (attacks.IsAttacking)
            {
                if (!attacks.TryCancelIntoDodge())
                    return false;
            }
            else if (!CanStartDodge)
                return false;
            if (!attacks.Stamina.TryDodge(Time.timeAsDouble)) return false;
            elapsed = 0;
            Phase = DodgePhase.Moving;
            DodgeStarted?.Invoke();
            motor.StopPlanarMotion();
            attacks.PreserveComboForDodge();
            return true;
        }

        private void Update()
        {
            FrameDisplacement = Vector3.zero;
            if (input.IsMenuPaused)
            {
                ClearDodgeBuffer();
                return;
            }
            if (!CanControl)
            {
                CancelDodge();
                return;
            }
            if (Time.deltaTime <= 0)
                return;
            // 仅攻击组件单独停用时从此处接收请求，正常帧已在攻击推进前完成选择。
            if (!attacks.isActiveAndEnabled)
                PlayerActionRules.TryStartDodge(this);
            if (!IsDodging)
                return;
            if (elapsed == 0)
            {
                FaceTravelDirection = input.Move.sqrMagnitude > 0.0001f;
                // 镜头已更新本帧朝向；只在发动时取方向，后续输入不改变轨迹。
                Direction = FaceTravelDirection ? motor.GetMoveDirection(input.Move).normalized
                    : -Vector3.ProjectOnPlane(transform.forward, Vector3.up).normalized;
            }
            var previous = elapsed;
            elapsed += Time.deltaTime;
            // 只积分位移窗口内的时间，大帧跨过窗口时也不会超过配置距离。
            var duration = MoveDuration;
            var travelTime = Mathf.Min(elapsed, duration) - Mathf.Min(previous, duration);
            FrameDisplacement = Direction * (Distance * (travelTime / duration));
            Phase = elapsed < duration ? DodgePhase.Moving : DodgePhase.Recovery;
        }

        private void LateUpdate()
        {
            if (input.IsMenuPaused) return;
            // 等 Motor 提交本帧位移后再结束，避免最后一帧位移丢失。
            if (IsDodging && elapsed >= MoveDuration + RecoveryDuration)
            {
                EndDodge();
                attacks.DodgeCompleted();
            }
        }

        internal void CancelDodge()
        {
            ClearDodgeBuffer();
            // 正常收招保留期限，控制失效或强制中断清除这次闪避关联的续势。
            if (attacks != null && attacks.Combo.DodgePreservationUsed)
                attacks.Combo.Reset();
            EndDodge();
        }

        private void EndDodge()
        {
            if (Phase != DodgePhase.Idle)
                // 与追风窗口使用同一时钟，避免同一截止点因单精度舍入分到不同帧。
                nextAllowedTime = Time.timeAsDouble + Cooldown;
            Phase = DodgePhase.Idle;
            elapsed = 0;
            Direction = FrameDisplacement = Vector3.zero;
            FaceTravelDirection = false;
        }

        private void ResetDodge()
        {
            CancelDodge();
            nextAllowedTime = 0;
        }

        private void OnDisable()
        {
            if (input != null)
                input.GameplayDeactivated -= CancelDodge;
            if (receiver != null)
            {
                receiver.Interrupted -= CancelDodge;
                receiver.Health.Died -= CancelDodge;
                receiver.Health.Reset -= ResetDodge;
            }
            CancelDodge();
        }

        private void OnValidate()
        {
            distance = Mathf.Max(0.01f, distance);
            moveDuration = Mathf.Max(0.01f, moveDuration);
            recoveryDuration = Mathf.Max(0, recoveryDuration);
            cooldown = Mathf.Max(0, cooldown);
            invulnerabilityStart = Mathf.Clamp(float.IsFinite(invulnerabilityStart) ? invulnerabilityStart : 0.05f,
                0, moveDuration);
            invulnerabilityEnd = Mathf.Clamp(float.IsFinite(invulnerabilityEnd) ? invulnerabilityEnd : invulnerabilityStart,
                invulnerabilityStart, moveDuration);
        }
    }
}
