using UnityARPG.Input;
using UnityARPG.Combat;
using UnityEngine;

namespace UnityARPG.Player
{
    [DisallowMultipleComponent]
    [RequireComponent(typeof(CharacterController), typeof(PlayerInputReader))]
    public sealed class PlayerMotor : MonoBehaviour
    {
        [SerializeField] private Transform movementReference;
        [SerializeField, Min(0)] private float walkSpeed = 3.5f;
        [SerializeField, Min(0)] private float sprintSpeed = 5.5f;
        [SerializeField, Min(0)] private float acceleration = 20;
        [SerializeField, Min(0)] private float deceleration = 25;
        [SerializeField, Min(0)] private float turnSpeed = 540;
        [SerializeField] private float gravity = -25;
        [SerializeField, Min(0.1f)] private float terminalSpeed = 40;
        [SerializeField, Min(0.1f)] private float groundStickSpeed = 2;

        private CharacterController controller;
        private PlayerInputReader input;
        private TargetLockController targetLock;
        private PlayerAttackController attacks;
        private PlayerHitReaction hitReaction;
        private PlayerDodgeController dodge;
        private Quaternion windupOrigin;
        private LockableTarget windupTarget;
        private float windupLimit;
        private Vector3 planarVelocity;
        private float verticalVelocity;
        public bool IsGrounded { get; private set; }
        public Vector3 PlanarVelocity => planarVelocity;

        private void Awake()
        {
            controller = GetComponent<CharacterController>();
            input = GetComponent<PlayerInputReader>();
            targetLock = GetComponent<TargetLockController>();
            attacks = GetComponent<PlayerAttackController>();
            hitReaction = GetComponent<PlayerHitReaction>();
            dodge = GetComponent<PlayerDodgeController>();
            if (movementReference == null && UnityEngine.Camera.main != null)
                movementReference = UnityEngine.Camera.main.transform;
        }

        private void OnEnable()
        {
            input.FocusLost += StopPlanarMotion;
            input.GameplayDeactivated += ResetMotion;
        }

        private void Update()
        {
            if (input.IsMenuPaused) return;
            if (!controller.enabled)
            {
                ResetMotion();
                return;
            }
            var deltaTime = Time.deltaTime;
            if (deltaTime <= 0)
                return;

            if (attacks != null && attacks.IsGrabbed)
            {
                var grab = attacks.Grab;
                planarVelocity = Vector3.zero;
                verticalVelocity = 0;
                transform.rotation = Quaternion.RotateTowards(transform.rotation,
                    Quaternion.LookRotation(grab.Facing), 720 * deltaTime);
                var step = grab.Displacement();
                if (step.y <= 0) step.y -= groundStickSpeed * deltaTime * grab.Slam;
                IsGrounded = (controller.Move(step) & CollisionFlags.Below) != 0;
                return;
            }
            var attacking = attacks != null && attacks.IsAttacking;
            var executing = attacks != null && attacks.IsExecuting;
            var stunned = hitReaction != null && hitReaction.IsStunned;
            var dodging = dodge != null && dodge.IsDodging;
            var stance = attacks != null ? attacks.Stance : null;
            var healing = attacks != null && attacks.Healing.Active;
            var sheathed = stance != null && stance.Active;
            // 已按下连段首键、仍等收刀组合时，不能在两刀间插入跑步或额外回体。
            var waiting = attacks != null && attacks.SheatheInput && attacks.HasPendingChord;
            var canMove = input.IsGameplayActive && !executing && !attacking && !waiting && !stunned && !dodging && (!sheathed || stance.Ready);
            var movement = canMove ? input.Move : Vector2.zero;
            var direction = GetMoveDirection(movement);
            var wantsSprint = input.SprintHeld && input.Move.sqrMagnitude > 0.0001f;
            var sprintFraction = attacks != null && attacks.Stamina != null
                ? attacks.Stamina.Step(Time.timeAsDouble, deltaTime, canMove && !sheathed && !healing, wantsSprint && !healing, attacks.Defense)
                : canMove && wantsSprint ? 1f : 0f;
            var speed = healing ? walkSpeed * attacks.Healing.WalkRatio
                : sheathed ? walkSpeed * stance.WalkRatio : Mathf.Lerp(walkSpeed, sprintSpeed, sprintFraction);
            var previousVelocity = planarVelocity;
            var rate = movement.sqrMagnitude > 0 ? acceleration : deceleration;
            planarVelocity = Vector3.MoveTowards(planarVelocity, direction * speed, rate * deltaTime);
            if (!canMove)
                previousVelocity = planarVelocity = Vector3.zero;

            if (controller.isGrounded && verticalVelocity < 0)
                verticalVelocity = -groundStickSpeed;
            var previousVertical = verticalVelocity;
            verticalVelocity = Mathf.Max(verticalVelocity + gravity * deltaTime, -terminalSpeed);
            // 跨入生效段的大帧先完成最后一段修正，踏步和命中始终朝同一方向。
            var canStep = attacking && !stunned && !dodging && controller.isGrounded;
            if (canStep && attacks.Iai.Active && attacks.Iai.Succeeded && attacks.Iai.Direction.sqrMagnitude > 0.0001f)
                transform.rotation = Quaternion.LookRotation(attacks.Iai.Direction, Vector3.up);
            if (canStep && attacks.WindupStep > 0 && windupLimit > 0)
                CorrectWindupFacing(attacks.WindupStep);
            // 水平与垂直位移统一提交；碰撞或离地未走完的距离不向后补偿。
            if (executing)
                transform.rotation = Quaternion.RotateTowards(transform.rotation,
                    Quaternion.LookRotation(attacks.Execution.Direction), 540 * deltaTime);
            var horizontal = executing ? attacks.Execution.Step()
                : dodging ? dodge.FrameDisplacement
                : canStep ? transform.forward * LimitAttackStep(attacks.ForwardStep)
                : (previousVelocity + planarVelocity) * (0.5f * deltaTime);
            if (hitReaction != null) horizontal += hitReaction.ConsumePush(deltaTime);
            var displacement = horizontal
                + Vector3.up * ((previousVertical + verticalVelocity) * 0.5f * deltaTime);
            var collisions = controller.Move(displacement);
            IsGrounded = (collisions & CollisionFlags.Below) != 0;
            if (IsGrounded && verticalVelocity < 0)
                verticalVelocity = -groundStickSpeed;
            if ((collisions & CollisionFlags.Above) != 0 && verticalVelocity > 0)
                verticalVelocity = 0;

            var facing = targetLock != null && targetLock.IsLocked
                ? Vector3.ProjectOnPlane(targetLock.CurrentTarget.AimPosition - transform.position, Vector3.up)
                : dodging ? (dodge.FaceTravelDirection ? dodge.Direction : transform.forward) : planarVelocity;
            if (!executing && !attacking && !stunned && (!sheathed || stance.Ready) && facing.sqrMagnitude > 0.0001f)
                transform.rotation = Quaternion.RotateTowards(transform.rotation,
                    Quaternion.LookRotation(facing, Vector3.up), turnSpeed * deltaTime);
        }

