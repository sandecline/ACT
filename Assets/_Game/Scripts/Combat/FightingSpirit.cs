using System;
using Newtonsoft.Json.Linq;
using static UnityARPG.Combat.CombatConfigJson;

namespace UnityARPG.Combat
{
    internal sealed class SpiritConfig
    {
        public double PointsPerLevel { get; }
        public double Parry { get; }
        public double ContinuationBonus { get; }
        public double BlockedRatio { get; }
        public float PursuitWindow { get; }
        public float BreakerWindow { get; }
        public float SheatheDuration { get; }
        public float SheathedWalkRatio { get; }
        public IaiConfig Iai { get; }
        private readonly double[] light;
        private readonly double heavy, chargedHeavy;

        internal SpiritConfig(JObject fields)
        {
            CheckFields(fields, "schemaVersion", "revision", "pointsPerLevel", "light1", "light2", "light3",
                "light4", "heavy", "chargedHeavy", "parry", "continuationBonus", "blockedRatio",
                "pursuitWindow", "breakerWindow", "sheatheDuration", "sheathedWalkRatio", "iai");
            Iai = new IaiConfig(fields["iai"]);
            PointsPerLevel = ReadNumber(fields["pointsPerLevel"], 1) ?? 100;
            light = new double[]
            {
                ReadNumber(fields["light1"], 0) ?? 10, ReadNumber(fields["light2"], 0) ?? 10,
                ReadNumber(fields["light3"], 0) ?? 15, ReadNumber(fields["light4"], 0) ?? 25
            };
            heavy = ReadNumber(fields["heavy"], 0) ?? 20;
            chargedHeavy = ReadNumber(fields["chargedHeavy"], 0) ?? 35;
            Parry = ReadNumber(fields["parry"], 0) ?? 30;
            ContinuationBonus = ReadNumber(fields["continuationBonus"], 0) ?? 10;
            BlockedRatio = ReadNumber(fields["blockedRatio"], 0, 1) ?? 0.5f;
            PursuitWindow = ReadSeconds(fields["pursuitWindow"]) ?? 0.35f;
            BreakerWindow = ReadSeconds(fields["breakerWindow"]) ?? 0.45f;
            SheatheDuration = ReadSeconds(fields["sheatheDuration"], 0.01f) ?? 0.35f;
            SheathedWalkRatio = ReadNumber(fields["sheathedWalkRatio"], 0, 1) ?? 0.35f;
        }

        internal double Reward(AttackKind kind, int index) => kind switch
        {
            AttackKind.Light => light[index],
            AttackKind.Heavy => heavy,
            AttackKind.ChargedHeavy => chargedHeavy,
            _ => 0
        };
    }

    // 同一招先被挡再砍中另一人时只补差额，结果与碰撞体遍历顺序无关。
    public struct SpiritReward
    {
        private readonly double full, blocked;
        private double claimed;

        public SpiritReward(double amount, double blockedRatio)
        {
            full = amount;
            blocked = amount * blockedRatio;
            claimed = 0;
        }

        public double Claim(DefenseResult result)
        {
            var amount = result switch
            {
                DefenseResult.Unprotected or DefenseResult.GuardBroken => full,
                DefenseResult.Blocked => blocked,
                _ => 0
            };
            if (amount <= claimed) return 0;
            var difference = amount - claimed;
            claimed = amount;
            return difference;
        }
    }

    public sealed class FightingSpirit
    {
        public const int MaxLevels = 3;
        private readonly SpiritConfig config;
        private SpiritReward strike;
        public double Current { get; private set; }
        public double PointsPerLevel => config.PointsPerLevel;
        public double Maximum => MaxLevels * PointsPerLevel;
        public int Levels => (int)(Current / PointsPerLevel);
        public double Gained { get; private set; }
        public double Spent { get; private set; }
        public double Overflow { get; private set; }

        internal FightingSpirit(SpiritConfig config) => this.config = config;

        internal void BeginStrike(AttackKind kind, int index, bool continued)
        {
            var bonus = continued && kind == AttackKind.Light ? config.ContinuationBonus : 0;
            strike = new SpiritReward(config.Reward(kind, index) + bonus, config.BlockedRatio);
        }

        internal void OnContact(DefenseResult result) => Gain(strike.Claim(result));
        internal void OnParry() => Gain(config.Parry);

        private void Gain(double amount)
        {
            var accepted = Math.Min(Maximum - Current, amount);
            Current += accepted;
            Gained += accepted;
            Overflow += amount - accepted;
        }

        public bool TrySpendLevel()
        {
            if (Levels == 0) return false;
            Current -= PointsPerLevel;
            Spent += PointsPerLevel;
            return true;
        }

        internal bool TrySpendAll(out int levels, out double amount)
        {
            levels = Levels;
            amount = Current;
            if (levels < 1) return false;
            Spent += amount;
            Current = 0;
            return true;
        }

        internal void RefillForPractice() => Current = Maximum;

        internal void OnDeath()
        {
            Current = 0;
            strike = default;
        }

        internal void Reset()
        {
            OnDeath();
            Gained = Spent = Overflow = 0;
        }
    }
}
