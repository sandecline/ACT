using System;
using System.IO;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using UnityARPG.Enemy;
using UnityEngine;

namespace UnityARPG.Combat
{
    internal sealed class CombatConfigSnapshot
    {
        public PlayerAttackConfig Attacks { get; }
        public PlayerDodgeConfig Dodge { get; }
        public EnemyAttackConfig Enemy { get; }
        public PlayerResourceConfig Player { get; }
        public DefenseConfig Defense { get; }
        public SpiritConfig Spirit { get; }
        public HealingConfig Healing { get; }
        public string Version { get; }

        public CombatConfigSnapshot(PlayerAttackConfig attacks, PlayerDodgeConfig dodge, EnemyAttackConfig enemy,
            string version, PlayerResourceConfig player = null, DefenseConfig defense = null, SpiritConfig spirit = null,
            HealingConfig healing = null)
        {
            Attacks = attacks;
            Dodge = dodge;
            Enemy = enemy;
            Player = player ?? new PlayerResourceConfig(new JObject());
            Defense = defense ?? new DefenseConfig(new JObject());
            Healing = healing ?? new HealingConfig(new JObject());
            Spirit = spirit ?? new SpiritConfig(new JObject());
            Version = version;
        }
    }

    // 每局只发布一次。各文件先在局部变量里校验，避免某一份提前替换上局的有效值。
    internal sealed class CombatConfigLoader
    {
        private readonly string directory;
        private CombatConfigSnapshot lastValid;

        public CombatConfigLoader(string directory)
        {
            this.directory = directory;
        }

        public CombatConfigSnapshot Load(PlayerDodgeController dodge, out bool fallback)
        {
            var label = "玩家攻击";
            var path = Path.Combine(directory, "PlayerAttack.json");
            try
            {
                var attacksJson = CombatConfigJson.ReadRoot(path);
                var attacks = PlayerAttackConfigLoader.Parse(attacksJson);
                label = "玩家闪避";
                path = Path.Combine(directory, "PlayerDodge.json");
                var dodgeJson = CombatConfigJson.ReadRoot(path);
                var (duration, start, end) = dodge != null ? dodge.DefaultWindow
                    : (PlayerDodgeConfig.DefaultMoveDuration, PlayerDodgeConfig.DefaultStart, PlayerDodgeConfig.DefaultEnd);
                var movement = new PlayerDodgeConfig(dodgeJson, duration, start, end);
                label = "原地敌人攻击";
                path = Path.Combine(directory, "EnemyAttack.json");
                var enemyJson = CombatConfigJson.ReadRoot(path);
                var enemy = new EnemyAttackConfig(enemyJson);
                label = "玩家体力";
                path = Path.Combine(directory, "Player.json");
                var playerJson = CombatConfigJson.ReadRoot(path);
                var player = new PlayerResourceConfig(playerJson);
                label = "玩家防御";
                path = Path.Combine(directory, "Defense.json");
                var defenseJson = CombatConfigJson.ReadRoot(path);
                var defense = new DefenseConfig(defenseJson);
                label = "战意";
                path = Path.Combine(directory, "FightingSpirit.json");
                var spiritJson = CombatConfigJson.ReadRoot(path);
                var spirit = new SpiritConfig(spiritJson);
                label = "药剂";
                path = Path.Combine(directory, "Healing.json");
                var healingJson = CombatConfigJson.ReadRoot(path);
                var healing = new HealingConfig(healingJson);

                label = "战斗整组";
                path = directory;
                var revision = Revision(attacksJson);
                if (revision != Revision(dodgeJson) || revision != Revision(enemyJson)
                    || revision != Revision(playerJson) || revision != Revision(defenseJson)
                    || revision != Revision(spiritJson) || revision != Revision(healingJson))
                    throw new JsonException($"revision 不一致，PlayerAttack.json={revision}，"
                        + $"PlayerDodge.json={Revision(dodgeJson)}，EnemyAttack.json={Revision(enemyJson)}，"
                        + $"Player.json={Revision(playerJson)}，Defense.json={Revision(defenseJson)}，"
                        + $"FightingSpirit.json={Revision(spiritJson)}，Healing.json={Revision(healingJson)}。");

                // 版本摘要只标识配置内容，不引入时间戳。相同构建和文件可对照复现。
                var content = new JArray(attacksJson, dodgeJson, enemyJson, playerJson, defenseJson, spiritJson, healingJson)
                    .ToString(Formatting.None);
                var version = $"v1/r{revision}/{Hash128.Compute(content)}";
                var next = new CombatConfigSnapshot(attacks, movement, enemy, version, player, defense, spirit, healing);
                lastValid = next;
                fallback = false;
                Debug.Log($"战斗配置整组生效 [{directory}] {version}，攻击 {attacks.Description}，"
                    + $"闪避 {dodgeJson.ToString(Formatting.None)}，敌人 {enemyJson.ToString(Formatting.None)}，"
                    + $"体力 {playerJson.ToString(Formatting.None)}，防御 {defenseJson.ToString(Formatting.None)}，"
                    + $"战意 {spiritJson.ToString(Formatting.None)}，药剂 {healingJson.ToString(Formatting.None)}");
                return next;
            }
            catch (Exception error) when (CombatConfigJson.IsReadError(error))
            {
                fallback = true;
                var source = lastValid == null ? "场景与资产默认值" : "上一次有效配置";
                var previous = lastValid ?? new CombatConfigSnapshot(new PlayerAttackConfig(), null, null, "v1/defaults");
                Debug.LogWarning($"{label}配置读取失败 [{path}]，整组使用{source} {previous.Version}。{error.Message}");
                return previous;
            }
        }

        private static string Revision(JObject fields) => fields["revision"]?.ToString() ?? "-";
    }
}
