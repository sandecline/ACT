using UnityEngine;
using UnityARPG.Player;

namespace UnityARPG.Combat
{
    [DefaultExecutionOrder(100)]
    [RequireComponent(typeof(Animator))]
    public sealed class PlayerAttackPresentation : MonoBehaviour
    {
        [SerializeField] private PlayerAttackController attacks;
        private Animator animator;
        private float previousSpeed;
        private Transform weaponPivot;
        private Vector3 restWeaponPosition;
        private Vector3 restPosition;
        private Quaternion restRotation;
        private bool falling;
        private static readonly int Idle = Animator.StringToHash("Base Layer.Idle");
        private static readonly int Heavy = Animator.StringToHash("Base Layer.HeavyAttack");
        private static readonly int ChargedHeavy = Animator.StringToHash("Base Layer.ChargedHeavyAttack");
        private static readonly int Pursuit = Animator.StringToHash("Base Layer.PursuitSlash");
        private static readonly int Breaker = Animator.StringToHash("Base Layer.BreakerSlash");
        private static readonly int Sheathe = Animator.StringToHash("Base Layer.Sheathe");
        private static readonly int DrawSlash = Animator.StringToHash("Base Layer.DrawSlash");
        private static readonly int[] IaiStates =
        {
            Animator.StringToHash("Base Layer.IaiFlash"),
            Animator.StringToHash("Base Layer.IaiCross"),
            Animator.StringToHash("Base Layer.IaiTrace")
        };
        private IaiBladeTrail trail;
        private Renderer[] graybox;
        private KatanaMotion motion;
        public KatanaRig Rig { get; private set; }
        internal CombatFeedback Feedback { get; private set; }
        public bool RigVisible => Rig != null && Rig.Root.gameObject.activeSelf;
        private static readonly int[] Lights =
        {
            Animator.StringToHash("Base Layer.LightAttack"),
            Animator.StringToHash("Base Layer.LightAttack2"),
            Animator.StringToHash("Base Layer.LightAttack3"),
            Animator.StringToHash("Base Layer.LightAttack4")
        };

        private void Awake()
        {
            animator = GetComponent<Animator>();
            previousSpeed = animator.speed;
            restPosition = transform.localPosition;
            restRotation = transform.localRotation;
            weaponPivot = transform.Find("WeaponPivot");
            if (weaponPivot != null)
            {
                restWeaponPosition = weaponPivot.localPosition;
                var blade = weaponPivot.Find("Blade");
                if (blade != null && blade.TryGetComponent<Renderer>(out var renderer))
                {
                    var extension = attacks?.Snapshot?.Attacks.BladeExtension ?? 0;
                    blade.localScale += Vector3.forward * extension;
                    blade.localPosition += Vector3.forward * (extension * 0.5f);
                    trail = new IaiBladeTrail(weaponPivot, renderer.sharedMaterial, 1.38f + extension);
                }
            }
        }

