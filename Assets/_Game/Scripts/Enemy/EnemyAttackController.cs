using UnityARPG.Combat;
using UnityARPG.Input;
using UnityEngine;

namespace UnityARPG.Enemy
{
    [DefaultExecutionOrder(-40)]
    [DisallowMultipleComponent]
    [RequireComponent(typeof(ActorHealth))]
    public sealed class EnemyAttackController : MonoBehaviour
    {
        [SerializeField] private AttackDefinition attack;
        [SerializeField] private DamageReceiver player;
        [SerializeField] private PlayerInputReader playerInput;
        [SerializeField] private LayerMask obstructionMask;
        [SerializeField, Min(0.1f)] private float detectionRange = 2.2f;
        [SerializeField, Min(0)] private float attackInterval = 0.8f;
        private readonly MeleeHitCollector hits = new();
        private BossMotor strideMotor;
        private Vector3 strideDirection;
        private float strideDistance;
        internal float BladeExtension => config?.BladeExtension ?? 0;
        public ulong AttackSequence => hits.Sequence;
        public double LastHitTime => hits.LastHitTime;
        private ActorHealth health;
        private MeleeExchange exchange;
        private Collider playerCollider;
        private float elapsed;
        private float cooldown;
        private EnemyAttackConfig config;
        private BossCombo combo;
        private AttackTiming singleTiming;
        private double stunnedUntil;
        public EnemyPosture Posture { get; private set; }
        public ExecutionAction Execution { get; private set; }
        public BossGrab Grab { get; private set; }
        public BossPhase BattlePhase { get; private set; }
        public BossTactics Tactics { get; private set; }
        private DamageReceiver phaseTarget;
        public BossApproach Approach { get; private set; }
        public BossDefense Defense { get; private set; }
        public bool IsStunned => health != null && health.IsAlive && Time.timeAsDouble < stunnedUntil;

        public AttackDefinition Definition => attack;
        public BossStrike CurrentStrike => combo?.Strike ?? BossStrike.None;
        internal MeleeHitCollector Strikes => hits;
        internal float LinkDelay => combo?.LinkDelay ?? 0;
        internal float ReturnDelay => combo?.ReturnDelay ?? 0;
        internal bool FromReturn => combo?.FromReturn == true;
        internal bool CanParry => CurrentStrike is not (BossStrike.Shoulder or BossStrike.Grab or BossStrike.Burst or BossStrike.Meteor)
            && (CurrentStrike != BossStrike.BloodMoon || Vector3.Distance(transform.position, player.transform.position) <= config.Branches.Near);
        internal float PushDistance => CurrentStrike == BossStrike.Shoulder ? config.Branches.PushDistance : 0;
        public AttackTiming Timing => combo?.Current?.Timing ?? singleTiming;
        public AttackPhase Phase { get; private set; }
        public bool IsAttacking => isActiveAndEnabled && Phase != AttackPhase.Idle;
        public float Elapsed => elapsed;
        public float DetectionRange => config?.DetectionRange ?? detectionRange;
        public float AttackInterval => config?.AttackInterval ?? attackInterval;
        public float Damage => (combo?.Current?.Damage ?? config?.Attack.Damage ?? attack.Damage)
            * (Tactics?.Profile.Damage ?? 1);
        public bool CanIaiCounter => CanParry && (config?.CanIaiCounter ?? true);
        internal bool GroundBurst => CurrentStrike is BossStrike.Burst or BossStrike.Meteor;
        internal float WaveDepth(float t) => Mathf.Lerp(combo.Current.HitCenter.z, config.Phase.Moves.Range, t);
        public Vector3 HitCenter => combo?.Current?.HitCenter ?? config?.HitCenter ?? attack.HitCenter;
        public Vector3 HitHalfExtents => combo?.Current?.HitHalfExtents ?? config?.HitHalfExtents ?? attack.HitHalfExtents;
        public float PhaseProgress => Phase switch
        {
            AttackPhase.Windup => Mathf.Clamp01(elapsed / Timing.Windup),
            AttackPhase.Active => Mathf.Clamp01((elapsed - Timing.Windup) / Timing.Active),
            AttackPhase.Recovery => Mathf.Clamp01((elapsed - Timing.ActiveEnd) / Timing.Recovery),
            _ => 0
        };

