using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using UnityEngine;
using static UnityARPG.Combat.CombatConfigJson;

namespace UnityARPG.Combat
{
    internal sealed class HealingConfig
    {
        internal int Uses { get; }
        internal float Amount { get; }
        internal float ApplyAt { get; }
        internal float Duration { get; }
        internal float WalkRatio { get; }

        internal HealingConfig(JObject fields)
        {
            CheckFields(fields, "schemaVersion", "revision", "uses", "amount", "applyAt", "duration", "walkRatio");
            var uses = fields["uses"];
            if (uses != null && uses.Type != JTokenType.Null && (uses.Type != JTokenType.Integer
                || !int.TryParse(uses.ToString(), out var count) || count < 0))
                throw new JsonException("uses 需要非负整数。");
            Uses = (int?)uses ?? 5;
            Amount = ReadNumber(fields["amount"], 0.001f) ?? 35;
            ApplyAt = ReadSeconds(fields["applyAt"], 0.01f) ?? 0.9f;
            Duration = ReadSeconds(fields["duration"], 0.01f) ?? 1.5f;
            WalkRatio = ReadNumber(fields["walkRatio"], 0, 1) ?? 0.4f;
            if (ApplyAt > Duration) throw new JsonException("药剂生效时刻不能超过动作时长。");
        }
    }

    // 只持有本局药剂状态。命中按接触时刻推进，帧末再补齐没有来击的时间段。
    public sealed class PlayerHealing
    {
        private readonly ActorHealth health;
        private readonly HealingConfig config;
        private double startedAt;

        public bool Active { get; private set; }
        public bool Applied { get; private set; }
        public int Remaining { get; private set; }
        public int Capacity => config.Uses;
        public int Used => Capacity - Remaining;
        public float TotalRestored { get; private set; }
        public float ApplyAt => config.ApplyAt;
        public float Duration => config.Duration;
        public float WalkRatio => config.WalkRatio;
        public float Elapsed => Active ? (float)(Time.timeAsDouble - startedAt) : 0;
        public bool CanDodge => Active && Due(Time.timeAsDouble);

        internal PlayerHealing(ActorHealth owner, HealingConfig settings)
        {
            health = owner;
            config = settings;
            Reset();
        }

        internal bool TryStart(double now)
        {
            if (Active || Remaining == 0 || health == null || !health.isActiveAndEnabled
                || !health.IsAlive || health.Current >= health.Maximum) return false;
            startedAt = now;
            Active = true;
            return true;
        }

        private bool Due(double time) => time - startedAt >= ApplyAt - 0.000001;

        internal void Advance(double time)
        {
            if (!Active || !Due(time)) return;
            if (!Applied)
            {
                var restored = health.Restore(config.Amount);
                if (restored <= 0)
                {
                    Cancel();
                    return;
                }
                Remaining--;
                TotalRestored += restored;
                Applied = true;
            }
            if (time - startedAt >= Duration - 0.000001) Cancel();
        }

        internal void Cancel() => Active = Applied = false;

        internal void Reset()
        {
            Cancel();
            Remaining = Capacity;
            TotalRestored = 0;
        }
    }
}
