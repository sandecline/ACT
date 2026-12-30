using System;
using System.Collections;
using System.IO;
using System.Reflection;
using System.Text;
using System.Text.RegularExpressions;
using NUnit.Framework;
using UnityARPG.Combat;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.TestTools;

namespace UnityARPG.Tests
{
    internal sealed class AttackConfigFile : IDisposable
    {
        private FieldInfo loaderField;
        private object previousLoader;
        private readonly string directory = Path.Combine(Application.temporaryCachePath, Guid.NewGuid().ToString());
        private string activeFile = "PlayerAttack.json";
        public string FilePath => Path.Combine(directory, activeFile);

        public AttackConfigFile() => Directory.CreateDirectory(directory);
        public void Write(string text) => File.WriteAllText(FilePath, text, new UTF8Encoding(false));
        public void WriteGroup(string attacks, string dodge, string enemy, string player = "{}", string defense = "{}",
            string spirit = "{}", string healing = "{}")
        {
            var encoding = new UTF8Encoding(false);
            File.WriteAllText(Path.Combine(directory, "PlayerAttack.json"), attacks, encoding);
            File.WriteAllText(Path.Combine(directory, "PlayerDodge.json"), dodge, encoding);
            File.WriteAllText(Path.Combine(directory, "EnemyAttack.json"), enemy, encoding);
            File.WriteAllText(Path.Combine(directory, "Player.json"), player, encoding);
            File.WriteAllText(Path.Combine(directory, "Defense.json"), defense, encoding);
            File.WriteAllText(Path.Combine(directory, "FightingSpirit.json"), spirit, encoding);
            File.WriteAllText(Path.Combine(directory, "Healing.json"), healing, encoding);
        }

        // 仅替换文件来源，保留真实的场景重开、输入、连段与受击结算路径。
        public void UseForReloads(Type controller = null)
        {
            var attacks = File.Exists(FilePath) ? File.ReadAllText(FilePath, Encoding.UTF8) : "{}";
            WriteGroup(attacks, "{}", "{}");
            if (controller == typeof(PlayerDodgeController)) activeFile = "PlayerDodge.json";
            if (controller == typeof(PlayerStamina)) activeFile = "Player.json";
            if (controller == typeof(PlayerDefense)) activeFile = "Defense.json";
            if (controller == typeof(PlayerHealing)) activeFile = "Healing.json";
            if (controller == typeof(FightingSpirit)) activeFile = "FightingSpirit.json";
            if (controller == typeof(UnityARPG.Enemy.EnemyAttackController)) activeFile = "EnemyAttack.json";
            loaderField = typeof(PlayerAttackController).GetField("configLoader", BindingFlags.Static | BindingFlags.NonPublic);
            previousLoader = loaderField.GetValue(null);
            loaderField.SetValue(null, Activator.CreateInstance(loaderField.FieldType, directory));
        }

        public void Dispose()
        {
            loaderField?.SetValue(null, previousLoader);
            foreach (var name in new[] { "PlayerAttack.json", "PlayerDodge.json", "EnemyAttack.json",
                "Player.json", "Defense.json", "FightingSpirit.json", "Healing.json" })
                File.Delete(Path.Combine(directory, name));
            Directory.Delete(directory);
        }
    }

    public sealed class PlayerAttackConfigTests
    {
        [Test]
        public void MissingFileAndInheritedValuesUseTheBoundAsset()
        {
            using var file = new AttackConfigFile();
            var loader = new PlayerAttackConfigLoader(file.FilePath);
            LogAssert.Expect(LogType.Warning, new Regex("玩家攻击配置读取失败.*招式资产默认值"));
            Assert.That(loader.Load().FirstLightDamage, Is.Null);

            file.Write(@"{""light1"":{""damage"":0}}");
            Assert.That(loader.Load().FirstLightDamage, Is.Zero);
            file.Write(@"{""schemaVersion"":1,""light1"":{""damage"":null}}");
            Assert.That(loader.Load().FirstLightDamage, Is.Null);
            file.Write("{}");
            Assert.That(loader.Load().FirstLightDamage, Is.Null);
        }

