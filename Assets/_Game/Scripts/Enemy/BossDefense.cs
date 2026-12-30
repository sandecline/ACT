using UnityEngine;

namespace UnityARPG.Enemy
{
    public enum BossDefenseState { None, Guard, Recoil, Retreat, Settle }

    // 一轮攻势最多换来一次防守机会。举剑、受力、撤步期间不转身也不重新追踪。
    public sealed class BossDefense
    {
        private readonly BossDefenseConfig config;
        private double started;
        private Vector3 forward;
        private float retreatProgress;

        public BossDefenseState State { get; private set; }
        public bool IsGuarding => GuardAt(Time.timeAsDouble);
        internal bool RetreatAfterBlock { get; private set; }
        internal bool Busy => State != BossDefenseState.None;
        internal float Progress => State switch
        {
            BossDefenseState.Guard => ProgressSinceStart(config.Raise),
            BossDefenseState.Recoil => ProgressSinceStart(config.Recoil),
            BossDefenseState.Retreat => retreatProgress,
            BossDefenseState.Settle => ProgressSinceStart(config.Settle),
            _ => 0
        };

        internal BossDefense(BossDefenseConfig config) => this.config = config;

        internal void TryRaise(Vector3 facing, Vector3 offset, bool visible)
        {
            if (!visible || offset.sqrMagnitude > config.Range * config.Range
                || !InFront(facing, offset, config.GuardDot)) return;
            forward = facing;
            Enter(BossDefenseState.Guard);
        }

        private static bool InFront(Vector3 facing, Vector3 offset, float minDot)
        {
            offset.y = 0;
            return offset.sqrMagnitude > 0.0001f && Vector3.Dot(facing, offset.normalized) + 0.000001f >= minDot;
        }

        private bool GuardAt(double time) => State == BossDefenseState.Guard
            && time >= started + config.Raise && time < started + config.Raise + config.Hold;

        internal bool CanBlock(Vector3 offset, double time) =>
            GuardAt(time) && InFront(forward, offset, config.GuardDot);

        internal void Block() => Enter(BossDefenseState.Recoil);
        internal void Cancel() => State = BossDefenseState.None;

        internal void Move(BossApproach approach)
        {
            if (State != BossDefenseState.Retreat) return;
            var next = ProgressSinceStart(config.RetreatTime);
            var step = (next - retreatProgress) * config.RetreatDistance;
            retreatProgress = next;
            if (step > 0 && (!approach.Retreat(-forward, step) || next >= 1))
                Enter(BossDefenseState.Settle);
        }

        // 等本帧实际接触全部结算后才结束格挡，避免大步长跨过窗口末端时漏挡。
        internal bool FinishFrame(Vector3 offset, bool visible)
        {
            var now = Time.timeAsDouble;
            if (State == BossDefenseState.Settle && now >= started + config.Settle)
                Cancel();
            else if (State == BossDefenseState.Guard && now >= started + config.Raise + config.Hold)
                Enter(BossDefenseState.Retreat);
            else if (State == BossDefenseState.Recoil && now >= started + config.Recoil)
            {
                if (visible && offset.sqrMagnitude <= config.CounterRange * config.CounterRange
                    && InFront(forward, offset, config.CounterDot))
                {
                    Cancel();
                    return true;
                }
                Enter(BossDefenseState.Retreat);
            }
            return false;
        }

        private float ProgressSinceStart(float duration) =>
            Mathf.Clamp01((float)((Time.timeAsDouble - started) / duration));

        private void Enter(BossDefenseState state)
        {
            if (state == BossDefenseState.Retreat) RetreatAfterBlock = State == BossDefenseState.Recoil;
            State = state;
            started = Time.timeAsDouble;
            retreatProgress = 0;
        }
    }
}
