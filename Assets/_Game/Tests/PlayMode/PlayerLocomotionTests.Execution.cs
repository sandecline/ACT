using System.Collections;
using NUnit.Framework;
using UnityARPG.Combat;
using UnityARPG.Enemy;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace UnityARPG.Tests
{
    public partial class PlayerLocomotionTests
    {
        private IEnumerator OpenExecution(AttackConfigFile file, string execution = "")
        {
            Time.captureDeltaTime = 1f / 60;
            yield return LoadBoss(file, extra: @",""posture"":{""maximum"":5},""windup"":1.2" + execution);
            Teleport(EnemyAttack.transform.position + Vector3.back * 1.65f);
            yield return WaitForEnemyPhase(AttackPhase.Windup);
            yield return ClickLight();
            yield return WaitForAttackEnd();
            for (var i = 0; i < 80 && !Attack.CanExecute; i++) yield return null;
            Assert.That(EnemyAttack.Posture.Phase, Is.EqualTo(PosturePhase.Vulnerable));
            Assert.That(Attack.CanExecute, Is.True);
            yield return Frames(2);
            Assert.That(HudPart<Text>("ExecutionHint").gameObject.activeInHierarchy, Is.True);
        }

        [UnityTest]
        public IEnumerator ExecutionFrontThrustCommitsOneFatalHitAndRestarts()
        {
            using var file = new AttackConfigFile();
            file.UseForReloads(typeof(EnemyAttackController));
            yield return OpenExecution(file);
            var victim = EnemyAttack.GetComponent<DamageReceiver>();
            var stamina = Attack.Stamina.Current;
            UiEvidenceCapture.Save("Boss/ExecutionReady.png");
            yield return ClickLight();
            Assert.That(Attack.IsExecuting && PlayerReceiver.IsInvulnerable && victim.IsInvulnerable, Is.True);
            Assert.That(Attack.IsAttacking, Is.False);
            Assert.That(Attack.Stamina.Current, Is.GreaterThanOrEqualTo(stamina));
            Assert.That(PlayerReceiver.TryReceiveDamage(1) || victim.TryReceiveDamage(1), Is.False);
            yield return Frames(20);
            Assert.That(victim.HitCount, Is.EqualTo(1));
            UiEvidenceCapture.Save("Boss/ExecutionThrust.png");
            yield return Frames(7);
            Assert.That(victim.Health.IsAlive, Is.True);
            // 第 28 个模拟帧跨过 0.46 秒，LateUpdate 提交处决伤害后再读取。
            yield return Frames(2);
            Assert.That(victim.Health.IsAlive, Is.False);
            Assert.That(Attack.Exchange.Outcome, Is.EqualTo(DuelOutcome.Victory));
            yield return Frames(45);
            Assert.That(victim.HitCount, Is.EqualTo(2));
            Assert.That(Attack.IsExecuting || PlayerReceiver.IsInvulnerable, Is.False);
            yield return ReloadEncounterForTest();
            Assert.That(Attack.IsExecuting || Attack.CanExecute, Is.False);
            Assert.That(Attack.Exchange.Outcome, Is.EqualTo(DuelOutcome.Ongoing));
        }

        [UnityTest]
        public IEnumerator ExecutionRejectsBadFacingRangeAndWallThenRecoversAfterPause()
        {
            using var file = new AttackConfigFile();
            file.UseForReloads(typeof(EnemyAttackController));
            yield return OpenExecution(file, @",""execution"":{""damage"":25}");
            var enemy = EnemyAttack;
            var victim = enemy.GetComponent<DamageReceiver>();
            var center = enemy.transform.position;
            player.rotation = Quaternion.Euler(0, 55, 0);
            Assert.That(Attack.CanExecute, Is.False);
            Teleport(center + Vector3.back * 2);
            yield return Frames(2);
            Assert.That(Attack.CanExecute, Is.False);
            Teleport(center + Vector3.right * 1.4f);
            player.rotation = Quaternion.LookRotation(Vector3.left);
            yield return Frames(2);
            Assert.That(Attack.CanExecute, Is.False);
            yield return ClickLight();
            Assert.That(Attack.IsAttacking && !Attack.IsExecuting, Is.True);
            yield return WaitForAttackEnd();
            Assert.That(victim.HitCount, Is.EqualTo(2));
            Teleport(center + Vector3.back * 1.6f);
            yield return Frames(2);
            var wall = GameObject.CreatePrimitive(PrimitiveType.Cube);
            try
            {
                wall.layer = LayerMask.NameToLayer("CameraObstacle");
                wall.transform.position = center + new Vector3(0, 1, -0.8f);
                wall.transform.localScale = new Vector3(2, 2, 0.1f);
                Physics.SyncTransforms();
                Assert.That(Attack.CanExecute, Is.False);
            }
            finally { Object.Destroy(wall); }
            yield return Frames(2);
            var health = victim.Health.Current;
            yield return ClickLight();
            Assert.That(Attack.IsExecuting, Is.True);
            reader.SendMessage("OnApplicationFocus", false);
            yield return Frames(80);
            Assert.That(Attack.IsExecuting, Is.True);
            Assert.That(victim.Health.Current, Is.EqualTo(health));
            yield return ResumeAfterFocus();
            yield return Frames(32);
            Assert.That(victim.Health.Current, Is.EqualTo(health - 25));
            UiEvidenceCapture.Save("Boss/ExecutionContact.png");
            yield return Frames(40);
            Assert.That(enemy.Posture.Phase, Is.EqualTo(PosturePhase.Rising));
            Assert.That(Attack.CanExecute || Attack.IsExecuting, Is.False);
            yield return Frames(65);
            Assert.That(enemy.Posture.Phase, Is.EqualTo(PosturePhase.Stable));
            Assert.That(victim.HitCount, Is.EqualTo(3));
        }

        [UnityTest]
        public IEnumerator ExecutionInterruptedBeforeImpactReleasesBothSides()
        {
            using var file = new AttackConfigFile();
            file.UseForReloads(typeof(EnemyAttackController));
            yield return OpenExecution(file);
            var victim = EnemyAttack.GetComponent<DamageReceiver>();
            yield return ClickLight();
            Assert.That(Attack.IsExecuting, Is.True);
            EnemyAttack.enabled = false;
            yield return Frames(35);
            Assert.That(Attack.IsExecuting || PlayerReceiver.IsInvulnerable || victim.IsInvulnerable, Is.False);
            Assert.That(victim.HitCount, Is.EqualTo(1));
            Assert.That(Attack.CanExecute, Is.False);
        }
    }
}
