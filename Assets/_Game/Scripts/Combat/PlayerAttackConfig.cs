using System;
using System.Collections.Generic;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using UnityEngine;
using static UnityARPG.Combat.CombatConfigJson;

namespace UnityARPG.Combat
{
    // 每次开局生成独立快照。未覆盖的值沿用该角色绑定的招式资产。
    public sealed class PlayerAttackConfig
    {
        private readonly AttackOverrides light1, light2, light3, light4, heavy, chargedHeavy;
        private readonly AttackOverrides pursuit, breaker, drawSlash;
        public float? FirstLightDamage => light1.Damage;
        public const int DefaultChordWindowMs = 70;
        public int ChordWindowMs { get; }
        public float BladeExtension { get; }
        public float StopGap { get; }
        internal string Description { get; }

        internal PlayerAttackConfig(AttackOverrides light1 = default, AttackOverrides light2 = default,
            AttackOverrides light3 = default, AttackOverrides light4 = default, AttackOverrides heavy = default,
            AttackOverrides chargedHeavy = default, AttackOverrides pursuit = default, AttackOverrides breaker = default,
            AttackOverrides drawSlash = default, int chordWindowMs = DefaultChordWindowMs,
            float bladeExtension = 0, float stopGap = 0)
        {
            this.light1 = light1;
            this.light2 = light2;
            this.light3 = light3;
            this.light4 = light4;
            this.heavy = heavy;
            this.chargedHeavy = chargedHeavy;
            this.pursuit = pursuit;
            this.breaker = breaker;
            this.drawSlash = drawSlash;
            ChordWindowMs = chordWindowMs;
            BladeExtension = bladeExtension;
            StopGap = stopGap;
            Description = $"chordWindowMs={chordWindowMs}, bladeExtension={bladeExtension}, stopGap={stopGap}, light1={light1}, light2={light2}, light3={light3}, "
                + $"light4={light4}, heavy={heavy}, chargedHeavy={chargedHeavy}, pursuit={pursuit}, breaker={breaker}, "
                + $"drawSlash={drawSlash}";
        }

        // 两种突刺的段号都是 -1，必须按最终出招类型区分。
        private AttackOverrides Select(AttackKind kind, int lightIndex) => kind switch
        {
            AttackKind.Light when lightIndex == 0 => light1,
            AttackKind.Light when lightIndex == 1 => light2,
            AttackKind.Light when lightIndex == 2 => light3,
            AttackKind.Light when lightIndex == 3 => light4,
            AttackKind.Heavy => heavy,
            AttackKind.ChargedHeavy => chargedHeavy,
            AttackKind.Pursuit => pursuit,
            AttackKind.Breaker => breaker,
            AttackKind.DrawSlash => drawSlash,
            _ => default
        };

        public float ResolveDamage(AttackKind kind, int lightIndex, AttackDefinition definition) =>
            Select(kind, lightIndex).Damage ?? definition.Damage;

        public float ResolveDamage(int lightIndex, AttackDefinition definition) =>
            ResolveDamage(AttackKind.Light, lightIndex, definition);

        public float ResolveTurnLimit(AttackKind kind, int lightIndex) =>
            Select(kind, lightIndex).TurnLimit ?? (kind == AttackKind.Light ? 35f : 20f);

        public float ResolveStep(AttackKind kind, int index) =>
            Select(kind, index).StepDistance ?? kind switch
            {
                AttackKind.Light => index switch { 0 => 0.25f, 1 => 0.2f, 2 => 0.4f, 3 => 0.5f, _ => 0 },
                AttackKind.Pursuit => 2.1f,
                AttackKind.Breaker => 0.35f,
                AttackKind.DrawSlash => 0.75f,
                _ => 0
            };

        // 保留近端边界，前伸和横向半宽独立调整，突刺不因刀变长而变成横扫。
        internal void ResolveVolume(AttackKind kind, int index, AttackDefinition asset,
            out Vector3 center, out Vector3 half)
        {
            var values = Select(kind, index);
            center = asset.HitCenter;
            half = asset.HitHalfExtents;
            var near = center.z - half.z;
            var far = values.Reach ?? (center.z + half.z + BladeExtension);
            half.z = Mathf.Max(0.01f, (far - near) * 0.5f);
            center.z = near + half.z;
            half.x = values.HalfWidth ?? half.x;
        }

        internal AttackImpact ResolveImpact(AttackKind kind, int index) =>
            Select(kind, index).Impact ?? AttackImpact.Defaults(kind switch
            {
                AttackKind.Heavy => "heavy",
                AttackKind.ChargedHeavy => "chargedHeavy",
                AttackKind.Pursuit => "pursuit",
                AttackKind.Breaker => "breaker",
                AttackKind.DrawSlash => "drawSlash",
                _ => index switch { 0 => "light1", 1 => "light2", 2 => "light3", _ => "light4" }
            });

        public AttackTiming ResolveTiming(AttackKind kind, int lightIndex, AttackDefinition definition) =>
            Select(kind, lightIndex).ResolveTiming(definition);
    }

