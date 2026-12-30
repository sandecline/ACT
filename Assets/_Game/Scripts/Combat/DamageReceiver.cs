using System;
using UnityARPG.Enemy;
using UnityEngine;

namespace UnityARPG.Combat
{
    // 同刻的扣血先完整提交，再分发死亡和命中回调，防止一方死亡撤销对方的同刻结果。
    internal readonly struct DamageNotice
    {
        private readonly DamageReceiver target;
        private readonly bool fatal;
        private readonly float breakDuration;
        private readonly bool interrupt;
        private readonly float postureDamage;
        private readonly float applied;
        private readonly EnemyAttackController defendingEnemy;
        private readonly bool blocked;
        private readonly Vector3 push;
        public bool HasResult => target != null || defendingEnemy != null;
        internal float Applied => applied;

        public DamageNotice(DamageReceiver target, bool fatal, float breakDuration, bool interrupt, float postureDamage,
            Vector3 push, float applied)
        {
            this.target = target;
            this.fatal = fatal;
            this.breakDuration = breakDuration;
            this.interrupt = interrupt;
            this.postureDamage = postureDamage;
            this.push = push;
            this.applied = applied;
            defendingEnemy = null;
            blocked = false;
        }

        public DamageNotice(EnemyAttackController enemy, float amount, bool blocked = false) : this()
        {
            defendingEnemy = enemy;
            this.blocked = blocked;
            postureDamage = amount;
        }

        public void Publish()
        {
            if (defendingEnemy != null)
            {
                if (blocked) defendingEnemy.ReceiveBlock(postureDamage);
                else defendingEnemy.ReceiveImpact(postureDamage, false);
            }
            if (target == null) return;
            if (fatal) target.Health.PublishDeath();
            target.PublishHit(breakDuration, interrupt, postureDamage, push, applied);
        }
    }

    [DefaultExecutionOrder(-180)]
    [DisallowMultipleComponent]
    [RequireComponent(typeof(ActorHealth))]
    public sealed class DamageReceiver : MonoBehaviour
    {
        [SerializeField] private int hitCount;
        [SerializeField] private float totalDamage;
        private PlayerDodgeController dodge;
        private PlayerAttackController attacks;
        private PlayerHitReaction reaction;
        private EnemyAttackController enemy;
        public int HitCount => hitCount;
        public float TotalDamage => totalDamage;
        public ActorHealth Health { get; private set; }
        private bool InInteraction => (attacks && (attacks.IsExecuting || attacks.IsGrabbed))
            || (enemy && (enemy.Execution?.Active == true || enemy.Grab?.Active == true));
        public bool IsInvulnerable => InInteraction || (dodge != null && dodge.IsInvulnerable)
            || (attacks != null && attacks.Iai != null && attacks.Iai.Protected);
        public event Action HitReceived;
        internal event Action<DamageReceiver, float> DamageTaken;
        internal event Action Interrupted;

        private void Awake()
        {
            Health = GetComponent<ActorHealth>();
            dodge = GetComponent<PlayerDodgeController>();
            attacks = GetComponent<PlayerAttackController>();
            reaction = GetComponent<PlayerHitReaction>();
            enemy = GetComponent<EnemyAttackController>();
            ResetCounters();
        }

        private void OnEnable() => Health.Reset += ResetCounters;
        private void OnDisable()
        {
            if (Health != null)
                Health.Reset -= ResetCounters;
        }

        private void ResetCounters()
        {
            hitCount = 0;
            totalDamage = 0;
        }

        // 已格挡也算本招已处理，避免同一生效段在后续帧重复扣体或补伤害。
        public bool TryReceiveMeleeDamage(float damage, Vector3 origin)
        {
            if (!TryStageMelee(damage, origin, null, Time.timeAsDouble, out var notice, out _)) return false;
            notice.Publish();
            return true;
        }