        [TestCase("{")]
        [TestCase(@"{""schemaVersion"":2}")]
        [TestCase(@"{""light1"":{""damage"":-1}}")]
        [TestCase(@"{""light1"":{""damage"":NaN}}")]
        [TestCase(@"{""light1"":{""damage"":1e50}}")]
        [TestCase(@"{""light1"":{""damage"":""15""}}")]
        [TestCase(@"{""light1"":{""damage"":3,""damage"":5}}")]
        [TestCase(@"{""light1"":{""damage"":3,""damge"":5}}")]
        [TestCase(@"{""light1"":{""windup"":0.009}}")]
        [TestCase(@"{""light2"":{""active"":0}}")]
        [TestCase(@"{""light3"":{""recovery"":1e38}}")]
        [TestCase(@"{""heavy"":{""dodgeCancelEnabled"":1}}")]
        [TestCase(@"{""heavy"":{""dodgeCancelRecoveryStart"":-0.1}}")]
        [TestCase(@"{""light1"":{""damage"":99},""chargedHeavy"":{""dodgeCancelRecoveryStart"":1.1}}")]
        public void InvalidRevisionKeepsLastGoodSnapshotAndRecovers(string broken)
        {
            using var file = new AttackConfigFile();
            var loader = new PlayerAttackConfigLoader(file.FilePath);
            file.Write(@"{""light1"":{""damage"":17.5,""windup"":0.4}}");
            var first = loader.Load();
            Assert.That(first.FirstLightDamage, Is.EqualTo(17.5f));
            file.Write(broken);
            LogAssert.Expect(LogType.Warning, new Regex("玩家攻击配置读取失败.*上一次有效配置"));
            Assert.That(loader.Load(), Is.SameAs(first));

            file.Write(@"{""light1"":{""damage"":21}}");
            Assert.That(loader.Load().FirstLightDamage, Is.EqualTo(21));
            Assert.That(first.FirstLightDamage, Is.EqualTo(17.5f));
        }

        [Test]
        public void AttackConfigCancelLimitsAndLegacyReloadInheritAssetFields()
        {
            using var file = new AttackConfigFile();
            var loader = new PlayerAttackConfigLoader(file.FilePath);
            var asset = ScriptableObject.CreateInstance<AttackDefinition>();
            try
            {
                file.Write(@"{
                    ""light1"":{""windup"":0.01,""active"":null,""dodgeCancelEnabled"":true,""dodgeCancelRecoveryStart"":0},
                    ""heavy"":{""dodgeCancelEnabled"":true,""dodgeCancelRecoveryStart"":1}
                }");
                var config = loader.Load();
                var light = config.ResolveTiming(AttackKind.Light, 0, asset);
                Assert.That(light.Windup, Is.EqualTo(0.01f));
                Assert.That(light.Active, Is.EqualTo(asset.Active));
                Assert.That(light.IsDodgeCancelWindow(light.ActiveEnd), Is.True);
                Assert.That(light.IsDodgeCancelWindow(light.Duration), Is.False);
                var heavy = config.ResolveTiming(AttackKind.Heavy, -1, asset);
                Assert.That(heavy.DodgeCancelStartTime, Is.EqualTo(heavy.Duration));
                Assert.That(heavy.IsDodgeCancelWindow(heavy.Duration), Is.False);

                file.Write(@"{""light1"":{""damage"":17}}");
                Assert.That(loader.Load().ResolveTiming(AttackKind.Light, 0, asset), Is.EqualTo(asset.Timing));
            }
            finally
            {
                UnityEngine.Object.Destroy(asset);
            }
        }

        [Test]
        public void InvalidLastAttackRejectsAllChangesAndOldFormatClearsOtherOverrides()
        {
            using var file = new AttackConfigFile();
            var loader = new PlayerAttackConfigLoader(file.FilePath);
            var asset = ScriptableObject.CreateInstance<AttackDefinition>();
            try
            {
                file.Write(@"{""light2"":{""damage"":0},""heavy"":{""damage"":11},""chargedHeavy"":{""damage"":13}}");
                var first = loader.Load();
                Assert.That(first.ResolveDamage(AttackKind.Light, 1, asset), Is.Zero);
                Assert.That(first.ResolveDamage(AttackKind.Heavy, -1, asset), Is.EqualTo(11));
                Assert.That(first.ResolveDamage(AttackKind.ChargedHeavy, -1, asset), Is.EqualTo(13));

                file.Write(@"{""light2"":{""damage"":7},""heavy"":{""damage"":2},""chargedHeavy"":{""damage"":-1}}");
                LogAssert.Expect(LogType.Warning, new Regex(@"上一次有效配置.*chargedHeavy\.damage"));
                Assert.That(loader.Load(), Is.SameAs(first));

                file.Write(@"{""schemaVersion"":1,""light1"":{""damage"":17}}");
                var legacy = loader.Load();
                Assert.That(legacy.ResolveDamage(0, asset), Is.EqualTo(17));
                Assert.That(legacy.ResolveDamage(1, asset), Is.EqualTo(asset.Damage));
                Assert.That(legacy.ResolveDamage(AttackKind.Heavy, -1, asset), Is.EqualTo(asset.Damage));
                Assert.That(legacy.ResolveDamage(AttackKind.ChargedHeavy, -1, asset), Is.EqualTo(asset.Damage));
            }
            finally
            {
                UnityEngine.Object.Destroy(asset);
            }
        }
    }

