using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using UnityARPG.Combat;
using UnityEngine;
using static UnityARPG.Combat.CombatConfigJson;

namespace UnityARPG.Enemy
{
    public enum BossDifficulty { Easy, Normal, Hard }

    internal sealed class BossDifficultyProfile
    {
        internal readonly float Health, Posture, Damage, FirstChance, SecondChance, ChaseChance;
        internal readonly int FirstChain, SecondChain;

        internal BossDifficultyProfile(JToken token, float health, float posture, float damage, float first,
            float second, float chase, int firstChain, int secondChain)
        {
            var f = BossBranchesConfig.ReadObject(token);
            CheckFields(f, "health", "posture", "damage", "firstChance", "secondChance", "chaseChance", "firstChain", "secondChain");
            Health = ReadNumber(f["health"], 1, 1000000) ?? health;
            Posture = ReadNumber(f["posture"], 1, 1000000) ?? posture;
            Damage = ReadNumber(f["damage"], 0.1f, 5) ?? damage;
            FirstChance = ReadNumber(f["firstChance"], 0, 1) ?? first;
            SecondChance = ReadNumber(f["secondChance"], 0, 1) ?? second;
            ChaseChance = ReadNumber(f["chaseChance"], 0, 1) ?? chase;
            FirstChain = BossBranchesConfig.Integer(f["firstChain"], firstChain, 2, 4);
            SecondChain = BossBranchesConfig.Integer(f["secondChain"], secondChain, 2, 6);
        }
    }

    internal sealed class BossTacticsConfig
    {
        internal readonly BossDifficulty Mode;
        internal readonly BossDifficultyProfile Easy, Normal, Hard;
        internal readonly float Memory, MaxBias, Reaction, ThinkTime;

        internal BossTacticsConfig(JToken token, BossPhaseConfig phase, PostureConfig posture)
        {
            var f = BossBranchesConfig.ReadObject(token);
            CheckFields(f, "mode", "memory", "maxBias", "reaction", "thinkTime", "easy", "normal", "hard");
            if (f["mode"] is { Type: not JTokenType.String })
                throw new JsonException("bossTactics.mode 必须是字符串。");
            Mode = ((string)f["mode"] ?? "normal") switch
            {
                "easy" => BossDifficulty.Easy,
                "normal" => BossDifficulty.Normal,
                "hard" => BossDifficulty.Hard,
                _ => throw new JsonException("bossTactics.mode 只接受 easy、normal 或 hard。")
            };
            Memory = ReadNumber(f["memory"], 0.1f, 60) ?? 8;
            MaxBias = ReadNumber(f["maxBias"], 1, 1.5f) ?? 1.5f;
            Reaction = ReadNumber(f["reaction"], 0.1f, 3) ?? 0.32f;
            ThinkTime = ReadNumber(f["thinkTime"], 0.05f, 3) ?? 0.32f;
            Easy = new BossDifficultyProfile(f["easy"], 1800, 180, 0.7f, 0.5f, 0.65f, 0.3f, 3, 4);
            Normal = new BossDifficultyProfile(f["normal"], phase.Maximum, posture.Maximum, 1, 0.65f, 0.8f, 0.6f, 3, phase.Moves.Chain);
            Hard = new BossDifficultyProfile(f["hard"], 3200, 300, 1.25f, 0.75f, 0.9f, 0.8f, 4, 6);
        }
    }

    // 只采集视野内已经发生的动作和位置变化，不访问输入、玩家资源或缓存请求。
    public sealed class BossTactics
    {
        private readonly BossTacticsConfig config;
        private readonly PlayerAttackController player;
        private readonly int seed;
        private System.Random random;
        private double guard, parry, retreat, flank, close, sheath, drinking, nextDecision;
        private int parries;
        private Vector3 lastPosition;
        private bool tracked, considered, opened;
        public BossDifficulty Difficulty { get; }
        public bool Pursuing { get; private set; }
        internal BossDifficultyProfile Profile { get; }
        internal bool LowPosture { get; private set; }

        internal BossTactics(BossTacticsConfig settings, PlayerAttackController attacks, int randomSeed,
            BossDifficulty? difficulty = null)
        {
            config = settings;
            Difficulty = difficulty ?? settings.Mode;
            Profile = Difficulty == BossDifficulty.Easy ? settings.Easy :
                Difficulty == BossDifficulty.Hard ? settings.Hard : settings.Normal;
            player = attacks;
            seed = randomSeed;
            Reset();
        }

        internal void Reset()
        {
            random = new System.Random(seed);
            guard = parry = retreat = flank = close = sheath = drinking = double.NegativeInfinity;
            tracked = considered = opened = Pursuing = LowPosture = false;
            parries = player.Defense.SuccessfulParries;
            nextDecision = 0;
        }

        internal void Observe(Transform actor, bool visible, EnemyPosture posture)
        {
            LowPosture = posture.Current < posture.Maximum * 0.25f;
            var position = player.transform.position;
            var offset = Vector3.ProjectOnPlane(position - actor.position, Vector3.up);
            visible &= Vector3.Dot(actor.forward, offset) >= 0;
            var now = Time.timeAsDouble;
            if (visible)
            {
                if (player.Defense.IsGuarding) guard = now;
                if (player.Defense.SuccessfulParries > parries) parry = now;
                if (player.Stance.Active) sheath = now;
                if (player.IsAttacking && offset.sqrMagnitude < 2.25f) close = now;
                if (tracked)
                {
                    var delta = position - lastPosition;
                    if (Vector3.Dot(delta, offset.normalized) > Time.deltaTime) retreat = now;
                    if (Mathf.Abs(Vector3.Dot(delta, actor.right)) > Time.deltaTime) flank = now;
                }
            }
            if (!visible || !player.Healing.Active)
            {
                drinking = double.NegativeInfinity;
                considered = Pursuing = false;
            }
            else if (double.IsNegativeInfinity(drinking)) drinking = now;
            else if (!considered && now - drinking >= config.Reaction)
            {
                considered = true;
                Pursuing = random.NextDouble() < Profile.ChaseChance;
            }
            tracked = visible;
            lastPosition = position;
            parries = player.Defense.SuccessfulParries;
        }

        private float Recent(double observation) =>
            Mathf.Clamp01(1 - (float)(Time.timeAsDouble - observation) / config.Memory);

        public float Bias(BossStrike strike)
        {
            var strength = strike switch
            {
                BossStrike.Grab or BossStrike.Rift => Recent(guard),
                BossStrike.DelayedCleave => Mathf.Max(Recent(parry), 0.4f * Recent(sheath)),
                BossStrike.Thrust or BossStrike.Leap or BossStrike.BloodMoon => Pursuing ? 1 : Recent(retreat),
                BossStrike.Spin or BossStrike.Meteor => Recent(flank),
                BossStrike.Shoulder or BossStrike.Frenzy => Recent(close),
                _ => 0
            };
            return 1 + (config.MaxBias - 1) * strength;
        }

        // 等待按决策间隔计时。追药可提前结束观察，但不绕过招式冷却或锁向。
        internal bool CanStart(bool second)
        {
            if (!opened)
            {
                opened = true;
                return true;
            }
            if (Pursuing) return true;
            if (Time.timeAsDouble < nextDecision) return false;
            var chance = second ? Profile.SecondChance : Profile.FirstChance;
            if (random.NextDouble() < chance * (LowPosture ? 0.8f : 1f)) return true;
            nextDecision = Time.timeAsDouble + config.ThinkTime;
            return false;
        }
    }
}
