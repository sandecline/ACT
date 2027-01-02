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
        public readonly float Window, ReleaseWindow, FailureRatio, MissStep;
        private readonly float[] thresholds;
        public Tier this[int level] => tiers[level];
        public float ChargeTime(int level) => thresholds[level];

        internal IaiConfig(JToken token)
        {
            var fields = ReadObject(token);
            // 兼容旧配置中的 remainderBonus，按阶扣费后不再使用余量增幅。
            CheckFields(fields, "counterWindow", "releaseWindow", "windup", "failureRatio", "remainderBonus", "missStep",
                "charge1", "charge2", "charge3", "normal", "level1", "level2", "level3");
            var windup = ReadSeconds(fields["windup"], 0.01f) ?? 0.16f;
            Window = ReadSeconds(fields["counterWindow"], 0.001f) ?? 0.12f;
            if (Window > windup) throw new JsonException("iai.counterWindow 不得超过前摇 windup。");
            FailureRatio = ReadNumber(fields["failureRatio"], 0, 1) ?? 0.4f;
            ReleaseWindow = ReadSeconds(fields["releaseWindow"], 0.001f) ?? Window;
            if (ReleaseWindow > windup) throw new JsonException("iai.releaseWindow 不得超过前摇 windup。");
            thresholds = new[] { 0f, ReadSeconds(fields["charge1"], 0.01f) ?? 0.22f,
                ReadSeconds(fields["charge2"], 0.01f) ?? 0.48f, ReadSeconds(fields["charge3"], 0.01f) ?? 0.82f };
            if (thresholds[1] >= thresholds[2] || thresholds[2] >= thresholds[3])
                throw new JsonException("iai.charge1、charge2、charge3 必须严格递增。");
            MissStep = ReadNumber(fields["missStep"], 0, 3) ?? 0.35f;
            tiers = new[]
            {
                new Tier(ReadObject(fields["normal"]), windup, 18, 12, 2, 0.24f, 1, 0.14f, 0.36f),
                new Tier(ReadObject(fields["level1"]), windup, 40, 30, 2, 0.35f, 1.4f, 0.16f, 0.42f),
                new Tier(ReadObject(fields["level2"]), windup, 85, 65, 3, 0.55f, 1.8f, 0.24f, 0.5f),
                new Tier(ReadObject(fields["level3"]), windup, 150, 100, 4, 0.8f, 2.1f, 0.18f, 0.7f)
            };
            for (var i = 1; i < tiers.Length; i++)
                if (tiers[i].Damage < tiers[i - 1].Damage)
                    throw new JsonException("iai 升阶后的伤害不能低于前一阶。");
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
        public bool Preparing { get; private set; }
        public bool Charging { get; private set; }
        public int ChargeLevel { get; private set; }
        public float ChargeProgress { get; private set; }
        internal float StartOffset { get; private set; }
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
        private float Scale => Succeeded ? 1 : Level > 0 ? config.FailureRatio : 0;

        internal IaiCounter(IaiConfig config) => this.config = config;

        internal void Prepare(double now)
        {
            Reset();
            Preparing = true;
            startedAt = now;
        }

        // 按下即开放普通识破。窗口结束后才累计蓄势时间，达到持有格数上限后可以继续等出手。
        internal bool ShouldRelease(double now, bool held, int available)
        {
            var seconds = (float)(now - startedAt) - config.Window;
            Charging = seconds >= 0 && available > 0;
            if (!Charging) return !held || seconds >= 0;
            ChargeLevel = 0;
            while (ChargeLevel < available && seconds >= config.ChargeTime(ChargeLevel + 1))
                ChargeLevel++;
            var fraction = ChargeLevel == available ? 0 : Mathf.InverseLerp(
                config.ChargeTime(ChargeLevel), config.ChargeTime(ChargeLevel + 1), seconds);
            ChargeProgress = (ChargeLevel + fraction) / FightingSpirit.MaxLevels;
            return !held;
        }

        internal bool Begin(FightingSpirit spirit, double now, int level)
        {
            if (!Preparing || Active || level > ChargeLevel || level < 0) return false;
            if (level > 0 && !spirit.TrySpendLevels(level)) return false;
            Preparing = Charging = false;
            Level = level;
            Spent = level * spirit.PointsPerLevel;
            tier = config[level];
            // 未蓄够一阶就松键只保留最初的按下时刻，不能凭松键刷新识破窗口。
            if (level > 0) startedAt = now;
            StartOffset = Mathf.Clamp((float)(now - startedAt), 0, config.Window);
            Direction = Vector3.zero;
            StepDistance = config.MissStep;
            Succeeded = false;
            Active = true;
            return true;
        }

        internal bool InWindow(double time) => (Preparing || Active) && !Succeeded
            && time >= startedAt && time < startedAt + (Level == 0 ? config.Window : config.ReleaseWindow);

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
            Preparing = Charging = Active = Succeeded = false;
            ChargeLevel = 0;
            ChargeProgress = StartOffset = 0;
            Level = 0;
            Spent = 0;
            tier = default;
            Direction = Vector3.zero;
            StepDistance = 0;
        }
    }
}
