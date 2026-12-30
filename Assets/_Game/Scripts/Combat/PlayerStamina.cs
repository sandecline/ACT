using System;
using Newtonsoft.Json.Linq;
using static UnityARPG.Combat.CombatConfigJson;

namespace UnityARPG.Combat
{
    internal sealed class PlayerResourceConfig
    {
        public float Maximum { get; }
        public float Recovery { get; }
        public float RecoveryDelay { get; }
        public float ExhaustedDelay { get; }
        public float SprintCost { get; }
        public float DodgeCost { get; }
        public float SheatheCost { get; }
        public float SheathedCostPerSecond { get; }
        public float DrawSlashCost { get; }
        private readonly float light1, light2, light3, light4, heavy, chargedHeavy, pursuit, breaker;

        public PlayerResourceConfig(JObject fields)
        {
            CheckFields(fields, "schemaVersion", "revision", "staminaMaximum", "staminaRecovery",
                "recoveryDelay", "exhaustedDelay", "sprintCostPerSecond", "dodgeCost", "light1Cost",
                "light2Cost", "light3Cost", "light4Cost", "heavyCost", "chargedHeavyCost", "pursuitCost", "breakerCost",
                "sheatheCost", "sheathedCostPerSecond", "drawSlashCost");
            Maximum = ReadNumber(fields["staminaMaximum"], 1) ?? 100;
            Recovery = ReadNumber(fields["staminaRecovery"], 0) ?? 25;
            RecoveryDelay = ReadSeconds(fields["recoveryDelay"]) ?? 0.8f;
            ExhaustedDelay = ReadSeconds(fields["exhaustedDelay"]) ?? 1.3f;
            SprintCost = ReadNumber(fields["sprintCostPerSecond"], 0) ?? 8;
            DodgeCost = ReadNumber(fields["dodgeCost"], 0) ?? 20;
            light1 = ReadNumber(fields["light1Cost"], 0) ?? 10;
            light2 = ReadNumber(fields["light2Cost"], 0) ?? 10;
            light3 = ReadNumber(fields["light3Cost"], 0) ?? 14;
            light4 = ReadNumber(fields["light4Cost"], 0) ?? 20;
            heavy = ReadNumber(fields["heavyCost"], 0) ?? 22;
            chargedHeavy = ReadNumber(fields["chargedHeavyCost"], 0) ?? 30;
            pursuit = ReadNumber(fields["pursuitCost"], 0) ?? 10;
            breaker = ReadNumber(fields["breakerCost"], 0) ?? 12;
            SheatheCost = ReadNumber(fields["sheatheCost"], 0) ?? 5;
            SheathedCostPerSecond = ReadNumber(fields["sheathedCostPerSecond"], 0) ?? 10;
            DrawSlashCost = ReadNumber(fields["drawSlashCost"], 0) ?? 12;
        }

        public float AttackCost(AttackKind kind, int index) => kind switch
        {
            AttackKind.Heavy => heavy,
            AttackKind.ChargedHeavy => chargedHeavy,
            AttackKind.Pursuit => pursuit,
            AttackKind.Breaker => breaker,
            AttackKind.Light when index == 0 => light1,
            AttackKind.Light when index == 1 => light2,
            AttackKind.Light when index == 2 => light3,
            AttackKind.Light when index == 3 => light4,
            _ => throw new ArgumentOutOfRangeException(nameof(index))
        };
    }

    // 每局每名玩家一份余额。只在提交动作时扣费，显示层单独将负值截为零。
    public sealed class PlayerStamina
    {
        private readonly PlayerResourceConfig config;
        private double recoveryAt;
        private bool sprintExhausted;
        public float Maximum => config.Maximum;
        public float Current { get; private set; }
        public bool CanAct => Current > 0;
        public bool IsSprinting { get; private set; }

        internal PlayerStamina(PlayerResourceConfig config)
        {
            this.config = config;
            Reset();
        }

        internal void Reset()
        {
            Current = Maximum;
            recoveryAt = 0;
            IsSprinting = sprintExhausted = false;
        }

        internal bool TryAttack(AttackKind kind, int index, double now) =>
            TrySpend(config.AttackCost(kind, index), now);

        internal bool TryDodge(double now) => TrySpend(config.DodgeCost, now);

        internal bool TrySheathe(double now) =>
            Current > config.SheatheCost && TrySpend(config.SheatheCost, now);

        internal bool TryDraw(double now) =>
            Current >= config.DrawSlashCost && TrySpend(config.DrawSlashCost, now);

        internal bool MaintainStance(double now, float seconds)
        {
            if (seconds > 0) TrySpend(Math.Min(Current, config.SheathedCostPerSecond * seconds), now);
            return CanAct;
        }

        internal bool TryTechnique(AttackKind kind, FightingSpirit spirit, double now)
        {
            var cost = config.AttackCost(kind, -1);
            // 派生要求足额体力。两种资源都具备后才提交，拒绝时不产生任何扣费。
            if (!CanAct || Current < cost || !spirit.TrySpendLevel()) return false;
            return TrySpend(cost, now);
        }

        internal bool TryBlock(float cost, double now)
        {
            if (Current >= cost)
                return cost == 0 || TrySpend(cost, now);
            // 破防耗尽正余额，但不能借机免除透支债务。
            Current = Math.Min(Current, 0);
            recoveryAt = now + config.ExhaustedDelay;
            return false;
        }

        private bool TrySpend(float cost, double now)
        {
            if (!CanAct) return false;
            if (cost == 0) return true;
            Current -= cost;
            recoveryAt = now + (CanAct ? config.RecoveryDelay : config.ExhaustedDelay);
            return true;
        }

        public void Restore(float amount)
        {
            if (amount > 0 && float.IsFinite(amount))
                Current = Math.Min(Maximum, Current + amount);
        }

        // 返回本帧可支付的奔跑时间比例，最后一小段不会造成负体力或多跑一整帧。
        internal float Step(double now, float delta, bool canMove, bool wantsSprint, PlayerDefense defense)
        {
            IsSprinting = false;
            if (!wantsSprint) sprintExhausted = false;
            if (!canMove) return 0;
            if (wantsSprint && !defense.IsGuarding && !defense.IsParrying && !sprintExhausted && CanAct)
            {
                var cost = config.SprintCost * delta;
                var fraction = cost > Current ? Current / cost : 1;
                TrySpend(Math.Min(cost, Current), now);
                sprintExhausted = !CanAct;
                IsSprinting = true;
                return fraction;
            }
            // 恢复延迟在帧内结束时只累计剩余部分。
            if (!defense.IsParrying && now > recoveryAt && Current < Maximum)
            {
                var rate = defense.IsGuarding ? defense.GuardRecovery : config.Recovery;
                Restore(rate * (float)Math.Min(delta, now - recoveryAt));
            }
            return 0;
        }
    }
}
