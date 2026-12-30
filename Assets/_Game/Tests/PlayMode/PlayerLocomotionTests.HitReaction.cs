using System.Collections;
using NUnit.Framework;
using UnityARPG.Combat;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.TestTools;

namespace UnityARPG.Tests
{
    public partial class PlayerLocomotionTests
    {
        private PlayerHitReaction HitReaction => player.GetComponent<PlayerHitReaction>();

        [UnityTest]
        public IEnumerator EnemyHitInterruptsChargeFlashesPlayerAndKeepsLockAndEnemyActive()
        {
            yield return PressLock();
            Teleport(new Vector3(0, 0, 3.6f));
            var renderer = player.Find("Visual/Capsule").GetComponent<Renderer>();
            var material = renderer.sharedMaterial;
            var originalColor = material.GetColor("_BaseColor");
            EnemyAttack.enabled = true;
            yield return WaitForEnemyPhase(AttackPhase.Windup);
            yield return HoldHeavy();
            for (var frame = 0; frame < 90 && PlayerReceiver.HitCount == 0; frame++)
                yield return null;
            Assert.That(PlayerReceiver.Health.Current, Is.EqualTo(90));
            Assert.That(HitReaction.IsStunned, Is.True);
            Assert.That(Attack.IsAttacking, Is.False);
            Assert.That(Attack.BufferedAttack, Is.EqualTo(AttackKind.None));
            Assert.That(Lock.CurrentTarget, Is.EqualTo(Target("TargetCenter")));
            Assert.That(reader.IsGameplayActive && EnemyAttack.IsAttacking, Is.True,
                "受击不能调用全局输入失效去停掉敌人或解除锁定。");
            Assert.That(Vector4.Distance(PlayerFlashColor(), originalColor), Is.GreaterThan(0.1f));
            Assert.That(renderer.sharedMaterial, Is.SameAs(material));
            Assert.That(material.GetColor("_BaseColor"), Is.EqualTo(originalColor));
            yield return Frames(30);
            Assert.That(HitReaction.IsStunned || Attack.IsAttacking, Is.False);
            AssertPlayerColorRestored();
            yield return ReleaseHeavy();
            Assert.That(Attack.IsAttacking, Is.False, "受击前按住的重击松开不能补发。");
            EnemyAttack.enabled = false;
            yield return ClickLight();
            Assert.That(Attack.CurrentAttackIndex, Is.Zero);
        }

        [UnityTest]
        public IEnumerator HitStunStopsHorizontalMotionAndTurningButKeepsGravity()
        {
            Teleport(new Vector3(-6, 3, -6));
            SetKeys(Key.D, Key.LeftCtrl);
            yield return Frames(8);
            Assert.That(motor.PlanarVelocity.magnitude, Is.GreaterThan(0));
            PlayerReceiver.TryReceiveDamage(10);
            var position = player.position;
            var facing = player.rotation;
            Assert.That(motor.PlanarVelocity, Is.EqualTo(Vector3.zero));
            SetKeys(Key.A);
            yield return Frames(10);
            Assert.That(HitReaction.IsStunned, Is.True);
            Assert.That(HorizontalDistance(position, player.position), Is.LessThan(0.001f));
            Assert.That(player.position.y, Is.LessThan(position.y - 0.1f));
            Assert.That(Quaternion.Angle(facing, player.rotation), Is.LessThan(0.01f));
            yield return Frames(30);
            Assert.That(HitReaction.IsStunned, Is.False);
            Assert.That(HorizontalDistance(position, player.position), Is.GreaterThan(0.5f));
            Assert.That(Quaternion.Angle(facing, player.rotation), Is.GreaterThan(20));
        }

        [UnityTest]
        public IEnumerator HitClearsBufferedComboAndDiscardsInputsDuringStun()
        {
            yield return ClickLight();
            yield return WaitForRecoveryTail();
            yield return ClickLight();
            Assert.That(Attack.HasBufferedLight, Is.True);
            PlayerReceiver.TryReceiveDamage(10);
            Assert.That(Attack.IsAttacking || Attack.HasBufferedLight, Is.False);
            InputSystem.QueueStateEvent(mouse, new MouseState().WithButton(MouseButton.Left).WithButton(MouseButton.Right));
            yield return Frames(40);
            Assert.That(HitReaction.IsStunned || Attack.IsAttacking, Is.False,
                "硬直中的按下不能缓存，持续按住不能在结束时自动出招。");
            InputSystem.QueueStateEvent(mouse, new MouseState());
            yield return Frames(3);
            Assert.That(Attack.IsAttacking, Is.False);
            yield return ClickLight();
            Assert.That(Attack.CurrentAttackIndex, Is.Zero);
        }

        [UnityTest]
        public IEnumerator RepeatedHitsRefreshStunWithoutAddingDurationsOrInvulnerability()
        {
            PlayerReceiver.TryReceiveDamage(10);
            yield return Frames(12);
            var remaining = HitReaction.Remaining;
            Assert.That(remaining, Is.GreaterThan(0).And.LessThan(0.2f));
            Assert.That(PlayerReceiver.TryReceiveDamage(0), Is.False);
            Assert.That(PlayerReceiver.TryReceiveDamage(float.NaN), Is.False);
            Assert.That(HitReaction.Remaining, Is.EqualTo(remaining));
            Assert.That(PlayerReceiver.TryReceiveDamage(10), Is.True);
            Assert.That(PlayerReceiver.Health.Current, Is.EqualTo(80));
            Assert.That(HitReaction.Remaining, Is.EqualTo(HitReaction.StunDuration).Within(0.0001f));
            yield return Frames(12);
            Assert.That(HitReaction.IsStunned, Is.True);
            yield return Frames(12);
            Assert.That(HitReaction.IsStunned, Is.False);
        }

