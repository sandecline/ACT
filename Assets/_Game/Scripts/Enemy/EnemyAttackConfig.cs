using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using UnityARPG.Combat;
using UnityEngine;
using static UnityARPG.Combat.CombatConfigJson;

namespace UnityARPG.Enemy
{
    internal sealed class EnemyAttackConfig
    {
        public float? DetectionRange { get; }
        public float? AttackInterval { get; }
        internal float BladeExtension { get; }
        internal float StopGap { get; }
        public int WindupResistance { get; }
        public float StunDuration { get; }
        public bool CanIaiCounter { get; }
        public PostureConfig Posture { get; }
        public ExecutionConfig Execution { get; }
        public BossTacticsConfig Tactics { get; }
        public BossPhaseConfig Phase { get; }
        public BossApproachConfig Approach { get; }
        public BossComboConfig Combo { get; }
        public BossDefenseConfig Defense { get; }
        public BossBranchesConfig Branches { get; }
        public AttackOverrides Attack { get; }
        public Vector3? HitCenter { get; }
        public Vector3? HitHalfExtents { get; }

        // 初次读档失败且没有可回退的快照时，仍能按内置参数完成两阶段挑战。
        internal static EnemyAttackConfig BossDefaults() => new(new JObject
        {
            ["bossCombo"] = new JObject { ["enabled"] = true },
            ["bossBranches"] = new JObject { ["enabled"] = true },
            ["bossDefense"] = new JObject { ["enabled"] = true },
            ["bossPhase"] = new JObject { ["enabled"] = true }
        });

        public EnemyAttackConfig(JObject fields)
        {
            CheckFields(fields, "schemaVersion", "revision", "detectionRange", "attackInterval", "damage", "windup",
                "active", "recovery", "bladeExtension", "stopGap", "stepDistance", "hitCenter", "hitHalfExtents", "impactLevel", "activeResistance",
                "windupResistance", "stunDuration", "posture", "canIaiCounter", "bossApproach", "bossCombo", "bossDefense", "bossBranches", "execution", "bossPhase", "bossTactics");
            var counter = fields["canIaiCounter"];
            if (counter != null && counter.Type is not (JTokenType.Boolean or JTokenType.Null))
                throw new JsonException("canIaiCounter 应为布尔值或 null。");
            CanIaiCounter = (bool?)counter ?? true;
            WindupResistance = AttackImpact.ReadLevel(fields["windupResistance"], 1);
            StunDuration = ReadSeconds(fields["stunDuration"], 0.01f) ?? 0.3f;
            Posture = new PostureConfig(fields["posture"]);
            Execution = new ExecutionConfig(fields["execution"]);
            Phase = new BossPhaseConfig(fields["bossPhase"]);
            if (fields["bossTactics"] is { Type: not JTokenType.Null } tactics)
                Tactics = new BossTacticsConfig(tactics, Phase, Posture);
            DetectionRange = ReadNumber(fields["detectionRange"], 0.1f, Mathf.Sqrt(float.MaxValue));
            BladeExtension = ReadNumber(fields["bladeExtension"], 0, 0.6f) ?? 0;
            StopGap = ReadNumber(fields["stopGap"], 0, 2.5f) ?? 1.4f;
            Approach = new BossApproachConfig(fields["bossApproach"]);
            Combo = new BossComboConfig(fields["bossCombo"]);
            Defense = new BossDefenseConfig(fields["bossDefense"]);
            Branches = new BossBranchesConfig(fields["bossBranches"], Combo.ReturnCut.Timing.Recovery);
            if (Approach.Enabled && DetectionRange.HasValue && Approach.ResumeDistance > DetectionRange.Value)
                throw new JsonException("bossApproach 再接近距离不能超过出刀范围 detectionRange。");
            AttackInterval = ReadSeconds(fields["attackInterval"]);
            Attack = AttackOverrides.Read(fields, "原地敌人");
            HitCenter = ReadVector(fields["hitCenter"], -float.MaxValue);
            HitHalfExtents = ReadVector(fields["hitHalfExtents"], 0.01f);
        }

        // 判定盒的每个向量整体覆盖，避免漏写轴时意外改变形状。
        internal static Vector3? ReadVector(JToken token, float min)
        {
            if (token == null || token.Type == JTokenType.Null)
                return null;
            if (token is not JObject axes)
                throw new JsonException($"{token.Path} 应为包含 x、y、z 的对象。");
            CheckFields(axes, "x", "y", "z");
            float Axis(string name) => ReadNumber(axes[name], min)
                ?? throw new JsonException($"{token.Path}.{name} 缺少数值。");
            return new Vector3(Axis("x"), Axis("y"), Axis("z"));
        }
    }
}
