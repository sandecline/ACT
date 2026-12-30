using System;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using UnityEngine;
using static UnityARPG.Combat.CombatConfigJson;

namespace UnityARPG.Enemy
{
    public enum PosturePhase { Stable, Staggering, Vulnerable, Rising }

    internal sealed class PostureConfig
    {
        public float Maximum { get; }
        public float Delay { get; }
        public float Recovery { get; }
        public float StaggerTime { get; }
        public float RiseAt { get; }
        public float FinishAt { get; }

        public PostureConfig(JToken token)
        {
            if (token != null && token.Type is not (JTokenType.Null or JTokenType.Object))
                throw new JsonException("posture 应为对象或 null。");
            var fields = token as JObject ?? new JObject();
            CheckFields(fields, "maximum", "delay", "recovery", "staggerTime", "vulnerableTime", "riseTime");
            Maximum = ReadNumber(fields["maximum"], 1) ?? 250;
            Delay = ReadSeconds(fields["delay"]) ?? 5;
            Recovery = ReadNumber(fields["recovery"], 0) ?? 12;
            StaggerTime = ReadSeconds(fields["staggerTime"], 0.01f) ?? 0.5f;
            RiseAt = StaggerTime + (ReadSeconds(fields["vulnerableTime"], 0.01f) ?? 2.5f);
            FinishAt = RiseAt + (ReadSeconds(fields["riseTime"], 0.01f) ?? 1);
            if (RiseAt <= StaggerTime || FinishAt <= RiseAt)
                throw new JsonException("posture 各阶段之和超出计时精度。");
        }
    }

    // 只属于敌人的架势余额。破势期间不重开计时，起身结束才能再次积累。
    public sealed class EnemyPosture
    {
        private readonly PostureConfig config;
        private double recoverAt, brokenAt;
        public float Maximum { get; }
        public float Current { get; private set; }
        public PosturePhase Phase { get; private set; }
        public bool IsBroken => Phase != PosturePhase.Stable;
        internal event System.Action Broken;

        internal EnemyPosture(PostureConfig config, float? maximum = null)
        {
            this.config = config;
            Maximum = maximum ?? config.Maximum;
            Reset();
        }

        internal void Reset()
        {
            Current = Maximum;
            Phase = PosturePhase.Stable;
            recoverAt = brokenAt = 0;
        }

        internal void Lose(float amount, double now)
        {
            if (IsBroken || amount <= 0) return;
            Current = Mathf.Max(0, Current - amount);
            recoverAt = now + config.Delay;
            if (Current > 0) return;
            brokenAt = now;
            Phase = PosturePhase.Staggering;
            Broken?.Invoke();
        }

        internal bool CanExecute(double now) => Phase == PosturePhase.Vulnerable && now - brokenAt < config.RiseAt;

        internal void Rise(double now)
        {
            Phase = PosturePhase.Rising;
            brokenAt = now - config.RiseAt;
        }

        internal void Advance(double now, float delta, float healthRatio)
        {
            if (IsBroken)
            {
                var elapsed = now - brokenAt;
                if (elapsed >= config.FinishAt) Reset();
                else if (elapsed >= config.RiseAt) Phase = PosturePhase.Rising;
                else if (elapsed >= config.StaggerTime) Phase = PosturePhase.Vulnerable;
                return;
            }
            if (Current >= Maximum || now <= recoverAt) return;
            var factor = healthRatio > 0.75f ? 1 : healthRatio > 0.5f ? 0.8f : healthRatio > 0.25f ? 0.6f : 0.4f;
            var seconds = (float)Math.Min(delta, now - recoverAt);
            Current = Mathf.Min(Maximum, Current + config.Recovery * factor * seconds);
        }
    }
}