    internal readonly struct AttackOverrides
    {
        public float? Damage { get; }
        public float? TurnLimit { get; }
        public float? StepDistance { get; }
        public float? Reach { get; }
        public float? HalfWidth { get; }
        public AttackImpact? Impact { get; }
        private readonly float? windup, active, recovery, cancelStart;
        private readonly bool? cancelEnabled;

        private AttackOverrides(float? damage, float? windup, float? active, float? recovery,
            bool? cancelEnabled, float? cancelStart, float? turnLimit, float? stepDistance, AttackImpact impact,
            float? reach, float? halfWidth)
        {
            Damage = damage;
            this.windup = windup;
            this.active = active;
            this.recovery = recovery;
            this.cancelEnabled = cancelEnabled;
            this.cancelStart = cancelStart;
            TurnLimit = turnLimit;
            StepDistance = stepDistance;
            Reach = reach;
            HalfWidth = halfWidth;
            Impact = impact;
        }

        // 两侧先校验各自允许的字段，再共用阶段时长与伤害的解析规则。
        public static AttackOverrides Read(JObject fields, string key)
        {
            var windup = ReadNumber(fields["windup"], 0.01f);
            var active = ReadNumber(fields["active"], 0.01f);
            var recovery = ReadNumber(fields["recovery"], 0.01f);
            // 总时长过大时单精度计时无法再推进一个最小阶段。
            var duration = (windup ?? 0) + (active ?? 0) + (recovery ?? 0);
            if (duration + 0.01f == duration)
                throw new JsonException($"{key} 阶段总时长过大。");

            var enabled = fields["dodgeCancelEnabled"];
            if (enabled != null && enabled.Type is not (JTokenType.Boolean or JTokenType.Null))
                throw new JsonException($"{enabled.Path} 应为布尔值或 null。");
            return new AttackOverrides(ReadNumber(fields["damage"], 0), windup, active, recovery,
                (bool?)enabled, ReadNumber(fields["dodgeCancelRecoveryStart"], 0, 1),
                ReadNumber(fields["windupTurnDegrees"], 0, 180), ReadNumber(fields["stepDistance"], 0, 3),
                AttackImpact.Read(fields, key), ReadNumber(fields["reach"], 0.6f, 5),
                ReadNumber(fields["halfWidth"], 0.05f, 3));
        }

        public AttackTiming ResolveTiming(AttackDefinition asset) => new(windup ?? asset.Windup,
            active ?? asset.Active, recovery ?? asset.Recovery, cancelEnabled ?? asset.DodgeCancelEnabled,
            cancelStart ?? asset.DodgeCancelRecoveryStart);

        public override string ToString()
        {
            var fields = new List<string>();
            if (Damage.HasValue) fields.Add(FormattableString.Invariant($"damage={Damage:R}"));
            if (TurnLimit.HasValue) fields.Add(FormattableString.Invariant($"windupTurnDegrees={TurnLimit:R}"));
            if (StepDistance.HasValue) fields.Add(FormattableString.Invariant($"stepDistance={StepDistance:R}"));
            if (Reach.HasValue) fields.Add(FormattableString.Invariant($"reach={Reach:R}"));
            if (HalfWidth.HasValue) fields.Add(FormattableString.Invariant($"halfWidth={HalfWidth:R}"));
            if (windup.HasValue) fields.Add(FormattableString.Invariant($"windup={windup:R}"));
            if (active.HasValue) fields.Add(FormattableString.Invariant($"active={active:R}"));
            if (recovery.HasValue) fields.Add(FormattableString.Invariant($"recovery={recovery:R}"));
            if (cancelEnabled.HasValue) fields.Add($"dodgeCancelEnabled={cancelEnabled}");
            if (cancelStart.HasValue) fields.Add(FormattableString.Invariant($"dodgeCancelRecoveryStart={cancelStart:R}"));
            return fields.Count == 0 ? "资产值" : $"[{string.Join(", ", fields)}]";
        }
    }

    public sealed class PlayerAttackConfigLoader
    {
        private readonly CombatConfigFile<PlayerAttackConfig> file;

        public PlayerAttackConfigLoader(string path)
        {
            file = new CombatConfigFile<PlayerAttackConfig>(path);
        }

        public PlayerAttackConfig Load() =>
            file.Load("玩家攻击", Parse, config => config.Description, "招式资产默认值") ?? new PlayerAttackConfig();

        internal static PlayerAttackConfig Parse(JObject root)
        {
            CheckFields(root, "schemaVersion", "revision", "chordWindowMs", "bladeExtension", "stopGap", "light1", "light2", "light3", "light4",
                "heavy", "chargedHeavy", "pursuit", "breaker", "drawSlash");
            var window = PlayerAttackConfig.DefaultChordWindowMs;
            var token = root["chordWindowMs"];
            if (token != null && token.Type != JTokenType.Null &&
                (token.Type != JTokenType.Integer || !int.TryParse(token.ToString(), out window) || window < 0))
                throw new JsonException("chordWindowMs 应为非负整数毫秒或 null。");

            return new PlayerAttackConfig(ReadAttack(root, "light1"), ReadAttack(root, "light2"),
                ReadAttack(root, "light3"), ReadAttack(root, "light4"), ReadAttack(root, "heavy"),
                ReadAttack(root, "chargedHeavy"), ReadAttack(root, "pursuit"), ReadAttack(root, "breaker"),
                ReadAttack(root, "drawSlash"), window,
                ReadNumber(root["bladeExtension"], 0, 0.6f) ?? 0, ReadNumber(root["stopGap"], 0, 1.6f) ?? 0);
        }

        private static AttackOverrides ReadAttack(JObject root, string key)
        {
            var attack = root[key];
            if (attack == null)
                return default;
            if (attack is not JObject fields)
                throw new JsonException($"{key} 应为对象。");
            CheckFields(fields, "damage", "windup", "active", "recovery",
                "dodgeCancelEnabled", "dodgeCancelRecoveryStart", "windupTurnDegrees",
                "impactLevel", "activeResistance", "postureDamage", "stepDistance", "reach", "halfWidth");
            return AttackOverrides.Read(fields, key);
        }
    }
}