        private bool CanAct => health != null && health.isActiveAndEnabled && health.IsAlive
            && player != null && player.isActiveAndEnabled && player.Health != null
            && player.Health.isActiveAndEnabled && player.Health.IsAlive
            && playerCollider != null && playerCollider.enabled
            && playerInput != null && playerInput.IsGameplayActive;

        private void Awake()
        {
            health = GetComponent<ActorHealth>();
            playerCollider = player != null ? player.GetComponent<Collider>() : null;
            if (attack == null || playerCollider == null || playerInput == null || playerInput.gameObject != player.gameObject)
            {
                Debug.LogError("原地敌人攻击缺少参数或玩家引用。", this);
                enabled = false;
                return;
            }
            var playerAttacks = player.GetComponent<PlayerAttackController>();
            config = playerAttacks?.Snapshot?.Enemy;
            var drill = EncounterSelection.Drill;
            var fixedStrike = drill != BossStrike.None;
            if (config == null && (EncounterSelection.IsChallenge || fixedStrike))
                config = EnemyAttackConfig.BossDefaults();
            var posture = config?.Posture ?? new PostureConfig(null);
            if (config?.Approach.Enabled == true || EncounterSelection.Preview || EncounterSelection.IsChallenge || fixedStrike)
            {
                var body = GetComponent<CapsuleCollider>();
                if (body == null || body.direction != 1)
                {
                    Debug.LogError("首领接近需要竖直胶囊碰撞体。", this);
                    enabled = false;
                    return;
                }
                Approach = new BossApproach(config?.Approach ?? new BossApproachConfig(null), body, obstructionMask);
                if (!fixedStrike && config != null && (config.Phase.Enabled || EncounterSelection.IsChallenge)
                    && TryGetComponent(out phaseTarget))
                {
                    var tactics = config.Tactics;
                    if (tactics == null && EncounterSelection.IsChallenge)
                        tactics = new BossTacticsConfig(null, config.Phase, posture);
                    if (tactics != null)
                        Tactics = new BossTactics(tactics, playerAttacks, config.Branches.Seed, EncounterSelection.Challenge);
                    health.ConfigureEncounter(Tactics?.Profile.Health ?? config.Phase.Maximum);
                    BattlePhase = new BossPhase(config.Phase);
                    phaseTarget.HitReceived += CheckPhase;
                    health.Died += BattlePhase.Finish;
                    player.Health.Died += BattlePhase.Finish;
                }
                if (config != null && (config.Combo.Enabled || fixedStrike))
                    combo = new BossCombo(config.Combo, config.Branches,
                        BattlePhase != null || fixedStrike ? config.Phase.Moves : null, Tactics, drill);
                if (combo != null && !fixedStrike && config.Defense.Enabled) Defense = new BossDefense(config.Defense);
                health.Died += Approach.Finish;
                player.Health.Died += Approach.Finish;
            }
            // 练习场的原地对手只在发力时跟步，不接入首领的主动追击。
            if (Approach != null) strideMotor = Approach.Motor;
            else if (config?.Attack.StepDistance > 0 && TryGetComponent<CapsuleCollider>(out var capsule))
                strideMotor = new BossMotor(capsule, obstructionMask);
            Posture = new EnemyPosture(posture, Tactics?.Profile.Posture);
            health.Reset += ResetPosture;
            exchange = playerAttacks?.Exchange;
            if (exchange && TryGetComponent<DamageReceiver>(out var victim))
                Execution = new ExecutionAction(this, victim, player, config?.Execution ?? new ExecutionConfig(null));
            if (exchange && combo != null && (config.Branches.Enabled || fixedStrike))
                Grab = new BossGrab(this, player, playerAttacks, config.Branches.GrabMotion);
            exchange?.Register(this, health);
            singleTiming = config?.Attack.ResolveTiming(attack) ?? attack.Timing;
        }

