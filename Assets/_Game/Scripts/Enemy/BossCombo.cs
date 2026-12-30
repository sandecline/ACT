using UnityEngine;

namespace UnityARPG.Enemy
{
    public enum BossStrike { None, Sweep, ReturnCut, Counter, Cleave, DelayedCleave, Spin, Thrust, Shoulder, Leap, Grab,
        Frenzy, FrenzyReturn, FrenzyFinish, Rift, Burst, BloodMoon, Meteor }

    // 只在横断、回锋各自的接续点采样一次，不依赖玩家按键或隐藏资源。
    internal sealed class BossCombo
    {
        private readonly BossComboConfig config;
        private readonly BossBranchesConfig branches;
        private readonly BossFirstPhase phase;
        private readonly BossSecondPhase second;
        private readonly BossTactics tactics;
        private readonly BossStrike drill;
        private bool extraPair;
        private bool linkChecked;
        private bool opened;
        private BossBranch branch;
        internal bool FromReturn { get; private set; }
        internal float ReturnDelay => drill == BossStrike.None && phase != null && !extraPair && branches.MaxChain == 3 && (tactics?.Profile.FirstChain ?? 3) >= 3 ? branches.LinkDelay : 0;

        internal BossStrike Strike { get; private set; }
        private BossStrikeConfig counter;
        internal BossStrikeConfig Current => Strike switch
        {
            BossStrike.Sweep => config.Sweep,
            BossStrike.ReturnCut => config.ReturnCut,
            BossStrike.Counter => counter,
            _ => second?.Attack ?? branch?.Attack
        };
        internal float LinkDelay => config.LinkDelay;

        internal BossCombo(BossComboConfig config, BossBranchesConfig branches, BossSecondConfig moves, BossTactics tactics,
            BossStrike drill)
        {
            this.drill = drill;
            this.config = config;
            this.branches = branches;
            this.tactics = tactics;
            if (branches.Enabled) phase = new BossFirstPhase(branches, tactics);
            if (moves != null && (branches.Enabled || drill != BossStrike.None)) second = new BossSecondPhase(moves, branches, tactics);
        }

        internal void Reset()
        {
            opened = false;
            phase?.Reset();
            second?.Reset();
            End();
        }

        internal float PracticeRange(float normal) => drill is BossStrike.Grab or BossStrike.Shoulder
            ? Mathf.Min(normal, branches.Close) : normal;

        // 定招仅替换起手选择。后续每一刀仍按普通时间轴、朝向、碰撞和受击处理。
        private bool StartDrill(float gap, bool ready)
        {
            var ranged = drill is BossStrike.Leap or BossStrike.Thrust or BossStrike.BloodMoon or BossStrike.Meteor;
            if (!ready && (!ranged || gap > branches.Far)) return false;
            branch = drill switch
            {
                BossStrike.Cleave => branches.Cleave,
                BossStrike.DelayedCleave => branches.Delayed,
                BossStrike.Spin => branches.Spin,
                BossStrike.Thrust => branches.Thrust,
                BossStrike.Leap => branches.Leap,
                BossStrike.Shoulder => branches.Shoulder,
                BossStrike.Grab => branches.Grab,
                _ => null
            };
            if (branch == null && drill != BossStrike.Sweep) second.StartSequence(drill);
            Strike = drill;
            linkChecked = false;
            return true;
        }

        internal bool TryStart(float gap, bool ready, bool awakened)
        {
            if (drill != BossStrike.None) return StartDrill(gap, ready);
            if (!ready && (!opened && !awakened || gap <= branches.Near || gap > branches.Far)) return false;
            if (tactics != null && !tactics.CanStart(awakened)) return false;
            if (awakened && second?.TryStart(gap, ready) == true)
            {
                Strike = second.Strike;
                opened = true;
                linkChecked = false;
                return true;
            }
            branch = opened ? phase?.Opening(gap) : null;
            if (!ready && branch == null) return false;
            Strike = branch?.Strike ?? BossStrike.Sweep;
            opened = true;
            linkChecked = false;
            return true;
        }

        internal void StartCounter(BossStrikeConfig strike)
        {
            counter = strike;
            Strike = BossStrike.Counter;
        }

        internal bool LinkDue(float elapsed) => !linkChecked && (Strike switch
        {
            BossStrike.Sweep => elapsed >= config.Sweep.Timing.ActiveEnd + config.LinkDelay,
            BossStrike.ReturnCut => ReturnDelay > 0 && elapsed >= config.ReturnCut.Timing.ActiveEnd + ReturnDelay,
            _ => second?.LinkDue(elapsed) == true
        });

        internal bool TryLink(Vector3 forward, Vector3 offset, bool visible)
        {
            linkChecked = true;
            if (second?.Attack != null)
            {
                if (!second.TryLink(forward, offset, visible)) return false;
                Strike = second.Strike;
                linkChecked = false;
                return true;
            }
            if (Strike == BossStrike.ReturnCut)
            {
                // 困难模式正面距离合法时可再接一次横断、回锋，第二次回锋后强制收招。
                if (tactics?.Profile.FirstChain == 4 && visible && offset.magnitude > branches.Close
                    && offset.magnitude <= config.LinkRange && Vector3.Dot(forward, offset.normalized) >= config.LinkDot)
                {
                    extraPair = true;
                    linkChecked = false;
                    Strike = BossStrike.Sweep;
                    return true;
                }
                branch = visible ? phase.FollowUp(forward, offset) : null;
                if (branch == null) return false;
                FromReturn = true;
                Strike = branch.Strike;
                return true;
            }
            var flat = Vector3.ProjectOnPlane(offset, Vector3.up);
            if (!visible || offset.sqrMagnitude > config.LinkRange * config.LinkRange
                || flat.sqrMagnitude < 0.0001f || Vector3.Dot(forward, flat.normalized) + 0.000001f < config.LinkDot)
                return false;

            Strike = BossStrike.ReturnCut;
            linkChecked = false;
            return true;
        }

        internal void End()
        {
            extraPair = false;
            second?.End();
            Strike = BossStrike.None;
            FromReturn = false;
            branch = null;
        }
    }
}
