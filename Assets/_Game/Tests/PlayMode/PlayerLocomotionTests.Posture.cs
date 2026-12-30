using System.Collections;
using System.Text.RegularExpressions;
using NUnit.Framework;
using UnityARPG.Combat;
using UnityARPG.Enemy;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace UnityARPG.Tests
{
    public partial class PlayerLocomotionTests
    {
        [UnityTest]
        public IEnumerator PostureEqualImpactKeepsEnemyWindupButHigherImpactInterrupts()
        {
            using var file = new AttackConfigFile();
            file.UseForReloads();
            foreach (var level in new[] { 1, 2 })
            {
                file.WriteGroup("{\"light1\":{\"impactLevel\":" + level + "}}", "{}",
                    @"{""windup"":0.65,""windupResistance"":1}");
                yield return ReloadForAttackConfig();
                EnemyAttack.enabled = true;
                yield return WaitForEnemyPhase(AttackPhase.Windup);
                yield return ClickLight();
                yield return WaitForCancelElapsed(Attack.Timing.Windup);
                yield return Frames(2);
                Assert.That(EnemyAttack.GetComponent<ActorHealth>().Current, Is.EqualTo(90));
                Assert.That(EnemyAttack.Posture.Current, Is.EqualTo(245));
                Assert.That(EnemyAttack.IsAttacking, Is.EqualTo(level == 1));
                Assert.That(EnemyAttack.IsStunned, Is.EqualTo(level == 2));
                EnemyAttack.enabled = false;
            }
        }

        [UnityTest]
        public IEnumerator PostureBreakOverridesResistanceAndRecoversAfterThreePhases()
        {
            using var file = new AttackConfigFile();
            file.UseForReloads();
            file.WriteGroup("{}", "{}", @"{""windupResistance"":99,""posture"":{""maximum"":5,
                ""staggerTime"":0.125,""vulnerableTime"":0.25,""riseTime"":0.125}}");
            yield return ReloadForAttackConfig();
            Time.captureDeltaTime = 1f / 64;
            yield return PressLock();
            Assert.That(Lock.CurrentTarget, Is.EqualTo(Target("TargetCenter")));
            EnemyAttack.enabled = true;
            yield return WaitForEnemyPhase(AttackPhase.Windup);
            yield return ClickLight();
            var posture = EnemyAttack.Posture;
            for (var i = 0; i < 35 && !posture.IsBroken; i++) yield return null;
            Assert.That(posture.Phase, Is.EqualTo(PosturePhase.Staggering));
            Assert.That(posture.Current, Is.Zero);
            Assert.That(EnemyAttack.IsAttacking || EnemyAttack.IsStunned, Is.False);
            yield return Frames(9);
            Assert.That(posture.Phase, Is.EqualTo(PosturePhase.Vulnerable));
            Assert.That(HudPart<Text>("PostureTitle").text, Does.Contain("破势"));
            Assert.That(HudFill("PostureFill"), Is.Zero);
            UiEvidenceCapture.Save("Combat/PostureBreak.png");
            yield return Frames(16);
            Assert.That(posture.Phase, Is.EqualTo(PosturePhase.Rising));
            yield return Frames(8);
            Assert.That(posture.Phase, Is.EqualTo(PosturePhase.Stable));
            Assert.That(posture.Current, Is.EqualTo(5));
            Assert.That(PlayerReceiver.TotalDamage, Is.Zero);
        }

        [UnityTest]
        public IEnumerator PostureParryRemovesTwentyOnlyOnceAndResetRestoresBalance()
        {
            Teleport(new Vector3(0, 0, 3.6f));
            EnemyAttack.enabled = true;
            yield return WaitForEnemyPhase(AttackPhase.Windup);
            for (var i = 0; i < 120 && EnemyAttack.Elapsed < EnemyAttack.Timing.Windup - 0.07f; i++) yield return null;
            yield return TapParry();
            yield return WaitForEnemyEnd();
            Assert.That(Attack.Defense.SuccessfulParries, Is.EqualTo(1));
            Assert.That(EnemyAttack.Posture.Current, Is.EqualTo(230));
            Assert.That(EnemyAttack.GetComponent<ActorHealth>().Current, Is.EqualTo(100));
            EnemyAttack.GetComponent<ActorHealth>().ResetForEncounter();
            Assert.That(EnemyAttack.Posture.Current, Is.EqualTo(250));
        }

        [UnityTest]
        public IEnumerator PostureRecoveryUsesHealthBandsAndWaitsForDelay()
        {
            using var file = new AttackConfigFile();
            file.UseForReloads();
            file.WriteGroup(@"{""light1"":{""postureDamage"":40}}", "{}",
                @"{""detectionRange"":0.1,""posture"":{""delay"":0.25,""recovery"":10}}");
            foreach (var healthLoss in new[] { 0, 25, 50, 75 })
            {
                yield return ReloadForAttackConfig();
                Time.captureDeltaTime = 1f / 64;
                var receiver = EnemyAttack.GetComponent<DamageReceiver>();
                if (healthLoss != 0) receiver.TryReceiveDamage(healthLoss);
                EnemyAttack.enabled = true;
                yield return ClickLight();
                yield return WaitForCancelElapsed(Attack.Timing.Windup);
                yield return Frames(16);
                Assert.That(EnemyAttack.Posture.Current, Is.EqualTo(210).Within(0.002f));
                yield return Frames(32);
                var expected = 210 + (5 - healthLoss / 25);
                Assert.That(EnemyAttack.Posture.Current, Is.EqualTo(expected).Within(0.002f));
            }
        }

        [UnityTest]
        public IEnumerator ImpactChargedThrustResistsOnlyDuringActiveAndStillTakesDamage()
        {
            Teleport(new Vector3(-4, 0, -4));
            yield return Frames(2);
            yield return HoldHeavy();
            yield return WaitForFullCharge();
            yield return ReleaseHeavy();
            yield return WaitForCancelElapsed(Attack.Timing.Windup);
            Assert.That(Attack.Phase, Is.EqualTo(AttackPhase.Active));
            Assert.That(StrikeFrom(0), Is.True);
            Assert.That(Attack.IsAttacking && !HitReaction.IsStunned, Is.True);
            Assert.That(PlayerReceiver.TotalDamage, Is.EqualTo(10));
            yield return WaitForRecoveryTail();
            Assert.That(StrikeFrom(0), Is.True);
            Assert.That(!Attack.IsAttacking && HitReaction.IsStunned, Is.True);
            Assert.That(PlayerReceiver.TotalDamage, Is.EqualTo(20));
        }

        [UnityTest]
        public IEnumerator PostureLethalHitBeatsBreakAndInvalidConfigurationFallsBack()
        {
            using var file = new AttackConfigFile();
            file.UseForReloads();
            file.WriteGroup(@"{""light1"":{""damage"":100}}", "{}", @"{""posture"":{""maximum"":1}}");
            yield return ReloadForAttackConfig();
            var version = Attack.ConfigVersion;
            EnemyAttack.enabled = true;
            yield return ClickLight();
            yield return WaitForAttackEnd();
            Assert.That(EnemyAttack.GetComponent<ActorHealth>().IsAlive, Is.False);
            Assert.That(EnemyAttack.Posture.IsBroken, Is.False);
            file.WriteGroup("{}", "{}", @"{""posture"":{""maximum"":0}}");
            LogAssert.Expect(LogType.Warning, new Regex(@"上一次有效配置.*posture.maximum"));
            yield return ReloadForAttackConfig();
            Assert.That(Attack.ConfigVersion, Is.EqualTo(version));
            file.Write(@"{""light1"":{""impactLevel"":0.5}}");
            LogAssert.Expect(LogType.Warning, new Regex(@"上一次有效配置.*impactLevel"));
            yield return ReloadForAttackConfig();
            Assert.That(Attack.ConfigVersion, Is.EqualTo(version));
        }
    }
}