        private void OnEnable()
        {
            health.Died += CancelAttack;
            health.Reset += CancelAttack;
            playerInput.GameplayDeactivated += CancelAttack;
            CancelAttack();
        }

        private void CheckPhase()
        {
            if (!health.IsAlive || BattlePhase.State != BossPhaseState.First) return;
            BattlePhase.Observe(health.Current / health.Maximum);
            if (BattlePhase.State != BossPhaseState.Pending) return;
            // 这一击的削势和死亡已发布，先撤销可能接续的招式，保留已获得的处决。
            CancelAttack();
            Approach.Interrupt();
        }

        private void ResetPosture()
        {
            stunnedUntil = 0;
            Execution?.Cancel();
            BattlePhase?.Reset();
            Tactics?.Reset();
            Posture.Reset();
            Approach?.Reset();
            if (Approach == null) strideMotor?.Reset();
            combo?.Reset();
        }

        internal int ResistanceAt(double time)
        {
            if (!IsAttacking || Posture.IsBroken) return 0;
            var progress = elapsed - (Time.timeAsDouble - time);
            if (progress < Timing.Windup - 0.000001) return config?.WindupResistance ?? 1;
            return progress < Timing.ActiveEnd - 0.000001 ? hits.Impact.ActiveResistance : 0;
        }

        internal bool CanBlock(Vector3 origin, double time) => isActiveAndEnabled && CanAct
            && Defense != null && Defense.CanBlock(origin - transform.position, time);

        internal void ReceiveBlock(float postureDamage)
        {
            ReceiveImpact(postureDamage, false);
            if (Defense?.Busy == true && !Posture.IsBroken) Defense.Block();
        }

        internal void ReceiveImpact(float postureDamage, bool interrupted)
        {
            if (Posture == null || health == null || !health.IsAlive || Posture.IsBroken) return;
            Posture.Lose(postureDamage, Time.timeAsDouble);
            if (!interrupted && !Posture.IsBroken) return;
            Approach?.Interrupt();
            CancelAttack();
            stunnedUntil = Posture.IsBroken ? 0 : Time.timeAsDouble + (config?.StunDuration ?? 0.3f);
        }

        private void Update()
        {
            if (playerInput.IsMenuPaused) return;
            if (!CanAct)
            {
                CancelAttack();
                return;
            }
            if (Time.deltaTime <= 0)
                return;
            if (Tactics != null && Approach.HasStarted)
                Tactics.Observe(transform, HasSight(), Posture);
            if (Grab?.Active == true) return;
            if (Execution?.Active == true)
            {
                transform.rotation = Quaternion.RotateTowards(transform.rotation,
                    Quaternion.LookRotation(-Execution.Direction), 540 * Time.deltaTime);
                return;
            }
            Posture.Advance(Time.timeAsDouble, Time.deltaTime, health.Current / health.Maximum);
            if (Posture.IsBroken) return;
            if (BattlePhase?.Advance(Time.deltaTime, Posture) == true) return;
            if (IsStunned) return;
            if (Defense?.Busy == true)
            {
                Defense.Move(Approach);
                return;
            }
            if (!IsAttacking)
            {
                var direction = player.transform.position - transform.position;
                if (Approach != null)
                {
                    var range = combo?.PracticeRange(DetectionRange) ?? DetectionRange;
                    var ready = Approach.Step(direction, HasSight(), DetectionRange, Time.deltaTime, range);
                    if (!Approach.HasStarted) return;
                    cooldown = Mathf.Max(0, cooldown - Time.deltaTime);
                    if (cooldown > 0 || (!ready && Approach.State != BossApproachState.Approaching)) return;
                    var gap = Vector3.Distance(player.transform.position, transform.position);
                    if (!(combo?.TryStart(gap, ready, BattlePhase?.Second == true) ?? ready)) return;
                    Approach.Commit();
                }
                else
                {
                    cooldown = Mathf.Max(0, cooldown - Time.deltaTime);
                    var facing = Vector3.ProjectOnPlane(direction, Vector3.up);
                    if (facing.sqrMagnitude > 0.0001f)
                        transform.rotation = Quaternion.LookRotation(facing, Vector3.up);
                    if (cooldown > 0 || direction.sqrMagnitude > DetectionRange * DetectionRange || !HasSight())
                        return;
                }
            BeginStrike();
                return;
            }

            var previous = elapsed;
            elapsed += Time.deltaTime;
            if (combo != null && previous < Timing.Windup)
                Approach.AdvanceStrike(CurrentStrike, config.Branches, previous / Timing.Windup, elapsed / Timing.Windup);
            if (strideDistance > 0 && previous < Timing.Windup)
                AdvanceStride(previous, elapsed);
            // 覆盖帧区间，低帧率跨过整个生效段也只判定本次攻击一次。
            hits.Advance(previous, elapsed, Timing);
            Phase = elapsed < Timing.Windup ? AttackPhase.Windup
                : elapsed < Timing.ActiveEnd ? AttackPhase.Active : AttackPhase.Recovery;
            if (hits.HasActiveStep && CurrentStrike != BossStrike.Grab) exchange?.ResolveIaiWindow(hits.ContactTime);
        }

