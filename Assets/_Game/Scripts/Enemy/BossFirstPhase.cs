using System.Collections.Generic;
using UnityEngine;

namespace UnityARPG.Enemy
{
    // 每局独立维护选招顺序与冷却。一次决策最多同时有两种有效剑招和收招。
    internal sealed class BossFirstPhase
    {
        private readonly BossBranchesConfig config;
        private readonly BossTactics tactics;
        private readonly Dictionary<BossStrike, double> readyAt = new(6);
        private System.Random random;
        private BossStrike previous;

        internal BossFirstPhase(BossBranchesConfig config, BossTactics tactics)
        {
            this.config = config;
            this.tactics = tactics;
            Reset();
        }

        internal void Reset()
        {
            random = new System.Random(config.Seed);
            previous = BossStrike.None;
            readyAt.Clear();
        }

        // 首次接战仍走近示范横断。之后仅在贴身或拉远时，允许单独起手一次。
        internal BossBranch Opening(float gap)
        {
            if (gap <= config.Close && Weight(config.Grab) > 0)
                return Choose(config.Shoulder, config.Grab, false);
            var option = gap <= config.Close ? config.Shoulder
                : gap <= config.Near ? null
                : gap <= config.Mid ? config.Thrust
                : gap <= config.Far ? config.Leap : null;
            return Weight(option) > 0 ? Commit(option) : null;
        }

        internal BossBranch FollowUp(Vector3 forward, Vector3 offset)
        {
            offset.y = 0;
            var gap = offset.magnitude;
            if (gap < 0.001f || gap > config.Far) return null;
            var dot = Vector3.Dot(forward, offset / gap);
            if (dot + 0.000001f < config.FrontDot)
                return gap <= config.Near ? Choose(config.Spin) : null;
            if (gap <= config.Close) return Choose(config.Shoulder, config.Grab);
            if (gap <= config.Near) return Choose(config.Cleave, config.Delayed);
            return Choose(gap <= config.Mid ? config.Thrust : config.Leap);
        }

        private BossBranch Choose(BossBranch first, BossBranch second = null, bool allowStop = true)
        {
            var a = Weight(first);
            var b = Weight(second);
            if (a + b <= 0) return null;
            var stop = allowStop ? config.StopWeight * (tactics?.LowPosture == true ? 1.4f : 1) : 0;
            var draw = random.NextDouble() * (stop + a + b);
            if (draw < stop) return null;
            return Commit(draw - stop < a || b == 0 ? first : second);
        }

        private float Weight(BossBranch option)
        {
            if (option == null || (readyAt.TryGetValue(option.Strike, out var time) && Time.timeAsDouble < time))
                return 0;
            return option.Weight * (tactics?.Bias(option.Strike) ?? 1) * (previous == option.Strike ? config.RepeatScale : 1);
        }

        private BossBranch Commit(BossBranch option)
        {
            previous = option.Strike;
            readyAt[previous] = Time.timeAsDouble + option.Cooldown;
            return option;
        }
    }
}
