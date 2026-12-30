using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using UnityEngine;
using static UnityARPG.Combat.CombatConfigJson;

namespace UnityARPG.Enemy
{
    internal sealed class BossBranch
    {
        internal BossStrike Strike { get; }
        internal BossStrikeConfig Attack { get; }
        internal float Weight { get; }
        internal float Cooldown { get; }

        internal BossBranch(JToken token, BossStrike strike, float weight, float cooldown, float windup,
            float active, float recovery, float damage, float centerZ, float halfWidth, float halfDepth)
        {
            Strike = strike;
            var fields = BossBranchesConfig.ReadObject(token);
            CheckFields(fields, "weight", "cooldown", "attack");
            Weight = ReadNumber(fields["weight"], 0, 1000) ?? weight;
            Cooldown = ReadSeconds(fields["cooldown"]) ?? cooldown;
            Attack = new BossStrikeConfig(fields["attack"], windup, active, recovery, damage,
                new Vector3(0, 1, centerZ), new Vector3(halfWidth, 0.85f, halfDepth));
        }
    }

    internal sealed class BossBranchesConfig
    {
        internal bool Enabled { get; }
        internal int Seed { get; }
        internal int MaxChain { get; }
        internal float LinkDelay { get; }
        internal float StopWeight { get; }
        internal float RepeatScale { get; }
        internal float FrontDot { get; }
        internal float Close { get; }
        internal float Near { get; }
        internal float Mid { get; }
        internal float Far { get; }
        internal float LandingGap { get; }
        internal float JumpHeight { get; }
        internal float ShoulderStep { get; }
        internal float PushDistance { get; }
        internal BossBranch Cleave { get; }
        internal BossBranch Delayed { get; }
        internal BossBranch Spin { get; }
        internal BossBranch Thrust { get; }
        internal BossBranch Shoulder { get; }
        internal BossBranch Leap { get; }
        internal BossBranch Grab { get; }
        internal BossGrabConfig GrabMotion { get; }

        internal BossBranchesConfig(JToken token, float returnRecovery)
        {
            var fields = ReadObject(token);
            CheckFields(fields, "enabled", "seed", "maxChain", "linkDelay", "stopWeight", "repeatScale",
                "frontHalfAngle", "close", "near", "mid", "far", "landingGap", "jumpHeight", "shoulderStep",
                "pushDistance", "cleave", "delayed", "spin", "thrust", "shoulder", "leap", "grab", "grabMotion");
            var enabled = fields["enabled"];
            if (enabled != null && enabled.Type is not (JTokenType.Boolean or JTokenType.Null))
                throw new JsonException("bossBranches.enabled 应为布尔值或 null。");
            Enabled = (bool?)enabled ?? false;
            Seed = Integer(fields["seed"], 76, 0, int.MaxValue);
            MaxChain = Integer(fields["maxChain"], 3, 2, 3);
            LinkDelay = ReadSeconds(fields["linkDelay"], 0.01f) ?? 0.16f;
            // 旧文件缺整段时不对回锋的自定义短收招追加限制。显式填写的时刻始终校验。
            if ((Enabled && MaxChain == 3 || fields["linkDelay"] is { Type: not JTokenType.Null })
                && LinkDelay >= returnRecovery)
                throw new JsonException("bossBranches.linkDelay 必须小于回锋收招时长。");
            StopWeight = ReadNumber(fields["stopWeight"], 0, 1000) ?? 1;
            RepeatScale = ReadNumber(fields["repeatScale"], 0, 1) ?? 0.25f;
            FrontDot = Mathf.Cos((ReadNumber(fields["frontHalfAngle"], 1, 89) ?? 32) * Mathf.Deg2Rad);
            Close = ReadNumber(fields["close"], 0.1f, 3) ?? 1.3f;
            Near = ReadNumber(fields["near"], 0.1f, 5) ?? 2.2f;
            Mid = ReadNumber(fields["mid"], 0.1f, 8) ?? 4.1f;
            Far = ReadNumber(fields["far"], 0.1f, 10) ?? 5.8f;
            LandingGap = ReadNumber(fields["landingGap"], 0.5f, 3) ?? 1.45f;
            if (!(Close < Near && Near < Mid && Mid < Far && LandingGap < Near))
                throw new JsonException("bossBranches 需要 close < near < mid < far，且 landingGap < near。");
            JumpHeight = ReadNumber(fields["jumpHeight"], 0.1f, 1.5f) ?? 0.85f;
            ShoulderStep = ReadNumber(fields["shoulderStep"], 0, 1) ?? 0.28f;
            PushDistance = ReadNumber(fields["pushDistance"], 0, 3) ?? 0.8f;
            Cleave = new BossBranch(fields["cleave"], BossStrike.Cleave, 1, 0, 0.56f, 0.14f, 0.9f, 18, 1, 0.55f, 0.9f);
            Delayed = new BossBranch(fields["delayed"], BossStrike.DelayedCleave, 1, 0, 1.05f, 0.16f, 1.1f, 24, 1, 0.6f, 0.95f);
            Spin = new BossBranch(fields["spin"], BossStrike.Spin, 3, 2, 0.6f, 0.22f, 0.95f, 15, 0, 1.9f, 1.9f);
            Thrust = new BossBranch(fields["thrust"], BossStrike.Thrust, 3, 3, 0.7f, 0.16f, 0.95f, 16, 1, 0.4f, 0.85f);
            Shoulder = new BossBranch(fields["shoulder"], BossStrike.Shoulder, 3, 4, 0.46f, 0.12f, 0.8f, 9, 0.6f, 0.6f, 0.58f);
            Leap = new BossBranch(fields["leap"], BossStrike.Leap, 3, 8, 1.15f, 0.18f, 1.35f, 26, 0.95f, 0.8f, 1);
            // 老配置不自动加入投技，保留既有贴身选招与随机序列。
            Grab = new BossBranch(fields["grab"], BossStrike.Grab, fields["grab"] is JObject ? 2 : 0,
                10, 0.85f, 0.14f, 1.2f, 28, 0.62f, 0.48f, 0.52f);
            GrabMotion = new BossGrabConfig(fields["grabMotion"]);
        }

        internal static JObject ReadObject(JToken token)
        {
            if (token != null && token.Type is not (JTokenType.Null or JTokenType.Object))
                throw new JsonException($"{token.Path} 应为对象或 null。");
            return token as JObject ?? new JObject();
        }

        internal static int Integer(JToken token, int fallback, int min, int max)
        {
            if (token == null || token.Type == JTokenType.Null) return fallback;
            if (token.Type != JTokenType.Integer || !int.TryParse(token.ToString(), out var number)
                || number < min || number > max)
                throw new JsonException($"{token.Path} 需要 {min} 到 {max} 之间的整数。");
            return number;
        }
    }
}
