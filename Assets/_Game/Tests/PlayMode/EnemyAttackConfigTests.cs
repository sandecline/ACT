using System.Collections;
using System.Text.RegularExpressions;
using NUnit.Framework;
using UnityARPG.Combat;
using UnityARPG.Enemy;
using UnityEngine;
using UnityEngine.TestTools;

namespace UnityARPG.Tests
{
    public partial class PlayerLocomotionTests
    {
        [UnityTest]
        public IEnumerator EnemyAttackConfigDrivesRangeTimingHitboxDamageAndInterval()
        {
            using var file = new AttackConfigFile();
            file.UseForReloads(typeof(EnemyAttackController));
            file.Write(@"{
                ""detectionRange"":3.5,""attackInterval"":0.25,""damage"":17,
                ""windup"":0.375,""active"":0.25,""recovery"":0.125,
                ""hitCenter"":{""x"":0,""y"":1,""z"":2},
                ""hitHalfExtents"":{""x"":0.45,""y"":0.5,""z"":1.25}
            }");
            yield return ReloadForAttackConfig();
            Time.captureDeltaTime = 1f / 64;
            var enemy = EnemyAttack;
            var animator = enemy.GetComponentInChildren<EnemyAttackPresentation>().GetComponent<Animator>();
            Assert.That(enemy.Definition.Damage, Is.EqualTo(10));
            Assert.That(enemy.Definition.HitCenter.z, Is.EqualTo(1));
            Assert.That(enemy.HitHalfExtents.z, Is.EqualTo(1.25f));
            Teleport(new Vector3(0, 0, 1));
            enemy.enabled = true;
            yield return Frames(20);
            Assert.That(enemy.IsAttacking, Is.False);

            // 与目标相距 3.25 米，原先的侦测半径和判定盒都够不到。
            Teleport(new Vector3(0, 0, 1.75f));
            yield return WaitForEnemyPhase(AttackPhase.Windup);
            file.Write(@"{""damage"":4}");
            for (var tick = 1; tick <= 48; tick++)
            {
                yield return null;
                Assert.That(enemy.Elapsed, Is.EqualTo(tick / 64f));
                Assert.That(enemy.Phase, Is.EqualTo(tick < 24 ? AttackPhase.Windup
                    : tick < 40 ? AttackPhase.Active : AttackPhase.Recovery));
                if (tick == 23) Assert.That(PlayerReceiver.HitCount, Is.Zero);
                if (tick == 25) Assert.That(PlayerReceiver.TotalDamage, Is.EqualTo(17));
                if (tick == 33)
                    Assert.That(animator.GetCurrentAnimatorStateInfo(0).normalizedTime, Is.EqualTo(0.5f).Within(0.001f));
            }
            Assert.That(PlayerReceiver.HitCount, Is.EqualTo(1));
            for (var tick = 1; tick <= 16; tick++)
            {
                yield return null;
                Assert.That(enemy.IsAttacking, Is.EqualTo(tick == 16));
            }
            Assert.That(enemy.Phase, Is.EqualTo(AttackPhase.Windup));
            enemy.enabled = false;

            yield return ReloadForAttackConfig();
            Assert.That(EnemyAttack.DetectionRange, Is.EqualTo(2.2f));
            Assert.That(EnemyAttack.Timing, Is.EqualTo(EnemyAttack.Definition.Timing));
            Assert.That(EnemyAttack.HitCenter, Is.EqualTo(EnemyAttack.Definition.HitCenter));
            EnemyAttack.enabled = true;
            yield return WaitForEnemyPhase(AttackPhase.Recovery);
            Assert.That(PlayerReceiver.TotalDamage, Is.EqualTo(4));
        }

        [UnityTest]
        public IEnumerator EnemyAttackConfigRejectsBadBoxesAndRetainsCompleteLastRevision()
        {
            using var file = new AttackConfigFile();
            file.UseForReloads(typeof(EnemyAttackController));
            file.Write(@"{""damage"":45,""hitCenter"":{""x"":0,""y"":1}}");
            LogAssert.Expect(LogType.Warning, new Regex(@"原地敌人攻击配置读取失败.*默认值.*hitCenter\.z"));
            yield return ReloadForAttackConfig();
            Assert.That(EnemyAttack.Damage, Is.EqualTo(10));
            file.Write(@"{""damage"":7,""attackInterval"":0,""windup"":0.25}");
            yield return ReloadForAttackConfig();
            Assert.That(EnemyAttack.AttackInterval, Is.Zero);
            file.Write(@"{""damage"":45,""windup"":0.5,""hitHalfExtents"":{""x"":0,""y"":1,""z"":1}}");
            LogAssert.Expect(LogType.Warning, new Regex(@"原地敌人攻击配置读取失败.*上一次有效配置.*hitHalfExtents\.x"));
            yield return ReloadForAttackConfig();
            Assert.That(EnemyAttack.Timing.Windup, Is.EqualTo(0.25f));
            Assert.That(EnemyAttack.AttackInterval, Is.Zero);
            EnemyAttack.enabled = true;
            yield return WaitForEnemyPhase(AttackPhase.Recovery);
            Assert.That(PlayerReceiver.TotalDamage, Is.EqualTo(7));
            EnemyAttack.enabled = false;
            file.Write(@"{""damage"":0,""recovery"":null}");
            yield return ReloadForAttackConfig();
            Assert.That(EnemyAttack.AttackInterval, Is.EqualTo(0.8f));
            EnemyAttack.enabled = true;
            yield return WaitForEnemyPhase(AttackPhase.Recovery);
            Assert.That(PlayerReceiver.HitCount, Is.Zero);
        }
    }
}
