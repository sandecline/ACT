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
        [UnityTest]
        public IEnumerator BossTacticsHardAddsOnePairAndResetsWithEncounter()
        {
            using var file = new AttackConfigFile();
            file.UseForReloads(typeof(EnemyAttackController));
            Time.captureDeltaTime = 1f / 60;
            yield return BeginBossCombo(file, extra: @",""bossBranches"":{""enabled"":true},
                ""bossPhase"":{""enabled"":true},""bossTactics"":{""mode"":""hard""}");
            var enemy = EnemyAttack;
            Assert.That(enemy.Tactics.Difficulty, Is.EqualTo(BossDifficulty.Hard));
            Assert.That(enemy.GetComponent<DamageReceiver>().Health.Maximum, Is.EqualTo(3200));
            Assert.That(enemy.Posture.Maximum, Is.EqualTo(300));
            Assert.That(enemy.Damage, Is.EqualTo(12.5f));
            for (var i = 0; i < 360 && enemy.IsAttacking; i++) yield return null;
            Assert.That(enemy.IsAttacking, Is.False);
            Assert.That(enemy.AttackSequence, Is.EqualTo(4));
            Assert.That(PlayerReceiver.HitCount, Is.EqualTo(4));

            yield return LoadBoss(file, extra: @",""bossPhase"":{""enabled"":true},
                ""bossTactics"":{""mode"":""easy""}");
            Assert.That(EnemyAttack.GetComponent<DamageReceiver>().Health.Maximum, Is.EqualTo(1800));
            Assert.That(EnemyAttack.Posture.Maximum, Is.EqualTo(180));
            Assert.That(EnemyAttack.Tactics.Difficulty, Is.EqualTo(BossDifficulty.Easy));
        }

        [UnityTest]
        public IEnumerator BossTacticsGuardBiasDecaysAndPotionRequiresVisibleReaction()
        {
            using var file = new AttackConfigFile();
            file.UseForReloads(typeof(EnemyAttackController));
            Time.captureDeltaTime = 1f / 60;
            yield return LoadBoss(file, @",""speed"":0.1", @",""bossPhase"":{""enabled"":true},
                ""bossTactics"":{""memory"":0.15,""normal"":{""chaseChance"":1}}");
            Teleport(new Vector3(0, 0, 1));
            yield return WaitForBoss(BossApproachState.Approaching);
            var tactics = EnemyAttack.Tactics;
            Assert.That(tactics.Difficulty, Is.EqualTo(BossDifficulty.Normal));
            Assert.That(tactics.Bias(BossStrike.Grab), Is.EqualTo(1));
            SetKeys(Key.F);
            yield return Frames(15);
            Assert.That(tactics.Bias(BossStrike.Grab), Is.EqualTo(1.5f).Within(0.01f));
            SetKeys();
            yield return Frames(20);
            Assert.That(tactics.Bias(BossStrike.Grab), Is.EqualTo(1));

            Assert.That(PlayerReceiver.TryReceiveDamage(10), Is.True);
            yield return Frames(30);
            SetKeys(Key.R);
            yield return Frames(3);
            SetKeys();
            Assert.That(Attack.Healing.Active && !tactics.Pursuing, Is.True);
            yield return Frames(21);
            Assert.That(tactics.Pursuing, Is.True);
            var healing = Attack.Healing;
            yield return Frames(Mathf.CeilToInt((healing.Duration - healing.Elapsed) / Time.deltaTime) + 2);
            Assert.That(healing.Active, Is.False);
            Assert.That(tactics.Pursuing, Is.False);
        }
    }
}