        internal bool TryStageMelee(float damage, Vector3 origin, MeleeHitCollector source, double time,
            out DamageNotice notice, out DefenseResult result)
        {
            notice = default;
            result = DefenseResult.Unprotected;
            if (!isActiveAndEnabled || Health == null || !Health.isActiveAndEnabled || !Health.IsAlive
                || InInteraction || damage <= 0 || !float.IsFinite(damage) || (dodge != null && dodge.IsInvulnerable))
                return false;
            // 抓取按命中盒和闪避无敌判定，绕过格挡、弹反和居合。抓中时尚未造成伤害。
            if (source?.Enemy != null && source.Enemy.CurrentStrike == BossStrike.Grab)
                return source.Enemy.Grab?.TryCatch(damage, time) == true;
            // 保护按接触时刻结算。消费这次命中，避免同一刀在保护结束后再次伤人。
            var iai = attacks != null && attacks.isActiveAndEnabled ? attacks.Iai : null;
            if (iai != null && iai.ProtectsAt(time))
            {
                result = DefenseResult.Protected;
                return true;
            }
            if (iai != null && (source?.Enemy == null || source.Enemy.CanIaiCounter)
                && iai.TryCounter(time, origin, transform.position))
            {
                result = DefenseResult.Countered;
                return true;
            }
            if (enemy != null && enemy.CanBlock(origin, time))
            {
                result = DefenseResult.Blocked;
                notice = new DamageNotice(enemy, source?.Impact.PostureDamage ?? 0, blocked: true);
                return true;
            }
            var defense = attacks != null && attacks.isActiveAndEnabled ? attacks.Defense : null;
            // 延迟地裂和天陨落地冲击只能脱离或闪避，既有识破成功保护仍按接触时刻执行。
            if (source?.Enemy == null || !source.Enemy.GroundBurst)
                result = defense?.Resolve(transform, origin, source?.Enemy == null || source.Enemy.CanParry) ?? DefenseResult.Unprotected;
            if (result == DefenseResult.Parried)
            {
                if (source?.Enemy != null) notice = new DamageNotice(source.Enemy, defense.ParryPostureDamage);
                return true;
            }
            if (result == DefenseResult.Blocked) return true;
            if (result == DefenseResult.GuardBroken)
                return TryStageDamage(damage * defense.BreakDamageRatio, defense.BreakStun, out notice);
            if (attacks != null) attacks.Healing?.Advance(time);
            // 大帧下按来击生效时刻查询抗打断，不能只看帧末阶段。
            var resistance = attacks != null ? attacks.ResistanceAt(time) : enemy != null ? enemy.ResistanceAt(time) : 0;
            var distance = source?.Enemy != null ? source.Enemy.PushDistance : 0;
            var push = distance > 0 ? Vector3.ProjectOnPlane(transform.position - origin, Vector3.up).normalized * distance
                : Vector3.zero;
            return TryStageDamage(damage, 0, out notice, (source?.Impact.Level ?? 1) > resistance,
                source?.Impact.PostureDamage ?? 0, push);
        }

        // 统一从生命组件取得实际扣除量，过量伤害不计入累计值，死亡对象不再接受伤害。
        public bool TryReceiveDamage(float damage)
        {
            if (IsInvulnerable || damage <= 0 || !float.IsFinite(damage)) return false;
            if (attacks != null) attacks.Healing?.Advance(Time.timeAsDouble);
            if (!TryStageDamage(damage, 0, out var notice)) return false;
            notice.Publish();
            return true;
        }

        internal bool TryStageInteraction(float damage, out DamageNotice notice) =>
            TryStageDamage(damage, 0, out notice, false);

        private bool TryStageDamage(float damage, float breakDuration, out DamageNotice notice,
            bool interrupt = true, float postureDamage = -1, Vector3 push = default)
        {
            notice = default;
            // 拒绝的命中不扣血、不计数，也不发送闪色或硬直事件；不关闭实体碰撞。
            if (!isActiveAndEnabled || Health == null || !Health.TryStageDamage(damage, out var applied))
                return false;
            if (attacks != null) attacks.Healing?.Cancel();
            hitCount++;
            totalDamage += applied;
            notice = new DamageNotice(this, !Health.IsAlive, breakDuration, interrupt, postureDamage, push, applied);
            return true;
        }

        internal void PublishHit(float breakDuration, bool interrupt, float postureDamage, Vector3 push, float applied)
        {
            if (enemy != null && postureDamage >= 0) enemy.ReceiveImpact(postureDamage, interrupt);
            if (interrupt) Interrupted?.Invoke();
            if (interrupt && push.sqrMagnitude > 0 && reaction != null) reaction.Push(push);
            HitReceived?.Invoke();
            DamageTaken?.Invoke(this, applied);
            if (breakDuration > 0 && reaction != null) reaction.ApplyGuardBreak(breakDuration);
        }
    }
}
