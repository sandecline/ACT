using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using UnityARPG.Combat;
using UnityEngine;
using static UnityARPG.Combat.CombatConfigJson;

namespace UnityARPG.Enemy
{
    internal sealed class BossStrikeConfig
    {
        internal AttackTiming Timing { get; }
        internal float Damage { get; }
        internal Vector3 HitCenter { get; }
        internal Vector3 HitHalfExtents { get; }
        internal float StepDistance { get; }

        internal BossStrikeConfig(JToken token, bool returning, float? defaultWindup = null)
            : this(token, defaultWindup ?? (returning ? 0.32f : 0.55f), returning ? 0.14f : 0.12f,
                returning ? 0.75f : 0.58f, returning ? 12 : 10, new Vector3(0, 1, 0.95f),
                returning ? new Vector3(0.9f, 0.72f, 0.8f) : new Vector3(1.05f, 0.55f, 0.8f)) { }

        internal BossStrikeConfig(JToken token, float windup, float active, float recovery, float damage,
            Vector3 center, Vector3 halfExtents)
        {
            if (token != null && token.Type is not (JTokenType.Null or JTokenType.Object))
                throw new JsonException($"{token.Path} 应为对象或 null。");
            var fields = token as JObject ?? new JObject();
            CheckFields(fields, "damage", "windup", "active", "recovery", "stepDistance", "hitCenter", "hitHalfExtents");
            windup = ReadSeconds(fields["windup"], 0.01f) ?? windup;
            active = ReadSeconds(fields["active"], 0.01f) ?? active;
            recovery = ReadSeconds(fields["recovery"], 0.01f) ?? recovery;
            Timing = new AttackTiming(windup, active, recovery, false, 1);
            if (Timing.Duration + 0.01f == Timing.Duration)
                throw new JsonException($"{token?.Path ?? "bossCombo"} 单段总时长超出计时精度。");
            Damage = ReadNumber(fields["damage"], 0) ?? damage;
            StepDistance = ReadNumber(fields["stepDistance"], 0, 1.5f) ?? 0;
            HitCenter = EnemyAttackConfig.ReadVector(fields["hitCenter"], -float.MaxValue) ?? center;
            HitHalfExtents = EnemyAttackConfig.ReadVector(fields["hitHalfExtents"], 0.01f) ?? halfExtents;
        }
    }

    internal sealed class BossComboConfig
    {
        internal bool Enabled { get; }
        internal BossStrikeConfig Sweep { get; }
        internal BossStrikeConfig ReturnCut { get; }
        internal float LinkDelay { get; }
        internal float LinkRange { get; }
        internal float LinkDot { get; }

        internal BossComboConfig(JToken token)
        {
            if (token != null && token.Type is not (JTokenType.Null or JTokenType.Object))
                throw new JsonException("bossCombo 应为对象或 null。");
            var fields = token as JObject ?? new JObject();
            CheckFields(fields, "enabled", "sweep", "returnCut", "linkDelay", "linkRange", "linkHalfAngle");
            var enabled = fields["enabled"];
            if (enabled != null && enabled.Type is not (JTokenType.Boolean or JTokenType.Null))
                throw new JsonException("bossCombo.enabled 应为布尔值或 null。");
            // 旧配置没有此开关，继续保留接近后单击。
            Enabled = (bool?)enabled ?? false;
            Sweep = new BossStrikeConfig(fields["sweep"], false);
            ReturnCut = new BossStrikeConfig(fields["returnCut"], true);
            LinkDelay = ReadSeconds(fields["linkDelay"]) ?? 0.12f;
            LinkRange = ReadNumber(fields["linkRange"], 0.1f, 100) ?? 2.05f;
            var angle = ReadNumber(fields["linkHalfAngle"], 0, 90) ?? 35;
            LinkDot = Mathf.Cos(angle * Mathf.Deg2Rad);
            if (LinkDelay >= Sweep.Timing.Recovery)
                throw new JsonException("bossCombo.linkDelay 必须小于横断的收招时长。");
        }
    }
}
