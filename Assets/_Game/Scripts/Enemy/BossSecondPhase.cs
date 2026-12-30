using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using UnityEngine;
using static UnityARPG.Combat.CombatConfigJson;

namespace UnityARPG.Enemy
{
    internal sealed class BossSecondConfig
    {
        internal readonly BossBranch Frenzy, Rift, Moon, Meteor;
        internal readonly BossStrikeConfig Finisher, Burst;
        internal readonly float Link, Range;
        internal readonly int Chain;

        internal BossSecondConfig(JToken token)
        {
            var f = BossBranchesConfig.ReadObject(token);
            CheckFields(f, "chain", "link", "range", "frenzy", "finisher", "rift", "burst", "bloodMoon", "meteor");
            Chain = BossBranchesConfig.Integer(f["chain"], 5, 2, 6);
            Link = ReadSeconds(f["link"], 0.01f) ?? 0.09f;
            Range = ReadNumber(f["range"], 2, 12) ?? 6.4f;
            Frenzy = new BossBranch(f["frenzy"], BossStrike.Frenzy, 3, 7, 0.36f, 0.1f, 0.65f, 8, 0.96f, 0.92f, 0.85f);
            Finisher = new BossStrikeConfig(f["finisher"], 0.52f, 0.14f, 1.15f, 18,
                new Vector3(0, 1, 1), new Vector3(0.67f, 0.85f, 1));
            Rift = new BossBranch(f["rift"], BossStrike.Rift, 2, 6, 0.83f, 0.13f, 0.75f, 16, 1, 0.55f, 0.94f);
            Burst = new BossStrikeConfig(f["burst"], 0.64f, 0.16f, 1.1f, 19,
                new Vector3(0, 0.6f, 1.55f), new Vector3(1.55f, 0.65f, 1.55f));
            Moon = new BossBranch(f["bloodMoon"], BossStrike.BloodMoon, 3, 5, 0.86f, 0.64f, 0.8f, 16, 0.54f, 1.36f, 0.32f);
            Meteor = new BossBranch(f["meteor"], BossStrike.Meteor, 2, 12, 1.42f, 0.18f, 1.55f, 30, 0, 2.05f, 2.05f);
            if (Link >= Frenzy.Attack.Timing.Recovery || Link >= Rift.Attack.Timing.Recovery)
                throw new JsonException("二阶段接续点不得晚于收招结束。");
        }
    }

    // 只在起手与接续点查询。四个独立冷却属于本局，配置始终只读。
    internal sealed class BossSecondPhase
    {
        private readonly BossSecondConfig config;
        private readonly BossBranchesConfig ranges;
        private readonly BossTactics tactics;
        private readonly double[] readyAt = new double[4];
        private System.Random random;
        private int count;

        internal BossStrike Strike { get; private set; }
        internal BossStrikeConfig Attack => Strike switch
        {
            BossStrike.Frenzy or BossStrike.FrenzyReturn => config.Frenzy.Attack,
            BossStrike.FrenzyFinish => config.Finisher,
            BossStrike.Rift => config.Rift.Attack,
            BossStrike.Burst => config.Burst,
            BossStrike.BloodMoon => config.Moon.Attack,
            BossStrike.Meteor => config.Meteor.Attack,
            _ => null
        };

        internal BossSecondPhase(BossSecondConfig settings, BossBranchesConfig branches, BossTactics tactics)
        {
            config = settings;
            ranges = branches;
            this.tactics = tactics;
            Reset();
        }

        internal void Reset()
        {
            System.Array.Clear(readyAt, 0, readyAt.Length);
            random = new System.Random(ranges.Seed);
            End();
        }

        internal bool TryStart(float distance, bool ready)
        {
            if (distance > ranges.Far || distance <= ranges.Close) return false;
            var near = distance <= ranges.Near;
            if (near && !ready) return false;
            var first = near ? config.Frenzy : config.Moon;
            var second = near ? config.Rift : config.Meteor;
            var slot = near ? 0 : 2;
            var a = Time.timeAsDouble >= readyAt[slot] ? first.Weight * (tactics?.Bias(first.Strike) ?? 1) : 0;
            var b = Time.timeAsDouble >= readyAt[slot + 1] ? second.Weight * (tactics?.Bias(second.Strike) ?? 1) : 0;
            if (a + b <= 0) return false;
            var chooseFirst = random.NextDouble() * (a + b) < a;
            var selected = chooseFirst ? first : second;
            readyAt[slot + (chooseFirst ? 0 : 1)] = Time.timeAsDouble + selected.Cooldown;
            StartSequence(selected.Strike);
            return true;
        }

        internal void StartSequence(BossStrike opening)
        {
            Strike = opening;
            count = 1;
        }

        internal bool LinkDue(float elapsed) =>
            Strike is BossStrike.Frenzy or BossStrike.FrenzyReturn or BossStrike.Rift
            && elapsed >= Attack.Timing.ActiveEnd + config.Link;

        internal bool TryLink(Vector3 forward, Vector3 offset, bool visible)
        {
            // 裂地后的爆发锁在劈落点，不跟随玩家，不因玩家脱离提前消失。
            if (Strike == BossStrike.Rift)
            {
                Strike = BossStrike.Burst;
                return true;
            }
            offset.y = 0;
            if (!visible || offset.magnitude > ranges.Near || Vector3.Dot(forward, offset.normalized) < ranges.FrontDot)
                return false;
            count++;
            Strike = count == (tactics?.Profile.SecondChain ?? config.Chain) ? BossStrike.FrenzyFinish
                : count % 2 == 0 ? BossStrike.FrenzyReturn : BossStrike.Frenzy;
            return true;
        }

        internal void End() => Strike = BossStrike.None;
    }
}
