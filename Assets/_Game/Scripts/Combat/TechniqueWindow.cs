using UnityEngine;

namespace UnityARPG.Combat
{
    // 最近一次合格前置决定派生。组合识别只提交意图，动作层仍需检查资源和控制状态。
    internal sealed class TechniqueWindow : IAttackChordHandler
    {
        private readonly SpiritConfig config;
        private AttackKind available, requested;
        private double expiresAt;
        public AttackKind Available => Time.timeAsDouble < expiresAt ? available : AttackKind.None;
        public bool IsWindowOpen => Available != AttackKind.None;

        internal TechniqueWindow(SpiritConfig config) => this.config = config;

        internal void AfterDodge() => Open(AttackKind.Pursuit, config.PursuitWindow);
        internal void AfterParry() => Open(AttackKind.Breaker, config.BreakerWindow);
        internal void AfterLight(float duration) => Open(AttackKind.Sheathe, duration);

        private void Open(AttackKind kind, float duration)
        {
            available = kind;
            expiresAt = Time.timeAsDouble + duration;
            requested = AttackKind.None;
        }

        public void OnAttackChord() => requested = Available;

        internal AttackKind TakeRequest()
        {
            var kind = requested;
            if (kind != AttackKind.None) Clear();
            return kind;
        }

        internal void DiscardRequest() => requested = AttackKind.None;

        internal void Clear()
        {
            available = requested = AttackKind.None;
            expiresAt = 0;
        }
    }
}
