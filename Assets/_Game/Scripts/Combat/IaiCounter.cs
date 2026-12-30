using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using UnityEngine;
using static UnityARPG.Combat.CombatConfigJson;

namespace UnityARPG.Combat
{
    internal sealed class IaiConfig
    {
        internal readonly struct Tier
        {
            public readonly float Damage, PostureDamage, Protection, Reach;
            public readonly int Impact;
            public readonly AttackTiming Timing;

            internal Tier(JObject fields, float windup, float damage, float posture, int impact,
                float protection, float reach, float active, float recovery)
            {
                CheckFields(fields, "damage", "postureDamage", "impactLevel", "protection", "reach", "active", "recovery");
                Damage = ReadNumber(fields["damage"], 0.01f, float.MaxValue / 2) ?? damage;
                PostureDamage = ReadNumber(fields["postureDamage"], 0, float.MaxValue / 2) ?? posture;
                Impact = AttackImpact.ReadLevel(fields["impactLevel"], impact);
                Protection = ReadSeconds(fields["protection"]) ?? protection;
                Reach = ReadNumber(fields["reach"], 0, 3) ?? reach;
                Timing = new AttackTiming(windup, ReadSeconds(fields["active"], 0.01f) ?? active,
                    ReadSeconds(fields["recovery"], 0.01f) ?? recovery, false, 1);
                if (Timing.ActiveEnd <= Timing.Windup || Timing.Duration <= Timing.ActiveEnd
                    || Timing.Duration + 0.01f == Timing.Duration)
                    throw new JsonException("居合各阶段之和超出计时精度。");
            }
        }

        private readonly Tier[] tiers;
        public readonly float Window, FailureRatio, RemainderBonus, MissStep;
        public Tier this[int level] => tiers[level - 1];

        internal IaiConfig(JToken token)
        {
            var fields = ReadObject(token);
            CheckFields(fields, "counterWindow", "windup", "failureRatio", "remainderBonus", "missStep",
                "level1", "level2", "level3");
            var windup = ReadSeconds(fields["windup"], 0.01f) ?? 0.16f;
            Window = ReadSeconds(fields["counterWindow"], 0.001f) ?? 0.12f;
            if (Window > windup) throw new JsonException("iai.counterWindow 不得超过前摇 windup。");
            FailureRatio = ReadNumber(fields["failureRatio"], 0, 1) ?? 0.4f;
            RemainderBonus = ReadNumber(fields["remainderBonus"], 0, 1) ?? 0.25f;
            MissStep = ReadNumber(fields["missStep"], 0, 3) ?? 0.35f;
            tiers = new[]
            {
                new Tier(ReadObject(fields["level1"]), windup, 40, 30, 2, 0.35f, 1.4f, 0.16f, 0.42f),
                new Tier(ReadObject(fields["level2"]), windup, 85, 65, 3, 0.55f, 1.8f, 0.24f, 0.5f),
                new Tier(ReadObject(fields["level3"]), windup, 150, 100, 4, 0.8f, 2.1f, 0.18f, 0.7f)
            };
            for (var i = 1; i < tiers.Length; i++)
                if (tiers[i].Damage < tiers[i - 1].Damage * (1 + RemainderBonus))
                    throw new JsonException("iai 升阶后的伤害不能低于前一阶含余量增幅的上限。");
        }

        private static JObject ReadObject(JToken token)
        {
            if (token == null || token.Type == JTokenType.Null) return new JObject();
            return token as JObject ?? throw new JsonException($"{token.Path} 应为对象或 null。");
        }
    }

    // 单次居合只记录一次发动和一次识破。反击是否命中仍由通用接触判定决定。
    public sealed class IaiCounter
    {
        private readonly IaiConfig config;
        private IaiConfig.Tier tier;
        private double startedAt, counteredAt;
        private float multiplier;
        public int Level { get; private set; }
        public double Spent { get; private set; }
        public bool Active { get; private set; }
        public bool Succeeded { get; private set; }
        public bool Protected => ProtectsAt(Time.timeAsDouble);
        public float Damage => tier.Damage * Scale;
        public float PostureDamage => tier.PostureDamage * Scale;
        public float StepDistance { get; private set; }
        internal Vector3 Direction { get; private set; }
        internal AttackTiming Timing => tier.Timing;
        internal AttackImpact Impact => new(Succeeded ? tier.Impact : 1, 0, PostureDamage);
        private float Scale => multiplier * (Succeeded ? 1 : config.FailureRatio);

        internal IaiCounter(IaiConfig config) => this.config = config;

        internal bool Begin(FightingSpirit spirit, double now)
        {
            if (Active || !spirit.TrySpendAll(out var level, out var amount)) return false;
            Level = level;
            Spent = amount;
            tier = config[level];
            multiplier = 1 + (float)(amount / spirit.PointsPerLevel - level) * config.RemainderBonus;
            startedAt = now;
            Direction = Vector3.zero;
            StepDistance = config.MissStep;
            Succeeded = false;
            Active = true;
            return true;
        }

        internal bool InWindow(double time) => Active && !Succeeded
            && time >= startedAt && time < startedAt + config.Window;

        internal bool ProtectsAt(double time) => Succeeded && time >= counteredAt
            && time < counteredAt + tier.Protection;

        internal bool TryCounter(double time, Vector3 origin, Vector3 position)
        {
            if (!InWindow(time)) return false;
            counteredAt = time;
            Succeeded = true;
            var offset = Vector3.ProjectOnPlane(origin - position, Vector3.up);
            Direction = offset.normalized;
            StepDistance = Mathf.Clamp(offset.magnitude - 0.9f, 0, tier.Reach);
            return true;
        }

        internal void Finish() => Active = false;

        internal void Reset()
        {
            Active = Succeeded = false;
            Level = 0;
            Spent = 0;
            tier = default;
            Direction = Vector3.zero;
            StepDistance = 0;
        }
    }
}