    public partial class PlayerLocomotionTests
    {
        [UnityTest]
        public IEnumerator AttackConfigAlignsDamageAnimationAndDodgeWithReloadedTiming()
        {
            using var file = new AttackConfigFile();
            file.Write(@"{""light1"":{""damage"":19,""windup"":0.375,""active"":0.25,""recovery"":0.5,
                ""dodgeCancelEnabled"":true,""dodgeCancelRecoveryStart"":0.75}}");
            file.UseForReloads();
            yield return ReloadForAttackConfig();
            Time.captureDeltaTime = 1f / 64;
            var animator = player.Find("Visual").GetComponent<Animator>();
            var receiver = Target("TargetCenter").GetComponent<DamageReceiver>();
            file.Write(@"{""light1"":{""dodgeCancelEnabled"":false}}");
            yield return ClickLight();
            Assert.That(Attack.Definition.Windup, Is.EqualTo(0.18f));
            Assert.That(Attack.Timing.Duration, Is.EqualTo(1.125f));
            Assert.That(Attack.Timing.DodgeCancelStartTime, Is.EqualTo(1));

            // 64 Hz 下第 24 帧进入判定，第 40 帧进入后摇，第 64 帧开放取消。
            for (var tick = Mathf.RoundToInt(Attack.Elapsed * 64); tick <= 64; tick++)
            {
                Assert.That(Attack.Elapsed, Is.EqualTo(tick / 64f));
                Assert.That(Attack.Phase, Is.EqualTo(tick < 24 ? AttackPhase.Windup
                    : tick < 40 ? AttackPhase.Active : AttackPhase.Recovery));
                if (tick == 23) Assert.That(receiver.HitCount, Is.Zero);
                if (tick == 25) Assert.That(receiver.TotalDamage, Is.EqualTo(19));
                if (tick == 12 || tick == 32 || tick == 56)
                    Assert.That(Attack.PhaseProgress, Is.EqualTo(0.5f).Within(0.0001f));
                // 协程在 Update 后恢复，读取上一帧 LateUpdate 已采样的姿势。
                if (tick == 13 || tick == 33 || tick == 57)
                {
                    var expected = tick == 13 ? 1f / 6 : tick == 33 ? 0.5f : 5f / 6;
                    Assert.That(animator.GetCurrentAnimatorStateInfo(0).normalizedTime,
                        Is.EqualTo(expected).Within(0.001f));
                }
                if (tick == 52 || tick == 64) SetKeys(Key.LeftShift);
                if (tick == 55)
                {
                    Assert.That(Dodge.IsDodging, Is.False);
                    SetKeys();
                }
                yield return null;
            }
            Assert.That(Dodge.IsDodging && !Attack.IsAttacking, Is.True);
            Assert.That(receiver.HitCount, Is.EqualTo(1));
            SetKeys();
            yield return ReloadForAttackConfig();
            yield return ClickLight();
            Assert.That(Attack.Timing.Windup, Is.EqualTo(Attack.Definition.Windup));
            Assert.That(Attack.Timing.DodgeCancelEnabled, Is.False);
            yield return WaitForRecoveryTail();
            SetKeys(Key.LeftShift);
            yield return Frames(2);
            Assert.That(Dodge.IsDodging, Is.False);
            SetKeys();
            yield return WaitForAttackEnd();
        }

        [UnityTest]
        public IEnumerator AttackConfigUsesFinalMoveTimingForBufferedLightsAndThrusts()
        {
            using var file = new AttackConfigFile();
            file.Write(@"{
                ""light1"":{""recovery"":0.7}, ""light2"":{""active"":0.25}, ""light3"":{""windup"":0.375},
                ""heavy"":{""windup"":0.25}, ""chargedHeavy"":{""windup"":0.5}
            }");
            file.UseForReloads();
            yield return ReloadForAttackConfig();
            yield return ClickLight();
            yield return WaitForRecoveryTail();
            Assert.That(Attack.Elapsed, Is.GreaterThan(Attack.Definition.Duration));
            yield return ClickLight();
            yield return WaitForAttackIndex(1);
            Assert.That(Attack.Timing.Active, Is.EqualTo(0.25f));
            yield return WaitForRecoveryTail();
            yield return ClickLight();
            yield return WaitForAttackIndex(2);
            Assert.That(Attack.Timing.Windup, Is.EqualTo(0.375f));
            yield return WaitForAttackEnd();
            yield return ClickHeavy();
            Assert.That(Attack.Timing.Windup, Is.EqualTo(0.25f));
            yield return WaitForAttackEnd();
            yield return HoldHeavy();
            yield return WaitForFullCharge();
            Assert.That(Attack.Timing.Windup, Is.EqualTo(0.5f));
            yield return ReleaseHeavy();
            yield return WaitForAttackEnd();
        }

