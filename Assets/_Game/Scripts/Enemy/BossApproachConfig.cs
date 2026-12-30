using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using static UnityARPG.Combat.CombatConfigJson;

namespace UnityARPG.Enemy
{
    internal sealed class BossApproachConfig
    {
        public bool Enabled { get; }
        public float AlertRadius { get; }
        public float Speed { get; }
        public float TurnSpeed { get; }
        public float StopDistance { get; }
        public float ResumeDistance { get; }

        public BossApproachConfig(JToken token)
        {
            if (token != null && token.Type is not (JTokenType.Null or JTokenType.Object))
                throw new JsonException("bossApproach 应为对象或 null。");
            var fields = token as JObject ?? new JObject();
            CheckFields(fields, "enabled", "alertRadius", "speed", "turnSpeed", "stopDistance", "resumeDistance");
            var enabled = fields["enabled"];
            if (enabled != null && enabled.Type is not (JTokenType.Boolean or JTokenType.Null))
                throw new JsonException("bossApproach.enabled 应为布尔值或 null。");
            Enabled = (bool?)enabled ?? false;
            AlertRadius = ReadNumber(fields["alertRadius"], 0.1f, 1000) ?? 7;
            Speed = ReadNumber(fields["speed"], 0.01f, 100) ?? 2.4f;
            TurnSpeed = ReadNumber(fields["turnSpeed"], 1, 3600) ?? 270;
            StopDistance = ReadNumber(fields["stopDistance"], 0.75f) ?? 1.65f;
            ResumeDistance = ReadNumber(fields["resumeDistance"], 0.75f) ?? 1.9f;
            if (StopDistance >= ResumeDistance || ResumeDistance >= AlertRadius)
                throw new JsonException("bossApproach 需要满足停步距离 < 再接近距离 < 警戒半径。");
        }
    }
}
