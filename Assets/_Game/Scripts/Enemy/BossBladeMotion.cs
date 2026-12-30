using UnityARPG.Combat;
using UnityEngine;

namespace UnityARPG.Enemy
{
    // 在灰盒刀柄上采样水平转角和抬刀角，刀身绕握点运动，判定仍由战斗时间轴提交。
    internal static class BossBladeMotion
    {
        private readonly struct Pose
        {
            private readonly Vector3 grip;
            private readonly float yaw, pitch;

            public Pose(Vector3 grip, float yaw, float pitch)
            {
                this.grip = grip;
                this.yaw = yaw;
                this.pitch = pitch;
            }

            public void BlendTo(Transform blade, Pose next, float progress)
            {
                var t = Mathf.SmoothStep(0, 1, progress);
                var rotation = Quaternion.Euler(Mathf.Lerp(pitch, next.pitch, t), Mathf.Lerp(yaw, next.yaw, t), 0);
                var center = Vector3.Lerp(grip, next.grip, t) + rotation * Vector3.forward * (blade.localScale.z * 0.5f);
                blade.SetLocalPositionAndRotation(center, rotation);
            }
        }

        private static readonly Pose Rest = new(new Vector3(0.45f, 0, 0.1f), 0, 0);
        private static readonly Pose Pull = new(new Vector3(0.32f, 0.24f, -0.08f), 108, -14);
        private static readonly Pose SweepStart = new(new Vector3(0.3f, 0.12f, 0.63f), 35, 0);
        private static readonly Pose SweepEnd = new(new Vector3(-0.39f, -0.05f, 0.47f), -64, 8);
        private static readonly Pose Low = new(new Vector3(-0.31f, -0.19f, 0.16f), -83, 25);
        private static readonly Pose RiseStart = new(new Vector3(-0.26f, -0.15f, 0.64f), -30, 18);
        private static readonly Pose High = new(new Vector3(0.37f, 0.36f, 0.48f), 52, -44);
        // 近身正视时玩家头部会遮住腰前，举剑到肩高，退步时向持剑侧收回。
        private static readonly Pose Guard = new(new Vector3(0.48f, 0.51f, 0.5f), -90, -16);
        private static readonly Pose Brace = new(new Vector3(0.38f, 0.36f, 0.46f), -96, -40);
        private static readonly Pose Withdraw = new(new Vector3(0.62f, 0.12f, 0.24f), 42, 16);
        private static readonly Pose Overhead = new(new Vector3(0.12f, 0.86f, 0.12f), 6, -96);
        private static readonly Pose Lean = new(new Vector3(0.34f, 0.73f, -0.22f), 34, -138);
        private static readonly Pose Falling = new(new Vector3(0.04f, 0.55f, 0.57f), 5, -35);
        private static readonly Pose Impact = new(new Vector3(0.05f, -0.31f, 0.64f), 5, 38);
        private static readonly Pose Aim = new(new Vector3(0.54f, 0.33f, 0.06f), -7, -8);
        private static readonly Pose Point = new(new Vector3(0.05f, 0.04f, 0.88f), -2, 0);
        private static readonly Pose SpinPull = new(new Vector3(0.54f, 0.04f, -0.15f), 103, 6);
        private static readonly Pose Tuck = new(new Vector3(0.54f, -0.24f, -0.23f), 146, 18);
        private static readonly Pose DropSword = new(new Vector3(0.55f, -0.18f, 0.07f), 128, 21);

