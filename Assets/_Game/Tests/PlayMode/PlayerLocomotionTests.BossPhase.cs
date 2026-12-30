using System.Collections;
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
        public IEnumerator BossPhaseBreakAndExecutionTakePriorityBeforeSingleTransition()
        {
            using var file = new AttackConfigFile();
            file.UseForReloads(typeof(EnemyAttackController));
            yield return OpenExecution(file, @",""execution"":{""damage"":30},
                ""bossPhase"":{""enabled"":true,""maximumHealth"":100,""threshold"":0.99}");
            var enemy = EnemyAttack;
            var phase = enemy.BattlePhase;
            var victim = enemy.GetComponent<DamageReceiver>();
            var current = victim.Health.Current;
            var spirit = Attack.Spirit.Current;
            Assert.That(phase.State, Is.EqualTo(BossPhaseState.Pending));
            yield return ClickLight();
            yield return Frames(72);
            Assert.That(enemy.Posture.Phase, Is.EqualTo(PosturePhase.Rising));
            Assert.That(phase.State, Is.EqualTo(BossPhaseState.Pending));
            Assert.That(victim.Health.Current, Is.EqualTo(current - 30));
            yield return PressLock();
            for (var i = 0; i < 90 && phase.State == BossPhaseState.Pending; i++) yield return null;
            Assert.That(phase.State, Is.EqualTo(BossPhaseState.Changing));
            yield return Frames(35);
            UiEvidenceCapture.Save("Boss/Awakening.png");
            Assert.That(enemy.IsAttacking, Is.False);
            yield return Frames(52);
            Assert.That(phase.Second, Is.True);
            Assert.That(enemy.Posture.Current, Is.EqualTo(enemy.Posture.Maximum));
            Assert.That(Attack.Spirit.Current, Is.EqualTo(spirit));
            Assert.That(Attack.Healing.Remaining, Is.EqualTo(5));
            Assert.That(victim.TryReceiveDamage(1), Is.True);
            yield return Frames(2);
            Assert.That(phase.Second, Is.True);
            Assert.That(victim.Health.Current, Is.EqualTo(current - 31));
            UiEvidenceCapture.Save("Boss/PhaseTwo.png");
        }

        [UnityTest]
        public IEnumerator BossPhaseCancelsAttackAtHalfPreservesDamageAndDeathWins()
        {
            using var file = new AttackConfigFile();
            file.UseForReloads(typeof(EnemyAttackController));
            yield return BeginBossCombo(file, extra: @",""bossPhase"":{""enabled"":true}");
            var enemy = EnemyAttack;
            var victim = enemy.GetComponent<DamageReceiver>();
            Assert.That(victim.Health.Current, Is.EqualTo(2500));
            Assert.That(victim.TryReceiveDamage(1249), Is.True);
            Assert.That(enemy.BattlePhase.State, Is.EqualTo(BossPhaseState.First));
            Assert.That(victim.TryReceiveDamage(1), Is.True);
            Assert.That(enemy.IsAttacking, Is.False);
            yield return Frames(6);
            Assert.That(enemy.BattlePhase.State, Is.EqualTo(BossPhaseState.Changing));
            Assert.That(victim.TryReceiveDamage(200), Is.True);
            Assert.That(victim.Health.Current, Is.EqualTo(1050));
            Assert.That(victim.TryReceiveDamage(1100), Is.True);
            yield return Frames(4);
            Assert.That(enemy.BattlePhase.State, Is.EqualTo(BossPhaseState.Finished));
            yield return ReloadEncounterForTest();
            Assert.That(EnemyAttack.BattlePhase.State, Is.EqualTo(BossPhaseState.First));
            Assert.That(EnemyAttack.GetComponent<ActorHealth>().Current, Is.EqualTo(2500));
        }
    }
}
