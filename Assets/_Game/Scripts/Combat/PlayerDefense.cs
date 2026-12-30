using Newtonsoft.Json.Linq;
using UnityEngine;
using static UnityARPG.Combat.CombatConfigJson;

namespace UnityARPG.Combat
{
    internal sealed class DefenseConfig
    {
        public float GuardDot { get; }
        public float GuardCost { get; }
        public float GuardRecovery { get; }
        public float BreakDamageRatio { get; }
        public float BreakStun { get; }
        public float ParryWindow { get; }
        public float MissCooldown { get; }
        public float ParryStamina { get; }
        public float ParryPostureDamage { get; }
        public float ParryContinuation { get; }

        public DefenseConfig(JObject fields)
        {
            CheckFields(fields, "schemaVersion", "revision", "guardAngle", "guardCost", "guardRecovery",
                "breakDamageRatio", "breakStun", "parryWindow", "missCooldown", "parryStamina", "parryContinuation",
                "parryPostureDamage");
            var angle = ReadNumber(fields["guardAngle"], 0, 360) ?? 120;
            GuardDot = Mathf.Cos(angle * 0.5f * Mathf.Deg2Rad);
            GuardCost = ReadNumber(fields["guardCost"], 0) ?? 20;
            GuardRecovery = ReadNumber(fields["guardRecovery"], 0) ?? 8;
            BreakDamageRatio = ReadNumber(fields["breakDamageRatio"], 0.001f, 1) ?? 0.5f;
            BreakStun = ReadSeconds(fields["breakStun"], 0.01f) ?? 1.2f;
            ParryWindow = ReadSeconds(fields["parryWindow"]) ?? 0.16f;
            MissCooldown = ReadSeconds(fields["missCooldown"]) ?? 0.4f;
            ParryStamina = ReadNumber(fields["parryStamina"], 0) ?? 10;
            ParryPostureDamage = ReadNumber(fields["parryPostureDamage"], 0) ?? 20;
            ParryContinuation = ReadSeconds(fields["parryContinuation"]) ?? 1.8f;
        }
    }

    public enum DefenseResult { Unprotected, Blocked, GuardBroken, Parried, Countered, Protected }

    // 单个角色的防御状态。普通伤害没有来源方向，不参与正面格挡。
    public sealed class PlayerDefense
    {
        private readonly DefenseConfig config;
        private readonly PlayerStamina stamina;
        private readonly ComboContext combo;
        private readonly FightingSpirit spirit;
        private readonly TechniqueWindow techniques;
        public bool IsGuarding { get; private set; }
        private double parryUntil, nextParryAt, feedbackUntil;
        public bool IsParrying => Time.timeAsDouble < parryUntil;
        public bool ShowSuccess => Time.timeAsDouble < feedbackUntil;
        public int SuccessfulParries { get; private set; }
        internal event System.Action ParryStarted;
        public float CooldownRemaining => IsParrying ? 0 : Mathf.Max(0, (float)(nextParryAt - Time.timeAsDouble));
        internal float GuardRecovery => config.GuardRecovery;
        internal float ParryPostureDamage => config.ParryPostureDamage;
        internal float BreakDamageRatio => config.BreakDamageRatio;
        internal float BreakStun => config.BreakStun;

        internal PlayerDefense(DefenseConfig config, PlayerStamina stamina, ComboContext combo, FightingSpirit spirit,
            TechniqueWindow techniques)
        {
            this.config = config;
            this.stamina = stamina;
            this.combo = combo;
            this.spirit = spirit;
            this.techniques = techniques;
        }

        internal bool UpdateRequest(bool pressed, bool held)
        {
            var now = Time.timeAsDouble;
            if (pressed) techniques.Clear();
            // 只有合法时刻的新按下能启动窗口。成功会立即解除下一次弹反的限制。
            if (pressed && now >= nextParryAt && config.ParryWindow > 0)
            {
                parryUntil = now + config.ParryWindow;
                ParryStarted?.Invoke();
                nextParryAt = parryUntil + config.MissCooldown;
            }
            IsGuarding = held;
            return held || IsParrying;
        }

        internal void Lower()
        {
            IsGuarding = false;
            parryUntil = feedbackUntil = 0;
        }

        internal void Reset()
        {
            Lower();
            nextParryAt = 0;
            SuccessfulParries = 0;
        }

        internal DefenseResult Resolve(Transform defender, Vector3 origin, bool canParry)
        {
            if (!IsGuarding && !(canParry && IsParrying)) return DefenseResult.Unprotected;
            var incoming = Vector3.ProjectOnPlane(origin - defender.position, Vector3.up);
            if (incoming.sqrMagnitude < 0.0001f ||
                Vector3.Dot(defender.forward, incoming.normalized) + 0.000001f < config.GuardDot)
                return DefenseResult.Unprotected;

            if (canParry && IsParrying)
            {
                var now = Time.timeAsDouble;
                parryUntil = nextParryAt = 0;
                feedbackUntil = now + 0.25;
                SuccessfulParries++;
                stamina.Restore(config.ParryStamina);
                spirit.OnParry();
                techniques.AfterParry();
                combo.RefreshAfterParry(config.ParryContinuation, now);
                return DefenseResult.Parried;
            }
            techniques.Clear();
            combo.Reset();
            if (stamina.TryBlock(config.GuardCost, Time.timeAsDouble))
                return DefenseResult.Blocked;
            Lower();
            return DefenseResult.GuardBroken;
        }
    }
}
