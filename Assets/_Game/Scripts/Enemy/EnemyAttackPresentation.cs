using UnityARPG.Combat;
using UnityEngine;

namespace UnityARPG.Enemy
{
    [DefaultExecutionOrder(100)]
    [RequireComponent(typeof(Animator))]
    public sealed class EnemyAttackPresentation : MonoBehaviour
    {
        [SerializeField] private EnemyAttackController attacks;
        private Animator animator;
        private float previousSpeed;
        private Transform blade;
        private Quaternion restRotation;
        private bool posed;
        private Renderer bodyRenderer, bladeRenderer;
        private BossHazardView hazard;
        private EnemyWindupView windup;
        public BossRig Rig { get; private set; }
        public bool RigVisible => Rig != null && Rig.Root.gameObject.activeSelf;
        private static readonly int Idle = Animator.StringToHash("Base Layer.Idle");
        private static readonly int Strike = Animator.StringToHash("Base Layer.EnemyAttack");

        private void Awake()
        {
            animator = GetComponent<Animator>();
            blade = transform.Find("Blade");
            if (blade != null) restRotation = blade.localRotation;
            previousSpeed = animator.speed;
            if (attacks == null || animator.runtimeAnimatorController == null)
            {
                Debug.LogError("敌人灰盒表现缺少攻击或 Animator 引用。", this);
                enabled = false;
            }
        }

        private void Start()
        {
            if (blade && blade.TryGetComponent<Renderer>(out var sword))
            {
                blade.localScale += Vector3.forward * attacks.BladeExtension;
                windup = new EnemyWindupView(transform, blade, sword.sharedMaterial);
                if (attacks.BattlePhase != null || EncounterSelection.Drill is BossStrike.BloodMoon or BossStrike.Meteor or BossStrike.Rift)
                    hazard = new BossHazardView(transform, sword.sharedMaterial, attacks.transform.position.y);
            }
            if (System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-unityarpg-graybox") < 0)
                SetRigVisible(true);
        }

        [ContextMenu("切换首领骨架与灰盒")]
        private void ToggleRig()
        {
            if (Application.isPlaying) SetRigVisible(!RigVisible);
        }

        public void SetRigVisible(bool visible)
        {
            if (visible == RigVisible || !attacks || attacks.Approach == null || !blade) return;
            if (Rig == null)
            {
                var profile = Resources.Load<BossRigProfile>(BossRigProfile.Resource);
                if (!profile || !profile.Available || !transform.parent.TryGetComponent(out bodyRenderer)
                    || !blade.TryGetComponent(out bladeRenderer)) return;
                Rig = new BossRig(profile, transform, attacks.transform, attacks.BladeExtension);
            }
            Rig.Root.gameObject.SetActive(visible);
            bladeRenderer.forceRenderingOff = bodyRenderer.forceRenderingOff = visible;
            if (attacks.TryGetComponent<TargetHitFeedback>(out var feedback))
                feedback.SetCharacter(visible ? Rig.Body : null);
            Rig.Reset();
            windup?.Clear();
        }

        private void OnEnable()
        {
            animator.speed = 0;
            Rig?.Reset();
        }

        private void LateUpdate()
        {
            SampleGraybox();
            if (RigVisible) Rig.Sample(attacks, blade, Time.deltaTime);
            windup?.Sample(attacks, RigVisible ? Rig : null);
            hazard?.Sample(attacks);
        }

        private void SampleGraybox()
        {
            if (blade != null && (attacks.Defense?.Busy == true || attacks.CurrentStrike != BossStrike.None))
            {
                BossBladeMotion.Sample(blade, attacks);
                posed = true;
                return;
            }
            if (!attacks.IsAttacking)
            {
                Sample(Idle, 0);
                return;
            }
            var segment = attacks.Phase == AttackPhase.Windup ? 0 : attacks.Phase == AttackPhase.Active ? 1 : 2;
            // 规则计时映射到灰盒动画，前摇后撤抬起，生效前伸，后摇收回；动画不负责扣血。
            Sample(Strike, Mathf.Min(0.9999f, (segment + attacks.PhaseProgress) / 3));
            // 单招练习场沿用原片段，挥剑时另叠加从右肩拉开到左侧收剑的弧度。
            if (blade && attacks.BladeExtension > 0)
            {
                var t = attacks.PhaseProgress;
                var yaw = segment == 0 ? Mathf.Sin(Mathf.PI * t) * 65
                    : segment == 1 ? -72 * t : -72 * (1 - t);
                blade.localRotation = Quaternion.Euler(0, yaw, 0) * restRotation;
                posed = true;
            }
        }

        private void Sample(int state, float progress)
        {
            // 原灰盒动画只有位置曲线，离开连招时还要复位手动施加的旋转。
            if (posed && blade != null)
            {
                blade.localRotation = restRotation;
                posed = false;
            }
            if (animator == null || !animator.isActiveAndEnabled || animator.runtimeAnimatorController == null)
                return;
            animator.Play(state, 0, progress);
            animator.Update(0);
        }

        private void OnDisable()
        {
            windup?.Clear();
            if (animator == null)
                return;
            Sample(Idle, 0);
            animator.speed = previousSpeed;
        }
    }
}