        [UnityTest]
        public IEnumerator AttackConfigChangesOnlyFirstHitOnEncounterReload()
        {
            using var file = new AttackConfigFile();
            file.Write(@"{""schemaVersion"":1,""light1"":{""damage"":17}}");
            file.UseForReloads();
            yield return ReloadForAttackConfig();
            file.Write(@"{""schemaVersion"":1,""light1"":{""damage"":21}}");
            var receiver = Target("TargetCenter").GetComponent<DamageReceiver>();
            yield return ClickLight();
            yield return WaitForRecoveryTail();
            Assert.That(receiver.TotalDamage, Is.EqualTo(17));
            yield return ClickLight();
            yield return WaitForAttackEnd();
            Assert.That(receiver.TotalDamage, Is.EqualTo(17 + Attack.GetLightAttack(1).Damage));
            Assert.That(Attack.GetLightAttack(0).Damage, Is.EqualTo(10));

            yield return ReloadForAttackConfig();
            yield return ClickLight();
            yield return WaitForAttackEnd();
            Assert.That(Target("TargetCenter").GetComponent<DamageReceiver>().TotalDamage, Is.EqualTo(21));
            Assert.That(Attack.GetLightAttack(0).Damage, Is.EqualTo(10));
        }

        [UnityTest]
        public IEnumerator AttackConfigRoutesEachComboHitAndBothThrustsIndependently()
        {
            using var file = new AttackConfigFile();
            file.Write(@"{
                ""schemaVersion"":1,
                ""light1"":{""damage"":3}, ""light2"":{""damage"":5}, ""light3"":{""damage"":7},
                ""light4"":{""damage"":9}, ""heavy"":{""damage"":11}, ""chargedHeavy"":{""damage"":13}
            }");
            file.UseForReloads();
            yield return ReloadForAttackConfig();
            var receiver = Target("TargetCenter").GetComponent<DamageReceiver>();
            yield return ClickLight();
            yield return WaitForRecoveryTail();
            Assert.That(receiver.TotalDamage, Is.EqualTo(3));
            yield return ClickLight();
            yield return WaitForAttackIndex(1);
            yield return WaitForRecoveryTail();
            Assert.That(receiver.TotalDamage, Is.EqualTo(8));
            yield return ClickLight();
            yield return WaitForAttackEnd();
            Assert.That(receiver.TotalDamage, Is.EqualTo(15));

            yield return ClickLight();
            Assert.That(Attack.CurrentAttackIndex, Is.EqualTo(3));
            yield return WaitForAttackEnd();
            Assert.That(receiver.TotalDamage, Is.EqualTo(24));
            yield return ClickHeavy();
            yield return WaitForAttackEnd();
            Assert.That(receiver.TotalDamage, Is.EqualTo(35));
            yield return HoldHeavy();
            yield return WaitForFullCharge();
            yield return ReleaseHeavy();
            yield return WaitForAttackEnd();
            Assert.That(receiver.TotalDamage, Is.EqualTo(48));
            Assert.That(receiver.HitCount, Is.EqualTo(6));
            Assert.That(Attack.GetLightAttack(1).Damage, Is.EqualTo(12));
            Assert.That(Attack.GetLightAttack(2).Damage, Is.EqualTo(16));
            Assert.That(Attack.GetLightAttack(3).Damage, Is.EqualTo(28));
            Assert.That(Attack.HeavyDefinition.Damage, Is.EqualTo(22));
            Assert.That(Attack.ChargedHeavyDefinition.Damage, Is.EqualTo(36));
        }

        private IEnumerator ReloadForAttackConfig()
        {
            yield return ReloadEncounterForTest();
            Target("TargetCenter").GetComponent<UnityARPG.Enemy.EnemyAttackController>().enabled = false;
            reader.SendMessage("OnApplicationFocus", true);
            yield return Capture();
            Teleport(new Vector3(0, 0, 3.6f));
        }
    }
}
