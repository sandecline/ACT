using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using static UnityARPG.Combat.CombatConfigJson;

namespace UnityARPG.Combat
{
    internal readonly struct AttackImpact
    {
        public readonly int Level;
        public readonly int ActiveResistance;
        public readonly float PostureDamage;

        public AttackImpact(int level, int activeResistance, float postureDamage)
        {
            Level = level;
            ActiveResistance = activeResistance;
            PostureDamage = postureDamage;
        }

        public static AttackImpact Defaults(string key) => key switch
        {
            "light1" => new(1, 0, 5),
            "light2" => new(1, 0, 6),
            "light3" => new(2, 0, 10),
            "light4" => new(3, 1, 22),
            "heavy" => new(2, 0, 12),
            "chargedHeavy" => new(3, 1, 20),
            "pursuit" => new(2, 0, 12),
            "breaker" => new(3, 1, 40),
            "drawSlash" => new(2, 0, 12),
            _ => new(1, 1, 0)
        };

        public static AttackImpact Read(JObject fields, string key)
        {
            var defaults = Defaults(key);
            return new AttackImpact(ReadLevel(fields["impactLevel"], defaults.Level),
                ReadLevel(fields["activeResistance"], defaults.ActiveResistance),
                ReadNumber(fields["postureDamage"], 0) ?? defaults.PostureDamage);
        }

        internal static int ReadLevel(JToken value, int fallback)
        {
            if (value == null || value.Type == JTokenType.Null) return fallback;
            if (value.Type != JTokenType.Integer || !int.TryParse(value.ToString(), out var level) || level < 0)
                throw new JsonException($"{value.Path} 应为非负整数等级。");
            return level;
        }
    }
}
