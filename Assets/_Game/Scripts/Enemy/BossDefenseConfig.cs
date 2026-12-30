using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using UnityEngine;
using static UnityARPG.Combat.CombatConfigJson;

namespace UnityARPG.Enemy
{
    internal sealed class BossDefenseConfig
    {
        internal bool Enabled { get; }
        internal float Range { get; }
        internal float GuardDot { get; }
        internal float Raise { get; }
        internal float Hold { get; }
        internal float Recoil { get; }
        internal float CounterRange { get; }
        internal float CounterDot { get; }
        internal BossStrikeConfig Counter { get; }
        internal float RetreatDistance { get; }
        internal float RetreatTime { get; }
        internal float Settle { get; }

        internal BossDefenseConfig(JToken token)
        {
            if (token != null && token.Type is not (JTokenType.Null or JTokenType.Object))
                throw new JsonException("bossDefense 应为对象或 null。");
            var fields = token as JObject ?? new JObject();
            CheckFields(fields, "enabled", "range", "guardHalfAngle", "raise", "hold", "recoil",
                "counterRange", "counterHalfAngle", "counter", "retreatDistance", "retreatTime", "settle");
            var enabled = fields["enabled"];
            if (enabled != null && enabled.Type is not (JTokenType.Boolean or JTokenType.Null))
                throw new JsonException("bossDefense.enabled 应为布尔值或 null。");
            Enabled = (bool?)enabled ?? false;
            Range = ReadNumber(fields["range"], 0.1f, 100) ?? 2.2f;
            var guardAngle = ReadNumber(fields["guardHalfAngle"], 0, 90) ?? 60;
            var counterAngle = ReadNumber(fields["counterHalfAngle"], 0, 90) ?? 35;
            if (counterAngle > guardAngle)
                throw new JsonException("bossDefense 反击半角不能超过格挡半角。");
            GuardDot = Mathf.Cos(guardAngle * Mathf.Deg2Rad);
            CounterDot = Mathf.Cos(counterAngle * Mathf.Deg2Rad);
            Raise = ReadSeconds(fields["raise"], 0.01f) ?? 0.18f;
            Hold = ReadSeconds(fields["hold"], 0.01f) ?? 0.7f;
            Recoil = ReadSeconds(fields["recoil"], 0.01f) ?? 0.18f;
            CounterRange = ReadNumber(fields["counterRange"], 0.1f, 100) ?? 2.05f;
            Counter = new BossStrikeConfig(fields["counter"], true, 0.42f);
            RetreatDistance = ReadNumber(fields["retreatDistance"], 0.01f, 10) ?? 0.9f;
            RetreatTime = ReadSeconds(fields["retreatTime"], 0.01f) ?? 0.3f;
            Settle = ReadSeconds(fields["settle"], 0.01f) ?? 0.25f;
        }
    }
}
