using System.Collections;
using NUnit.Framework;
using UnityARPG.Combat;
using UnityARPG.Enemy;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.TestTools;

namespace UnityARPG.Tests
{
    public partial class PlayerLocomotionTests
    {
        private IEnumerator SecondOpening(AttackConfigFile file, BossStrike strike, string exclude, float gap)
        {
            Time.captureDeltaTime = 1f / 60;
            yield return LoadBoss(file, @",""speed"":0.5", @",""bossCombo"":{""enabled"":true},
                ""bossBranches"":{""enabled"":true},""bossPhase"":{""enabled"":true,
                ""duration"":0.2,""moves"":{""" + exclude + @""":{""weight"":0}}}");
            var enemy = EnemyAttack;
            Teleport(enemy.transform.position + Vector3.back * gap);
            Assert.That(enemy.GetComponent<DamageReceiver>().TryReceiveDamage(1251), Is.True);
            yield return WaitForBossStrike(strike);
            Assert.That(enemy.BattlePhase.Second, Is.True);
        }

        [UnityTest]
        public IEnumerator BossSecondFrenzyCanParryFiveDistinctContacts()
        {
            using var file = new AttackConfigFile();
            file.UseForReloads(typeof(EnemyAttackController));
            yield return SecondOpening(file, BossStrike.Frenzy, "rift", 1.65f);
            var enemy = EnemyAttack;
            foreach (var strike in new[] { BossStrike.Frenzy, BossStrike.FrenzyReturn, BossStrike.Frenzy,
                BossStrike.FrenzyReturn, BossStrike.FrenzyFinish })
            {
                yield return WaitForBossStrike(strike);
                yield return ParryCurrentBossCut();
            }
            yield return WaitForEnemyEnd();
            Assert.That(enemy.AttackSequence, Is.EqualTo(5));
            Assert.That(Attack.Defense.SuccessfulParries, Is.EqualTo(5));
            Assert.That(PlayerReceiver.HitCount, Is.Zero);
            Assert.That(enemy.Posture.Current, Is.EqualTo(150));
        }

        [UnityTest]
        public IEnumerator BossSecondRiftGuardCannotStopDelayedFloorButEscapeWorks()
        {
            using var file = new AttackConfigFile();
            file.UseForReloads(typeof(EnemyAttackController));
            foreach (var leave in new[] { false, true })
            {
                yield return SecondOpening(file, BossStrike.Rift, "frenzy", 1.65f);
                SetKeys(Key.F);
                yield return WaitForBossStrike(BossStrike.Burst);
                Assert.That(EnemyAttack.CanIaiCounter, Is.False);
                Assert.That(PlayerReceiver.HitCount, Is.Zero);
                yield return Frames(18);
                UiEvidenceCapture.Save("Boss/Rift.png");
                if (leave) Teleport(EnemyAttack.transform.position + Vector3.right * 2.3f);
                yield return WaitForEnemyEnd();
                SetKeys();
                Assert.That(PlayerReceiver.TotalDamage, Is.EqualTo(leave ? 0 : 19));
            }
        }

        [UnityTest]
        public IEnumerator BossSecondMoonTravelsAndMeteorLocksLanding()
        {
            using var file = new AttackConfigFile();
            file.UseForReloads(typeof(EnemyAttackController));
            yield return SecondOpening(file, BossStrike.BloodMoon, "meteor", 5);
            var enemy = EnemyAttack;
            Assert.That(enemy.CanIaiCounter, Is.False);
            yield return WaitForEnemyPhase(AttackPhase.Active);
            yield return Frames(9);
            Assert.That(PlayerReceiver.HitCount, Is.Zero);
            UiEvidenceCapture.Save("Boss/Moon.png");
            yield return WaitForEnemyEnd();
            Assert.That(PlayerReceiver.HitCount, Is.EqualTo(1));
            Assert.That(PlayerReceiver.TotalDamage, Is.EqualTo(16));
            yield return SecondOpening(file, BossStrike.Meteor, "bloodMoon", 5);
            enemy = EnemyAttack;
            var start = enemy.transform.position;
            Teleport(start + Vector3.right * 2 + Vector3.back * 4.5f);
            yield return Frames(55);
            Assert.That(enemy.transform.position.y, Is.GreaterThan(start.y + 0.4f));
            UiEvidenceCapture.Save("Boss/Meteor.png");
            yield return WaitForEnemyEnd();
            Assert.That(enemy.transform.position.x, Is.EqualTo(start.x).Within(0.03f));
            Assert.That(enemy.transform.position.y, Is.EqualTo(start.y).Within(0.03f));
            Assert.That(PlayerReceiver.HitCount, Is.Zero);
        }
    }
}
