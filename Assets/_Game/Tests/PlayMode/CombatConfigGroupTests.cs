using System.Collections;
using System.IO;
using System.Text.RegularExpressions;
using NUnit.Framework;
using UnityARPG.Combat;
using UnityEngine;
using UnityEngine.TestTools;

namespace UnityARPG.Tests
{
    public partial class PlayerLocomotionTests
    {
        [UnityTest]
        public IEnumerator CombatConfigGroupRejectsPartialUpdateThenPublishesRepairedFiles()
        {
            using var file = new AttackConfigFile();
            file.UseForReloads();
            file.WriteGroup(@"{""light1"":{""damage"":13}}", @"{""distance"":2}", @"{""damage"":6}");
            yield return ReloadForAttackConfig();
            var initial = Attack.ConfigVersion;
            Assert.That(Attack.UsedConfigFallback, Is.False);
            yield return AssertConfigValues(13, 2, 6);

            file.WriteGroup(@"{""light1"":{""damage"":21}}", @"{""distance"":4}", @"{""damage"":-2}");
            LogAssert.Expect(LogType.Warning, new Regex(@"EnemyAttack\.json.*上一次有效配置.*damage"));
            yield return ReloadForAttackConfig();
            Assert.That(Attack.ConfigVersion, Is.EqualTo(initial));
            Assert.That(Attack.UsedConfigFallback, Is.True);
            yield return AssertConfigValues(13, 2, 6);

            file.WriteGroup(@"{""light1"":{""damage"":21}}", @"{""distance"":4}", @"{""damage"":8}");
            yield return ReloadForAttackConfig();
            var repaired = Attack.ConfigVersion;
            Assert.That(repaired, Is.Not.EqualTo(initial));
            Assert.That(Attack.UsedConfigFallback, Is.False);
            yield return AssertConfigValues(21, 4, 8);
            yield return ReloadForAttackConfig();
            Assert.That(Attack.ConfigVersion, Is.EqualTo(repaired));
        }

        [UnityTest]
        public IEnumerator CombatConfigGroupHandlesMissingMalformedAndMixedRevisions()
        {
            using var file = new AttackConfigFile();
            file.UseForReloads();
            file.WriteGroup("{}", @"{""distance"":2}", @"{""damage"":7}");
            File.Delete(file.FilePath);
            LogAssert.Expect(LogType.Warning, new Regex(@"PlayerAttack\.json.*默认值"));
            yield return ReloadForAttackConfig();
            Assert.That(Attack.ConfigVersion, Is.EqualTo("v1/defaults"));
            yield return AssertConfigValues(10, 3, 10);

            const string attack = @"{""revision"":4,""light1"":{""damage"":15}}";
            const string dodge = @"{""revision"":4,""distance"":2}";
            const string enemy = @"{""revision"":4,""damage"":7}";
            const string resources = @"{""revision"":4}";
            file.WriteGroup(attack, dodge, enemy, resources, resources, resources, resources);
            yield return ReloadForAttackConfig();
            var version = Attack.ConfigVersion;
            Assert.That(version, Does.StartWith("v1/r4/"));
            yield return AssertConfigValues(15, 2, 7);

            foreach (var broken in new[] { "{", @"{""revision"":0}", @"{""revision"":5}", "{}" })
            {
                file.WriteGroup(attack, broken, @"{""revision"":4,""damage"":40}", resources, resources, resources, resources);
                LogAssert.Expect(LogType.Warning, new Regex("配置读取失败.*上一次有效配置.*" + version));
                yield return ReloadForAttackConfig();
                Assert.That(Attack.ConfigVersion, Is.EqualTo(version));
                Assert.That(Attack.UsedConfigFallback, Is.True);
                Assert.That(EnemyAttack.Damage, Is.EqualTo(7));
                Assert.That(Dodge.Distance, Is.EqualTo(2));
            }
        }

        private IEnumerator AssertConfigValues(float damage, float distance, float enemyDamage)
        {
            Assert.That(Dodge.Distance, Is.EqualTo(distance));
            Assert.That(EnemyAttack.Damage, Is.EqualTo(enemyDamage));
            yield return ClickLight();
            yield return WaitForAttackEnd();
            Assert.That(Target("TargetCenter").GetComponent<DamageReceiver>().TotalDamage, Is.EqualTo(damage));
        }
    }
}
