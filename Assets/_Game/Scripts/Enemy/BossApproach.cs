using UnityEngine;

namespace UnityARPG.Enemy
{
    public enum BossApproachState { Waiting, Turning, Approaching, Holding, Blocked, Committed, Interrupted, Finished }

    // 每局独立的接战和站位状态，只向现有攻击控制器交付出刀条件。
    public sealed class BossApproach
    {
        private readonly BossApproachConfig config;
        private readonly BossMotor motor;
        internal BossMotor Motor => motor;
        private double finishedAt;
        private bool holding;
        private float advanceDistance;
        private float travelProgress;
        internal Vector3 RemainingTravel => advanceDirection * (advanceDistance * (1 - travelProgress));
        private Vector3 advanceDirection;

        public BossApproachState State { get; private set; }
        public bool HasStarted { get; private set; }
        public double StartedAt { get; private set; }
        internal event System.Action Engaged;
        public double Elapsed => !HasStarted ? 0 :
            (State == BossApproachState.Finished ? finishedAt : Time.timeAsDouble) - StartedAt;

        internal BossApproach(BossApproachConfig config, CapsuleCollider body, LayerMask terrain)
        {
            this.config = config;
            motor = new BossMotor(body, terrain);
        }

        internal void Reset()
        {
            State = BossApproachState.Waiting;
            holding = HasStarted = false;
            StartedAt = finishedAt = 0;
            motor.Reset();
        }

        internal void Finish()
        {
            if (State == BossApproachState.Finished) return;
            finishedAt = Time.timeAsDouble;
            State = BossApproachState.Finished;
        }

        internal void Interrupt()
        {
            if (HasStarted && State != BossApproachState.Finished) State = BossApproachState.Interrupted;
        }

        internal void Commit() => State = BossApproachState.Committed;

        internal bool Retreat(Vector3 direction, float distance)
        {
            holding = false;
            return motor.Advance(direction, distance);
        }

        internal void PrepareStrike(BossStrike strike, BossBranchesConfig branch, Vector3 forward, Vector3 offset)
        {
            advanceDirection = forward;
            travelProgress = 0;
            advanceDistance = strike switch
            {
                BossStrike.Leap or BossStrike.Meteor or BossStrike.Thrust => Mathf.Max(0, Vector3.Dot(offset, forward) - branch.LandingGap),
                BossStrike.Shoulder => branch.ShoulderStep,
                BossStrike.Grab => branch.GrabMotion.Step,
                _ => 0
            };
        }

        internal void AdvanceStrike(BossStrike strike, BossBranchesConfig branch, float before, float after)
        {
            var jumping = strike is BossStrike.Leap or BossStrike.Meteor;
            if (advanceDistance <= 0 && !jumping) return;
            var start = jumping ? 0.32f : 0.62f;
            var a = Mathf.InverseLerp(start, 1, before);
            var b = Mathf.InverseLerp(start, 1, after);
            if (b <= a) return;
            travelProgress = b;
            var height = jumping ? 4 * branch.JumpHeight * b * (1 - b) : 0;
            if (b < 1) motor.SetLift(height);
            if (advanceDistance > 0)
            {
                holding = false;
                if (!motor.Advance(advanceDirection, advanceDistance * (b - a))) advanceDistance = 0;
            }
            if (b >= 1) Land();
        }

        internal void Land() => motor.SetLift(0);

        internal bool Step(Vector3 offset, bool visible, float attackRange, float delta, float stopLimit = float.PositiveInfinity)
        {
            if (State == BossApproachState.Finished) return false;
            var distance = offset.magnitude;
            if (!HasStarted)
            {
                if (!visible || distance > config.AlertRadius) return false;
                HasStarted = true;
                StartedAt = Time.timeAsDouble;
                Engaged?.Invoke();
            }
            if (!visible)
            {
                State = BossApproachState.Blocked;
                return false;
            }

            // 已停步时允许玩家略微拉开；跨过外圈才重新追到内圈。
            var flat = Vector3.ProjectOnPlane(offset, Vector3.up);
            var gap = flat.magnitude;
            var stop = Mathf.Min(config.StopDistance, Mathf.Min(attackRange, stopLimit));
            var resume = Mathf.Min(config.ResumeDistance, Mathf.Min(attackRange, stopLimit));
            holding = gap <= (holding ? resume : stop + 0.0001f);
            if (gap < 0.001f)
            {
                State = BossApproachState.Blocked;
                return false;
            }
            var direction = flat / gap;
            if (!motor.Turn(direction, config.TurnSpeed * delta))
            {
                State = BossApproachState.Turning;
                return false;
            }
            if (holding)
            {
                State = BossApproachState.Holding;
                return distance <= attackRange;
            }
            var requested = Mathf.Min(config.Speed * delta, gap - stop);
            State = motor.Advance(direction, requested) ? BossApproachState.Approaching : BossApproachState.Blocked;
            return false;
        }
    }
}
