using System;
using UnityEngine;

namespace UnityARPG.Combat
{
    public enum SheatheRejection { None, Stamina }

    // 纳刀准备和持刀待发独立于攻击时间轴；续势仍由 ComboContext 按原截止点推进。
    public sealed class KatanaStance
    {
        private readonly SpiritConfig config;
        private readonly PlayerStamina stamina;
        private double readyAt;
        private double rejectedUntil;
        public bool Queued { get; internal set; }
        public SheatheRejection Rejection => Time.timeAsDouble < rejectedUntil
            ? SheatheRejection.Stamina
            : SheatheRejection.None;
        public bool Active { get; private set; }
        public bool Ready { get; private set; }
        public float Progress { get; private set; }
        public float WalkRatio => Ready ? config.SheathedWalkRatio : 0;

        internal KatanaStance(SpiritConfig config, PlayerStamina stamina)
        {
            this.config = config;
            this.stamina = stamina;
        }

        internal void TryEnter(double now)
        {
            if (Active) return;
            if (!stamina.TrySheathe(now))
            {
                rejectedUntil = now + 1.1;
                return;
            }
            rejectedUntil = 0;
            Active = true;
            readyAt = now + config.SheatheDuration;
        }

        internal void Advance(double now, float delta)
        {
            var elapsed = now - readyAt;
            Progress = Mathf.Clamp01(1 + (float)(elapsed / config.SheatheDuration));
            Ready = elapsed >= 0;
            // 大帧跨过准备结束点时只收取实际维持部分的费用。
            if (Ready && !stamina.MaintainStance(now, (float)Math.Min(elapsed, delta))) Exit();
        }

        internal void Exit()
        {
            Queued = Active = Ready = false;
            rejectedUntil = 0;
            Progress = 0;
        }
    }
}