        [UnityTest]
        public IEnumerator DeathDuringStunCannotRestoreDeadControlsAndIndividualResetClearsState()
        {
            PlayerReceiver.TryReceiveDamage(10);
            Assert.That(HitReaction.IsStunned, Is.True);
            PlayerReceiver.TryReceiveDamage(100);
            Assert.That(HitReaction.IsStunned, Is.False);
            Assert.That(HitReaction.Remaining, Is.Zero);
            AssertPlayerColorRestored();
            yield return Frames(40);
            Assert.That(reader.IsGameplayActive || motor.enabled || Attack.enabled || controller.enabled, Is.False);
            PlayerReceiver.Health.ResetForEncounter();
            yield return Frames(2);
            Assert.That(HitReaction.IsStunned, Is.False);
            Assert.That(reader.IsGameplayActive && motor.enabled && Attack.enabled, Is.True);
            PlayerReceiver.TryReceiveDamage(10);
            Assert.That(HitReaction.IsStunned, Is.True);
            PlayerReceiver.Health.ResetForEncounter();
            Assert.That(HitReaction.Remaining, Is.Zero);
            AssertPlayerColorRestored();
            yield return ClickLight();
            Assert.That(Attack.IsAttacking, Is.True);
        }

        [UnityTest]
        public IEnumerator FocusPreservesStunWhileDisableClearsItWithoutAttackReplay()
        {
            yield return HoldHeavy();
            PlayerReceiver.TryReceiveDamage(10);
            reader.SendMessage("OnApplicationFocus", false);
            var remaining = HitReaction.Remaining;
            yield return Frames(45);
            Assert.That(HitReaction.IsStunned, Is.True);
            Assert.That(HitReaction.Remaining, Is.EqualTo(remaining));
            InputSystem.QueueStateEvent(mouse, new MouseState());
            yield return ResumeAfterFocus();
            yield return Frames(24);
            AssertPlayerColorRestored();
            Assert.That(Attack.IsAttacking, Is.False);
            PlayerReceiver.TryReceiveDamage(10);
            player.gameObject.SetActive(false);
            Assert.That(HitReaction.Remaining, Is.Zero);
            AssertPlayerColorRestored();
            player.gameObject.SetActive(true);
            reader.SendMessage("OnApplicationFocus", true);
            yield return Capture();
            Assert.That(HitReaction.IsStunned || Attack.IsAttacking, Is.False);
            yield return ClickLight();
            Assert.That(Attack.IsAttacking, Is.True);
        }

        [UnityTest]
        public IEnumerator ResetDuringStunRestoresLifeMotionAndDefaultEnemy()
        {
            Teleport(new Vector3(2, 0, 0));
            PlayerReceiver.TryReceiveDamage(10);
            Assert.That(HitReaction.IsStunned, Is.True);
            yield return ReloadEncounterForTest();
            AssertRestoredEncounter();
            Assert.That(HitReaction.IsStunned, Is.False);
            Assert.That(EnemyAttack.enabled, Is.True);
            AssertPlayerColorRestored();
            reader.SendMessage("OnApplicationFocus", true);
            yield return Capture();
            SetKeys(Key.D);
            yield return Frames(30);
            Assert.That(motor.PlanarVelocity.magnitude, Is.GreaterThan(3));
        }

        [UnityTest]
        public IEnumerator HitStunDurationUsesGameTimeAtThirtySixtyAndOneTwentySteps()
        {
            foreach (var step in new[] { 1f / 30, 1f / 60, 1f / 120 })
            {
                Time.captureDeltaTime = step;
                yield return Frames(2);
                PlayerReceiver.Health.ResetForEncounter();
                var start = Time.time;
                PlayerReceiver.TryReceiveDamage(10);
                for (var frame = 0; frame < 100 && HitReaction.IsStunned; frame++)
                    yield return null;
                Assert.That(HitReaction.IsStunned, Is.False);
                Assert.That(Time.time - start, Is.InRange(HitReaction.StunDuration - 0.0001f,
                    HitReaction.StunDuration + step + 0.002f));
            }
        }

        private Color PlayerFlashColor()
        {
            var properties = new MaterialPropertyBlock();
            player.Find("Visual/Capsule").GetComponent<Renderer>().GetPropertyBlock(properties);
            return properties.GetColor("_BaseColor");
        }

        private void AssertPlayerColorRestored()
        {
            var renderer = player.Find("Visual/Capsule").GetComponent<Renderer>();
            // 尚未闪色时没有属性覆盖，Renderer 直接使用共享材质。
            var properties = new MaterialPropertyBlock();
            renderer.GetPropertyBlock(properties);
            if (properties.isEmpty) return;
            Assert.That(Vector4.Distance(properties.GetColor("_BaseColor"), renderer.sharedMaterial.GetColor("_BaseColor")),
                Is.LessThan(0.00001f));
        }
    }
}
