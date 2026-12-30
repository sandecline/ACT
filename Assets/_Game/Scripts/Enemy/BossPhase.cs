using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using UnityEngine;
using static UnityARPG.Combat.CombatConfigJson;

namespace UnityARPG.Enemy
{
    internal sealed class BossPhaseConfig
    {
        internal readonly bool Enabled;
        internal readonly float Maximum, Threshold, Duration;
        internal readonly BossSecondConfig Moves;

        internal BossPhaseConfig(JToken token)
        {
            var fields = BossBranchesConfig.ReadObject(token);
            CheckFields(fields, "enabled", "maximumHealth", "threshold", "duration", "moves");
            if (fields["enabled"] is { Type: not (JTokenType.Null or JTokenType.Boolean) })
                throw new JsonException("bossPhase.enabled 应为布尔值或 null。");
            Enabled = (bool?)fields["enabled"] ?? false;
            Maximum = ReadNumber(fields["maximumHealth"], 1, 1000000) ?? 2500;
            Threshold = ReadNumber(fields["threshold"], 0.01f, 0.99f) ?? 0.5f;
            Duration = ReadSeconds(fields["duration"], 0.05f) ?? 1.35f;
            Moves = new BossSecondConfig(fields["moves"]);
        }
    }

    public enum BossPhaseState { First, Pending, Changing, Second, Finished }

    // 阈值由实扣生命判定，不截断伤害。破势和双人动作期间只保留请求，不推进换阶段计时。
    public sealed class BossPhase
    {
        private readonly BossPhaseConfig config;
        private float elapsed;
        public BossPhaseState State { get; private set; }
        public float Progress => Mathf.Clamp01(elapsed / config.Duration);
        public bool Second => State == BossPhaseState.Second;
        internal event System.Action EnteredSecond;

        internal BossPhase(BossPhaseConfig settings) => config = settings;

        internal void Reset()
        {
            State = BossPhaseState.First;
            elapsed = 0;
        }

        internal void Finish() => State = BossPhaseState.Finished;

        internal void Observe(float ratio)
        {
            if (State == BossPhaseState.First && ratio > 0 && ratio <= config.Threshold)
                State = BossPhaseState.Pending;
        }

        internal bool Advance(float delta, EnemyPosture posture)
        {
            if (State == BossPhaseState.Pending) State = BossPhaseState.Changing;
            if (State != BossPhaseState.Changing) return false;
            elapsed += delta;
            if (elapsed >= config.Duration)
            {
                posture.Reset();
                State = BossPhaseState.Second;
                EnteredSecond?.Invoke();
            }
            return true;
        }
    }
}