        private void AdvanceStride(float previous, float current)
        {
            // 起手时已确定方向和最大步长。沉锋停剑时不移动，对方靠近只会缩短剩余步幅。
            var start = Timing.Windup * (CurrentStrike == BossStrike.DelayedCleave ? 0.78f : 0.61f);
            var from = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(start, Timing.Windup, previous));
            var to = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(start, Timing.Windup, current));
            if (to <= from) return;
            var gap = Vector3.Dot(player.transform.position - transform.position, strideDirection);
            var step = Mathf.Min(strideDistance * (to - from), gap - config.StopGap);
            if (step <= 0 || !strideMotor.Advance(strideDirection, step)) strideDistance = 0;
        }

        private void BeginStrike()
        {
            elapsed = 0;
            if (combo != null)
                Approach.PrepareStrike(CurrentStrike, config.Branches, transform.forward,
                    player.transform.position - transform.position);
            strideDirection = transform.forward;
            var distance = combo?.Current?.StepDistance ?? config?.Attack.StepDistance ?? 0;
            // 已有突进、投技、跃击或地面判定的招式继续使用其原本的位移。
            var stepAllowed = CurrentStrike is BossStrike.None or BossStrike.Sweep or BossStrike.ReturnCut
                or BossStrike.Counter or BossStrike.Cleave or BossStrike.DelayedCleave
                or BossStrike.Frenzy or BossStrike.FrenzyReturn or BossStrike.FrenzyFinish or BossStrike.Rift;
            strideDistance = strideMotor == null || !stepAllowed || distance <= 0 ? 0
                : Mathf.Clamp(Vector3.Dot(player.transform.position - transform.position, strideDirection)
                    - config.StopGap, 0, distance);
            hits.Begin(config?.Attack.Impact ?? AttackImpact.Defaults("enemy"), this);
            Phase = AttackPhase.Windup;
        }

        private Vector3 HitOrigin => transform.position + Vector3.up * HitCenter.y;
        internal bool HasSight() => !Physics.Linecast(HitOrigin, playerCollider.bounds.center,
            obstructionMask, QueryTriggerInteraction.Ignore);

        internal MeleeHitCollector CollectMelee()
        {
            if (!CanAct || playerInput.IsMenuPaused || !IsAttacking || !hits.HasActiveStep) return null;
            if (CurrentStrike == BossStrike.Spin && Vector3.Distance(transform.position, player.transform.position)
                > config.Branches.Near) return null;
            var center = HitCenter;
            var half = HitHalfExtents;
            if (GroundBurst)
            {
                var radial = Vector3.ProjectOnPlane(player.transform.position - transform.TransformPoint(center), Vector3.up);
                if (radial.sqrMagnitude > half.x * half.x) return null;
            }
            if (CurrentStrike == BossStrike.BloodMoon)
            {
                // 扫过上帧至当前波前的整个纵深，接触仍共用一次攻击的去重记录。
                var previous = WaveDepth((elapsed - Time.deltaTime - Timing.Windup) / Timing.Active);
                var current = WaveDepth((elapsed - Timing.Windup) / Timing.Active);
                center.z = (previous + current) * 0.5f;
                half.z += (current - previous) * 0.5f;
            }
            hits.Collect(transform, center, half, Physics.DefaultRaycastLayers,
                obstructionMask, Damage, player);
            return hits.HasContacts ? hits : null;
        }

        private void LateUpdate()
        {
            if (playerInput.IsMenuPaused || Grab?.Active == true) return;
            // 先让本帧弹反、破势、死亡和受击中断生效，之后才允许提交下一刀。
            if (!CanAct)
            {
                CancelAttack();
                return;
            }
            if (Defense?.Busy == true)
            {
                if (Defense.FinishFrame(player.transform.position - transform.position, HasSight()))
                {
                    combo.StartCounter(config.Defense.Counter);
                    BeginStrike();
                }
                return;
            }
            if (!IsAttacking)
                return;
            if (combo != null && combo.LinkDue(elapsed)
                && combo.TryLink(transform.forward, player.transform.position - transform.position, HasSight()))
            {
                // 接续沿用起手朝向，新序号使各段独立命中。
                BeginStrike();
                return;
            }
            if (elapsed < Timing.Duration) return;
            var mayGuard = Defense != null && CurrentStrike is not (BossStrike.Counter or BossStrike.Grab);
            CancelAttack();
            if (mayGuard)
                Defense.TryRaise(transform.forward, player.transform.position - transform.position, HasSight());
        }

        internal void EndGrab()
        {
            if (CurrentStrike == BossStrike.Grab) CancelAttack();
        }

        private void CancelAttack()
        {
            Grab?.Release();
            if (CurrentStrike is BossStrike.Leap or BossStrike.Meteor) Approach.Land();
            Defense?.Cancel();
            combo?.End();
            Phase = AttackPhase.Idle;
            elapsed = 0;
            cooldown = AttackInterval;
            strideDistance = 0;
            hits.End();
        }

        private void OnDestroy()
        {
            if (health != null) health.Reset -= ResetPosture;
            if (BattlePhase != null)
            {
                if (phaseTarget) phaseTarget.HitReceived -= CheckPhase;
                if (health) health.Died -= BattlePhase.Finish;
                if (player && player.Health) player.Health.Died -= BattlePhase.Finish;
            }
            if (Approach == null) return;
            if (health != null) health.Died -= Approach.Finish;
            if (player != null && player.Health != null) player.Health.Died -= Approach.Finish;
        }

        private void OnDisable()
        {
            if (Execution?.Landed != true || health.IsAlive) Execution?.Cancel();
            if (health != null)
            {
                health.Died -= CancelAttack;
                health.Reset -= CancelAttack;
            }
            if (playerInput != null)
                playerInput.GameplayDeactivated -= CancelAttack;
            Approach?.Interrupt();
            CancelAttack();
        }

        private void OnValidate()
        {
            detectionRange = Mathf.Max(0.1f, detectionRange);
            attackInterval = Mathf.Max(0, attackInterval);
        }

        private void OnDrawGizmosSelected()
        {
            if (attack == null)
                return;
            var previous = Gizmos.matrix;
            Gizmos.matrix = Matrix4x4.TRS(transform.position, transform.rotation, Vector3.one);
            Gizmos.color = Phase == AttackPhase.Active ? Color.red : Color.yellow;
            Gizmos.DrawWireCube(HitCenter, HitHalfExtents * 2);
            Gizmos.matrix = previous;
        }
    }
}