        private void Start()
        {
            if (System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-unityarpg-graybox") < 0)
                SetRigVisible(true);
            if (attacks && attacks.Exchange && attacks.Exchange.Opponent && weaponPivot)
            {
                var blade = weaponPivot.Find("Blade");
                if (blade && blade.TryGetComponent<Renderer>(out var mesh))
                {
                    var node = new GameObject("CombatFeedback");
                    node.transform.SetParent(attacks.transform, false);
                    Feedback = node.AddComponent<CombatFeedback>();
                    Feedback.Initialize(attacks, mesh.sharedMaterial, this);
                }
            }
        }

        [ContextMenu("切换骨架与灰盒（运行时）")]
        private void ToggleRig()
        {
            if (Application.isPlaying) SetRigVisible(!RigVisible);
        }

        public void SetRigVisible(bool visible)
        {
            if (visible == RigVisible) return;
            if (Rig == null)
            {
                var profile = Resources.Load<KatanaRigProfile>(KatanaRigProfile.Resource);
                if (!profile || !profile.Available || attacks == null || !attacks.GetComponent<PlayerMotor>()
                    || !attacks.GetComponent<PlayerHitReaction>() || !attacks.GetComponent<PlayerDodgeController>()) return;
                graybox = GetComponentsInChildren<Renderer>(true);
                Rig = new KatanaRig(transform, profile, attacks.Snapshot.Attacks.BladeExtension);
                motion = new KatanaMotion(attacks);
                if (attacks.TryGetComponent<TargetHitFeedback>(out var feedback))
                    feedback.SetCharacter(Rig.Body);
            }
            Rig.Clear();
            Rig.Root.gameObject.SetActive(visible);
            foreach (var renderer in graybox)
                if (renderer != null) renderer.forceRenderingOff = visible;
            motion.Reset();
        }

        private void OnEnable()
        {
            animator.speed = 0;
            motion?.Reset();
        }

        // 把挥刀前半段放在前摇末尾，判定打开时刀刃已到身前。收招与特殊拔刀保持原采样。
        private void SampleSwing(out AttackPhase phase, out float progress)
        {
            phase = attacks ? attacks.Phase : AttackPhase.Idle;
            progress = attacks ? attacks.PhaseProgress : 0;
            if (phase is not (AttackPhase.Windup or AttackPhase.Active)
                || attacks.CurrentKind is AttackKind.Iai or AttackKind.DrawSlash) return;
            var contact = attacks.CurrentKind is AttackKind.Heavy or AttackKind.ChargedHeavy ? 0.75f : 0.5f;
            if (phase == AttackPhase.Active)
            {
                // 蹬步接近刀尖距离时仍保持刀刃朝前，落脚后再甩向侧后方。
                var follow = attacks.CurrentKind == AttackKind.Light
                    ? (Feedback ? Feedback.LightFollowThrough(progress) : progress)
                    : Mathf.Lerp(progress, progress * progress, 0.84f);
                progress = Mathf.Lerp(contact, 1, follow);
                return;
            }
            var swing = contact > 0.7f ? 0.105f : attacks.CurrentAttackIndex == 3 ? 0.11f : 0.085f;
            var release = 1 - Mathf.Min(0.4f, swing / attacks.Timing.Windup);
            if (progress < release) progress /= release;
            else
            {
                phase = AttackPhase.Active;
                progress = contact * Mathf.InverseLerp(release, 1, progress);
            }
        }

        private void LateUpdate()
        {
            RestoreFall();
            // 只停留命中首帧的刀势，受击、切换招式与威胁判定仍按对局时间推进。
            if (Feedback && Feedback.HoldSwing) return;
            SampleSwing(out var visualPhase, out var visualTime);
            // 两种表现共用战斗时钟，保留支点采样供运行时切换和旧场景对照。
            if (RigVisible)
            {
                Rig.Apply(motion.Sample(visualPhase, visualTime));
                Rig.SampleTrail(attacks.Iai, attacks.Phase, attacks.PhaseProgress);
            }
            if (attacks == null || !attacks.Iai.Active) trail?.Clear();
            if (attacks != null && attacks.IsGrabbed)
            {
                Sample(Idle, 0);
                RestoreWeaponPosition();
                var grab = attacks.Grab;
                var tilt = Mathf.SmoothStep(0, 1, grab.Slam) * (1 - grab.Rise);
                transform.SetLocalPositionAndRotation(restPosition + Vector3.up * (0.29f * tilt),
                    restRotation * Quaternion.Euler(-86 * tilt, 0, -6 * tilt));
                falling = true;
                return;
            }
            if (attacks != null && attacks.IsExecuting)
            {
                var action = attacks.Execution;
                Sample(Heavy, Mathf.Min(0.9999f, (action.Align + action.Thrust + action.Withdraw) / 3));
                return;
            }
            if (attacks != null && attacks.Stance.Active)
            {
                Sample(Sheathe, Mathf.Min(0.9999f, attacks.Stance.Progress));
                return;
            }
            if (attacks != null && (attacks.Defense.IsGuarding || attacks.Defense.IsParrying))
            {
                // 灰盒复用突刺准备段举刀，实际防御判定由 C# 状态决定。
                Sample(Heavy, attacks.Defense.IsParrying ? 0.32f : 0.26f);
                return;
            }
            if (attacks == null || !attacks.IsAttacking)
            {
                Sample(Idle, 0);
                RestoreWeaponPosition();
                return;
            }
            if (attacks.IsCharging)
            {
                Sample(Heavy, attacks.ChargeProgress / 3);
                return;
            }
            var segment = attacks.Phase == AttackPhase.Windup ? 0 : attacks.Phase == AttackPhase.Active ? 1 : 2;
            // 临时动画的三等段映射到真实阶段进度，调前后摇无需修改动画事件。
            var heavy = attacks.CurrentKind == AttackKind.Heavy || attacks.CurrentKind == AttackKind.ChargedHeavy;
            var state = attacks.CurrentKind switch
            {
                AttackKind.Heavy => Heavy,
                AttackKind.ChargedHeavy => ChargedHeavy,
                AttackKind.Pursuit => Pursuit,
                AttackKind.Breaker => Breaker,
                AttackKind.DrawSlash => DrawSlash,
                AttackKind.Iai => IaiStates[Mathf.Max(0, attacks.Iai.Level - 1)],
                _ => Lights[attacks.CurrentAttackIndex]
            };
            // 松开或蓄满自动出招时，从已蓄到的准备姿态继续，不先跳回待机位置。
            var progress = heavy && attacks.Phase == AttackPhase.Windup
                ? Mathf.Lerp(attacks.ReleasedChargeProgress, 1, attacks.PhaseProgress) / 3
                : (segment + attacks.PhaseProgress) / 3;
            Sample(state, Mathf.Min(0.9999f, progress));
            if (attacks.Iai.Active)
                trail?.Sample(attacks.Iai, attacks.Phase);
            else if (!heavy && attacks.CurrentKind != AttackKind.DrawSlash)
                RestoreWeaponPosition();
        }

        private void RestoreWeaponPosition()
        {
            // 轻击没有位置曲线；重击中断或切换后显式恢复武器，避免残留突刺偏移。
            if (weaponPivot != null)
                weaponPivot.localPosition = restWeaponPosition;
        }

        private void Sample(int state, float progress)
        {
            if (!animator.isActiveAndEnabled || animator.runtimeAnimatorController == null)
                return;
            animator.Play(state, 0, progress);
            animator.Update(0);
        }

        private void RestoreFall()
        {
            if (!falling) return;
            transform.SetLocalPositionAndRotation(restPosition, restRotation);
            falling = false;
        }

        private void OnDestroy() => Rig?.ReleaseMeshes();

        private void OnDisable()
        {
            RestoreFall();
            Rig?.Clear();
            trail?.Clear();
            if (animator == null)
                return;
            Sample(Idle, 0);
            RestoreWeaponPosition();
            animator.speed = previousSpeed;
        }
    }
}
