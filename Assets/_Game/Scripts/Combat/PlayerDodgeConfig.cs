using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using static UnityARPG.Combat.CombatConfigJson;

namespace UnityARPG.Combat
{
    internal sealed class PlayerDodgeConfig
    {
        public const float DefaultMoveDuration = 0.3f;
        public const float DefaultStart = 0.05f;
        public const float DefaultEnd = 0.25f;
        public const float DefaultInputBuffer = 0.12f;
        public float InputBuffer { get; }
        public float? Distance { get; }
        public float? MoveDuration { get; }
        public float? RecoveryDuration { get; }
        public float? Cooldown { get; }
        public float? InvulnerabilityStart { get; }
        public float? InvulnerabilityEnd { get; }
        public float? ComboContinuationWindow { get; }
        public float? DodgeContinuationWindow { get; }

        public PlayerDodgeConfig(JObject fields, float moveDuration, float start, float end)
        {
            CheckFields(fields, "schemaVersion", "revision", "distance", "moveDuration", "recoveryDuration", "cooldown",
                "invulnerabilityStart", "invulnerabilityEnd", "comboContinuationWindow", "dodgeContinuationWindow",
                "inputBufferDuration");
            InputBuffer = ReadSeconds(fields["inputBufferDuration"]) ?? DefaultInputBuffer;
            Distance = ReadNumber(fields["distance"], 0.01f);
            MoveDuration = ReadSeconds(fields["moveDuration"], 0.01f);
            RecoveryDuration = ReadSeconds(fields["recoveryDuration"]);
            Cooldown = ReadSeconds(fields["cooldown"]);
            InvulnerabilityStart = ReadSeconds(fields["invulnerabilityStart"]);
            InvulnerabilityEnd = ReadSeconds(fields["invulnerabilityEnd"]);
            ComboContinuationWindow = ReadSeconds(fields["comboContinuationWindow"]);
            DodgeContinuationWindow = ReadSeconds(fields["dodgeContinuationWindow"]);

            // 部分覆盖也要与当前角色的默认免伤窗口一起验证。
            var duration = MoveDuration ?? moveDuration;
            var finish = InvulnerabilityEnd ?? end;
            if ((InvulnerabilityStart ?? start) > finish || finish > duration)
                throw new JsonException("须满足 invulnerabilityStart ≤ invulnerabilityEnd ≤ moveDuration。");
            if (!float.IsFinite((Distance ?? 0) / duration))
                throw new JsonException("distance 与 moveDuration 产生的速度超出有效范围。");
        }
    }
}