        internal static void Sample(Transform blade, EnemyAttackController action)
        {
            var defense = action.Defense;
            if (defense?.Busy == true)
            {
                var p = defense.Progress;
                switch (defense.State)
                {
                    case BossDefenseState.Guard: Rest.BlendTo(blade, Guard, p); break;
                    case BossDefenseState.Recoil: Guard.BlendTo(blade, Brace, p); break;
                    case BossDefenseState.Retreat:
                        (defense.RetreatAfterBlock ? Brace : Guard).BlendTo(blade, Withdraw, p);
                        break;
                    case BossDefenseState.Settle: Withdraw.BlendTo(blade, Rest, p); break;
                }
                return;
            }
            var t = action.PhaseProgress;
            if (action.CurrentStrike == BossStrike.Burst)
            {
                Impact.BlendTo(blade, Rest, action.Phase == AttackPhase.Recovery ? t : 0);
                return;
            }
            if (action.CurrentStrike is BossStrike.Cleave or BossStrike.DelayedCleave or BossStrike.Leap
                or BossStrike.Meteor or BossStrike.FrenzyFinish or BossStrike.Rift
                or BossStrike.Thrust or BossStrike.Spin or BossStrike.Shoulder or BossStrike.Grab)
            {
                SampleBranch(blade, action, t);
                return;
            }
            if (action.CurrentStrike == BossStrike.Counter && action.Phase == AttackPhase.Windup)
            {
                if (t < 0.55f) Brace.BlendTo(blade, Low, t / 0.55f);
                else Low.BlendTo(blade, RiseStart, (t - 0.55f) / 0.45f);
                return;
            }
            if (action.CurrentStrike is BossStrike.ReturnCut or BossStrike.Counter or BossStrike.FrenzyReturn)
            {
                if (action.Phase == AttackPhase.Windup) Low.BlendTo(blade, RiseStart, t);
                else if (action.Phase == AttackPhase.Active) RiseStart.BlendTo(blade, High, t);
                else
                {
                    var hold = action.CurrentStrike == BossStrike.ReturnCut ? action.ReturnDelay : 0;
                    High.BlendTo(blade, Rest, (action.Elapsed - action.Timing.ActiveEnd - hold)
                        / (action.Timing.Recovery - hold));
                }
                return;
            }

            if (action.Phase == AttackPhase.Windup)
            {
                if (t < 0.75f) Rest.BlendTo(blade, Pull, t / 0.75f);
                else Pull.BlendTo(blade, SweepStart, (t - 0.75f) / 0.25f);
            }
            else if (action.Phase == AttackPhase.Active)
                SweepStart.BlendTo(blade, SweepEnd, t);
            else
            {
                var recovery = action.Elapsed - action.Timing.ActiveEnd;
                var delay = Mathf.Min(action.LinkDelay, action.Timing.Recovery * 0.9f);
                if (recovery < delay) SweepEnd.BlendTo(blade, Low, recovery / delay);
                else Low.BlendTo(blade, Rest, (recovery - delay) / (action.Timing.Recovery - delay));
            }
        }

        private static void SampleBranch(Transform blade, EnemyAttackController action, float t)
        {
            var from = action.FromReturn ? High : Rest;
            var windup = action.Phase == AttackPhase.Windup;
            var active = action.Phase == AttackPhase.Active;
            switch (action.CurrentStrike)
            {
                case BossStrike.Spin:
                    if (windup) from.BlendTo(blade, SpinPull, t);
                    else if (active)
                    {
                        var yaw = 103 - 360 * t;
                        var rotation = Quaternion.Euler(0, yaw, 0);
                        var reach = 0.56f + 0.5f * blade.localScale.z;
                        blade.SetLocalPositionAndRotation(rotation * Vector3.forward * reach, rotation);
                    }
                    else SpinPull.BlendTo(blade, Rest, t);
                    return;
                case BossStrike.Thrust:
                    if (windup && t < 0.62f) from.BlendTo(blade, Aim, t / 0.62f);
                    else if (windup) Aim.BlendTo(blade, Point, (t - 0.62f) / 0.38f);
                    else Point.BlendTo(blade, Rest, active ? 0 : t);
                    return;
                case BossStrike.Grab:
                    if (windup) from.BlendTo(blade, DropSword, t * 2);
                    else DropSword.BlendTo(blade, Rest, action.Grab?.Active == true ? action.Grab.Rise : active ? 0 : t);
                    return;
                case BossStrike.Shoulder:
                    if (windup) from.BlendTo(blade, Tuck, Mathf.Min(1, t / 0.62f));
                    else Tuck.BlendTo(blade, Rest, active ? 0 : t);
                    return;
            }

            if (active) Falling.BlendTo(blade, Impact, t);
            else if (!windup) Impact.BlendTo(blade, Rest, (t - 0.25f) / 0.75f);
            else if (action.CurrentStrike == BossStrike.DelayedCleave)
            {
                // 后仰、停剑、发力。停顿期间判定盒仍未生效。
                if (t < 0.78f) from.BlendTo(blade, Lean, Mathf.Min(1, t / 0.42f));
                else Lean.BlendTo(blade, Falling, (t - 0.78f) / 0.22f);
            }
            else if ((action.CurrentStrike is BossStrike.Leap or BossStrike.Meteor) && t < 0.32f)
                from.BlendTo(blade, Tuck, t / 0.32f);
            else
            {
                var jumping = action.CurrentStrike is BossStrike.Leap or BossStrike.Meteor;
                var start = jumping ? 0.32f : 0;
                if (t < 0.72f) (jumping ? Tuck : from).BlendTo(blade, Overhead, (t - start) / (0.72f - start));
                else Overhead.BlendTo(blade, Falling, (t - 0.72f) / 0.28f);
            }
        }
    }
}
