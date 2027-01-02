using System;
using System.Collections.Generic;
using UnityARPG.Enemy;
using UnityEngine;

namespace UnityARPG.Combat
{
    // 攻击者与本地序号共同标识一次出招，采集时先冻结命中所需的数据。
    internal readonly struct MeleeContact
    {
        public readonly MeleeHitCollector Source;
        public readonly ulong Sequence;
        public readonly double EffectiveTime;
        public readonly DamageReceiver Target;
        public readonly Vector3 Origin;
        public readonly float Damage;

        public MeleeContact(MeleeHitCollector source, double effectiveTime, DamageReceiver target,
            Vector3 origin, float damage)
        {
            Source = source;
            Sequence = source.Sequence;
            EffectiveTime = effectiveTime;
            Target = target;
            Origin = origin;
            Damage = damage;
        }
    }

    internal sealed class MeleeHitCollector
    {
        private const int Capacity = 32;
        private readonly Collider[] overlaps = new Collider[Capacity];
        private readonly HashSet<DamageReceiver> committed = new(Capacity);
        private readonly HashSet<DamageReceiver> seen = new(Capacity);
        private readonly List<MeleeContact> contacts = new(Capacity);
        private bool active, warned;
        private int activeFrame = -1;
        private double effectiveTime;

        public ulong Sequence { get; private set; }
        public event Action<DefenseResult> ContactAccepted;
        internal event Action Began;
        internal event Action<DefenseResult, float> Resolved;
        public AttackImpact Impact { get; private set; }
        public EnemyAttackController Enemy { get; private set; }
        public double LastHitTime { get; private set; } = double.NegativeInfinity;
        public DamageReceiver LastTarget { get; private set; }
        public bool HasActiveStep => active && activeFrame == Time.frameCount;
        public bool HasContacts => contacts.Count > 0;
        public double ContactTime => effectiveTime;

        internal void SetImpact(AttackImpact impact) => Impact = impact;

        public void Begin(AttackImpact impact, EnemyAttackController enemy = null)
        {
            End();
            Impact = impact;
            Enemy = enemy;
            Sequence++;
            Began?.Invoke();
            active = true;
            warned = false;
            LastHitTime = double.NegativeInfinity;
        }

        public void End()
        {
            active = false;
            activeFrame = -1;
            LastTarget = null;
            committed.Clear();
            seen.Clear();
            contacts.Clear();
        }

        public void Advance(float previous, float elapsed, AttackTiming timing)
        {
            if (!active || previous >= timing.ActiveEnd || elapsed < timing.Windup) return;
            // 跨过整个生效段时，取帧区间与生效区间重叠的起点，不能把两招都记为帧末。
            activeFrame = Time.frameCount;
            effectiveTime = Time.timeAsDouble - (elapsed - Math.Max(previous, timing.Windup));
        }

        public void Collect(Transform attacker, Vector3 center, Vector3 halfExtents, int hitMask,
            int obstructionMask, float damage, DamageReceiver onlyTarget = null)
        {
            seen.Clear();
            contacts.Clear();
            if (!HasActiveStep || (onlyTarget != null && committed.Contains(onlyTarget))) return;
            var count = Physics.OverlapBoxNonAlloc(attacker.TransformPoint(center), halfExtents, overlaps,
                attacker.rotation, hitMask, QueryTriggerInteraction.Ignore);
            if (count == Capacity && !warned)
            {
                warned = true;
                Debug.LogWarning($"攻击判定缓冲区已满，当前仅支持最多 {Capacity} 个重叠碰撞体。", attacker);
            }
            var rayOrigin = attacker.position + Vector3.up * center.y;
            for (var i = 0; i < count; i++)
            {
                var collider = overlaps[i];
                overlaps[i] = null;
                if (collider.transform.IsChildOf(attacker)) continue;
                var receiver = collider.GetComponentInParent<DamageReceiver>();
                if (receiver == null || (onlyTarget != null && receiver != onlyTarget)
                    || committed.Contains(receiver) || seen.Contains(receiver)) continue;
                // 某个子碰撞体受遮挡时仍应检查同一目标的其他碰撞体。
                if (Physics.Linecast(rayOrigin, collider.ClosestPoint(rayOrigin), obstructionMask,
                    QueryTriggerInteraction.Ignore)) continue;
                seen.Add(receiver);
                contacts.Add(new MeleeContact(this, effectiveTime, receiver, attacker.position, damage));
            }
        }

        public void Stage(List<DamageNotice> notices)
        {
            for (var i = 0; i < contacts.Count; i++)
            {
                var hit = contacts[i];
                if (!active || Sequence != hit.Sequence || hit.Target == null || committed.Contains(hit.Target)) continue;
                // 无敌拒绝不记为命中，后续生效帧仍可复核。格挡与弹反则消费本次碰撞。
                if (!hit.Target.TryStageMelee(hit.Damage, hit.Origin, hit.Source, hit.EffectiveTime,
                        out var notice, out var result)) continue;
                if (notice.HasResult) notices.Add(notice);
                committed.Add(hit.Target);
                LastHitTime = hit.EffectiveTime;
                LastTarget = hit.Target;
                ContactAccepted?.Invoke(result);
                Resolved?.Invoke(result, notice.Applied);
            }
            contacts.Clear();
        }
    }
}