        internal void BeginWindup(float limit)
        {
            windupOrigin = transform.rotation;
            windupTarget = targetLock != null ? targetLock.CurrentTarget : null;
            windupLimit = limit;
        }

        // 只限制正前方的活目标，不吸附侧面的对手。墙体和最终碰撞仍交给 CharacterController。
        private float LimitAttackStep(float distance)
        {
            if (distance <= 0 || attacks.Iai.Active) return distance;
            var gap = attacks.Snapshot.Attacks.StopGap;
            if (gap <= 0) return distance;
            var targets = LockableTarget.ActiveTargets;
            for (var i = 0; i < targets.Count; i++)
            {
                var target = targets[i];
                if (!target || !target.IsValid || target.gameObject.scene != gameObject.scene) continue;
                var offset = target.transform.position - transform.position;
                if (Mathf.Abs(offset.y) > 1.3f || Mathf.Abs(Vector3.Dot(offset, transform.right)) > 0.75f) continue;
                var depth = Vector3.Dot(offset, transform.forward);
                if (depth > 0) distance = Mathf.Min(distance, Mathf.Max(0, depth - gap));
            }
            return distance;
        }

        private void CorrectWindupFacing(float step)
        {
            // 锁定丢失或切换后不把这一刀转向另一名敌人，包括原目标已销毁的情况。
            var target = targetLock != null ? targetLock.CurrentTarget : null;
            if (!ReferenceEquals(target, windupTarget))
            {
                windupLimit = 0;
                return;
            }
            var desired = target != null
                ? Vector3.ProjectOnPlane(target.AimPosition - transform.position, Vector3.up)
                : GetMoveDirection(input.Move);
            if (desired.sqrMagnitude < 0.0001f) return;
            var bounded = Quaternion.RotateTowards(windupOrigin, Quaternion.LookRotation(desired), windupLimit);
            transform.rotation = Quaternion.RotateTowards(transform.rotation, bounded, turnSpeed * step);
        }

        public Vector3 GetMoveDirection(Vector2 movement)
        {
            var forward = movementReference != null
                ? Vector3.ProjectOnPlane(movementReference.forward, Vector3.up) : Vector3.forward;
            // 镜头接近垂直时仍保留稳定的水平朝向，避免归一化零向量。
            if (forward.sqrMagnitude < 0.0001f && movementReference != null)
                forward = Vector3.Cross(movementReference.right, Vector3.up);
            forward = forward.sqrMagnitude < 0.0001f ? Vector3.forward : forward.normalized;
            var right = Vector3.Cross(Vector3.up, forward);
            return Vector3.ClampMagnitude(forward * movement.y + right * movement.x, 1);
        }

        // 受击或闪避起步只清水平惯性，保留正在下落的垂直速度。
        public void StopPlanarMotion() => planarVelocity = Vector3.zero;

        internal void LandFromGrab(float floor)
        {
            if (!controller || !controller.enabled || !gameObject.activeInHierarchy) return;
            var drop = transform.position.y - floor;
            if (drop > 0)
                IsGrounded = (controller.Move(Vector3.down * (drop + 0.02f)) & CollisionFlags.Below) != 0;
            verticalVelocity = 0;
        }

        private void ResetMotion()
        {
            planarVelocity = Vector3.zero;
            verticalVelocity = 0;
            IsGrounded = false;
        }

        private void OnDisable()
        {
            if (input != null)
            {
                input.FocusLost -= StopPlanarMotion;
                input.GameplayDeactivated -= ResetMotion;
            }
            ResetMotion();
        }

        private void OnValidate()
        {
            gravity = Mathf.Min(gravity, -0.01f);
        }
    }
}
