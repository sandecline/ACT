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
        private IEnumerator ForceGrab(AttackConfigFile file, int damage = 28)
        {
            Time.captureDeltaTime = 1f / 60;
            yield return ForceThird(file, BossStrike.Grab, Vector3.back * 1.25f,
                @",""shoulder"":{""weight"":0},""grab"":{""weight"":1,""attack"":{""damage"":" + damage + "}}");
            Assert.That(EnemyAttack.CanIaiCounter, Is.False);
            Assert.That(PlayerReceiver.TotalDamage, Is.EqualTo(22));
        }

        private IEnumerator WaitForGrab()
        {
            for (var i = 0; i < 90 && !Attack.IsGrabbed; i++) yield return null;
            Assert.That(Attack.IsGrabbed, Is.True);
        }

        [UnityTest]
        public IEnumerator BossGrabBypassesGuardLocksPairAndSlamsOnce()
        {
            using var file = new AttackConfigFile();
            file.UseForReloads(typeof(EnemyAttackController));
            yield return ForceGrab(file);
            var enemy = EnemyAttack;
            var floor = player.position.y;
            SetKeys(Key.F);
            yield return Frames(30);
            UiEvidenceCapture.Save("Boss/GrabWindup.png");
            yield return WaitForGrab();
            Assert.That(Attack.Defense.IsGuarding || Attack.Defense.IsParrying, Is.False);
            SetKeys(Key.LeftShift, Key.R, Key.W);
            yield return ClickLight();
            yield return Frames(18);
            SetKeys();
            Assert.That(Attack.IsAttacking || Attack.Healing.Active, Is.False);
            Assert.That(player.position.y - floor, Is.GreaterThan(0.3f));
            Assert.That(PlayerReceiver.HitCount, Is.EqualTo(2));
            UiEvidenceCapture.Save("Boss/GrabLift.png");
            reader.SendMessage("OnApplicationFocus", false);
            yield return Frames(50);
            Assert.That(Attack.IsGrabbed && !enemy.Grab.Landed, Is.True);
            yield return ResumeAfterFocus();
            yield return Frames(23);
            Assert.That(enemy.Grab.Landed && Attack.IsGrabbed, Is.True);
            Assert.That(PlayerReceiver.TotalDamage, Is.EqualTo(50));
            Assert.That(player.position.y, Is.EqualTo(floor).Within(0.06f));
            UiEvidenceCapture.Save("Boss/GrabDown.png");
            yield return Frames(60);
            Assert.That(Attack.IsGrabbed || PlayerReceiver.IsInvulnerable, Is.False);
            Assert.That(PlayerReceiver.HitCount, Is.EqualTo(3));
            Assert.That(enemy.AttackSequence, Is.EqualTo(3));
            yield return WaitForEnemyPhase(AttackPhase.Windup);
            Assert.That(enemy.CurrentStrike, Is.Not.EqualTo(BossStrike.Grab));
        }

        [UnityTest]
        public IEnumerator BossGrabMissAndDodgeLeaveFullRecovery()
        {
            using var file = new AttackConfigFile();
            file.UseForReloads(typeof(EnemyAttackController));
            foreach (var evade in new[] { false, true })
            {
                yield return ForceGrab(file);
                var enemy = EnemyAttack;
                if (evade)
                {
                    for (var i = 0; i < 60 && enemy.Elapsed < enemy.Timing.Windup - 0.1f; i++) yield return null;
                    SetKeys(Key.LeftShift);
                    yield return Frames(2);
                    SetKeys();
                }
                else Teleport(enemy.transform.position + Vector3.right * 2);
                yield return WaitForEnemyPhase(AttackPhase.Recovery);
                yield return Frames(40);
                Assert.That(enemy.Phase, Is.EqualTo(AttackPhase.Recovery));
                Assert.That(Attack.IsGrabbed, Is.False);
                Assert.That(PlayerReceiver.HitCount, Is.EqualTo(2));
            }
        }

        [UnityTest]
        public IEnumerator BossGrabInterruptDeathAndRestartReleaseBothSides()
        {
            using var file = new AttackConfigFile();
            file.UseForReloads(typeof(EnemyAttackController));
            yield return ForceGrab(file);
            var floor = player.position.y;
            yield return WaitForGrab();
            yield return Frames(20);
            EnemyAttack.enabled = false;
            yield return Frames(30);
            Assert.That(Attack.IsGrabbed || PlayerReceiver.IsInvulnerable, Is.False);
            Assert.That(player.position.y, Is.EqualTo(floor).Within(0.06f));
            Assert.That(PlayerReceiver.HitCount, Is.EqualTo(2));
            yield return ForceGrab(file, 99);
            yield return WaitForGrab();
            yield return Frames(43);
            Assert.That(PlayerReceiver.Health.IsAlive || Attack.IsGrabbed, Is.False);
            Assert.That(Attack.Exchange.Outcome, Is.EqualTo(DuelOutcome.Defeat));
            Assert.That(PlayerReceiver.HitCount, Is.EqualTo(3));
            yield return ReloadEncounterForTest();
            Assert.That(Attack.IsGrabbed || PlayerReceiver.IsInvulnerable, Is.False);
            Assert.That(EnemyAttack.AttackSequence, Is.Zero);
        }
    }
}
