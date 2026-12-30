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
        private PlayerDodgeController Dodge => player.GetComponent<PlayerDodgeController>();

        [UnityTest]
        public IEnumerator DodgeWithoutDirectionBackstepsAndPreservesFacingThroughRecovery()
        {
            Teleport(new Vector3(-4, 0, -4));
            player.rotation = Quaternion.Euler(0, 90, 0);
            yield return Frames(2);
            var start = player.position;
            var facing = player.rotation;
            SetKeys(Key.LeftShift);
            yield return Frames(2);
            Assert.That(Dodge.IsDodging, Is.True);
            Assert.That(Vector3.Dot(Dodge.Direction, Vector3.left), Is.GreaterThan(0.999f));
            SetKeys();
            for (var frame = 0; frame < 40 && Dodge.Phase == DodgePhase.Moving; frame++)
                yield return null;
            Assert.That(Dodge.Phase, Is.EqualTo(DodgePhase.Recovery));
            var recoveryPosition = player.position;
            Assert.That(start.x - recoveryPosition.x, Is.EqualTo(3).Within(0.02f));
            Assert.That(Quaternion.Angle(facing, player.rotation), Is.LessThan(0.01f));
            yield return WaitForDodgeEnd();
            Assert.That(HorizontalDistance(recoveryPosition, player.position), Is.LessThan(0.001f));
            Assert.That(player.position.y, Is.EqualTo(0).Within(0.08f));
            SetKeys(Key.W);
            yield return Frames(20);
            Assert.That(motor.PlanarVelocity.magnitude, Is.GreaterThan(3));
        }

        [UnityTest]
        public IEnumerator DodgeUsesSameFrameCameraDirectionAndCommitsNormalizedDiagonal()
        {
            Teleport(new Vector3(-4, 0, -4));
            yield return Frames(2);
            var start = player.position;
            InputSystem.QueueDeltaStateEvent(mouse.delta, new Vector2(750, 0));
            SetKeys(Key.W, Key.D, Key.LeftShift, Key.LeftCtrl);
            yield return Frames(2);
            var direction = new Vector3(1, 0, -1).normalized;
            Assert.That(Vector3.Distance(Dodge.Direction, direction), Is.LessThan(0.001f));
            InputSystem.QueueDeltaStateEvent(mouse.delta, new Vector2(-375, 0));
            SetKeys(Key.S);
            yield return Frames(2);
            Assert.That(Vector3.Distance(Dodge.Direction, direction), Is.LessThan(0.001f));
            SetKeys();
            yield return WaitForDodgeEnd();
            Assert.That(Vector3.Distance(Vector3.ProjectOnPlane(player.position - start, Vector3.up), direction * 3),
                Is.LessThan(0.02f));
            Assert.That(Vector3.Dot(player.forward, direction), Is.GreaterThan(0.99f));
        }

        [UnityTest]
        public IEnumerator LockedLateralDodgeAndBackstepKeepTargetFacing()
        {
            yield return PressLock();
            yield return Frames(30);
            var target = Lock.CurrentTarget;
            var start = player.position;
            SetKeys(Key.D, Key.LeftShift);
            yield return Frames(2);
            Assert.That(Dodge.IsDodging, Is.True);
            SetKeys();
            yield return WaitForDodgeEnd();
            Assert.That(player.position.x - start.x, Is.EqualTo(3).Within(0.03f));
            Assert.That(Lock.CurrentTarget, Is.EqualTo(target));
            Assert.That(Vector3.Dot(player.forward,
                Vector3.ProjectOnPlane(target.AimPosition - player.position, Vector3.up).normalized), Is.GreaterThan(0.99f));
            PlayerReceiver.Health.ResetForEncounter();
            var backward = -player.forward;
            start = player.position;
            SetKeys(Key.LeftShift);
            yield return Frames(2);
            Assert.That(Vector3.Dot(Dodge.Direction, backward), Is.GreaterThan(0.999f));
            SetKeys();
            yield return WaitForDodgeEnd();
            Assert.That(HorizontalDistance(start, player.position), Is.EqualTo(3).Within(0.02f));
            Assert.That(Lock.CurrentTarget, Is.EqualTo(target));
        }

        [UnityTest]
        public IEnumerator DodgeRejectsAirAttackChargeAndStunButWinsLegalSimultaneousAttack()
        {
            Teleport(new Vector3(-4, 3, -4));
            // 传送后先让 CharacterController 更新接地结果，避免沿用传送前的碰撞快照。
            yield return Frames(2);
            Assert.That(controller.isGrounded, Is.False);
            SetKeys(Key.LeftShift);
            yield return Frames(2);
            Assert.That(Dodge.IsDodging, Is.False);
            SetKeys();
            Teleport(new Vector3(-4, 0, -4));
            yield return Frames(2);
            SetKeys(Key.LeftShift);
            InputSystem.QueueStateEvent(mouse, new MouseState().WithButton(MouseButton.Left).WithButton(MouseButton.Right));
            yield return Frames(2);
            Assert.That(Dodge.IsDodging && !Attack.IsAttacking, Is.True);
            SetKeys();
            yield return WaitForDodgeEnd();
            yield return Frames(20);
            Assert.That(Attack.IsAttacking, Is.False, "闪避期间攻击输入不能延迟触发。");
            InputSystem.QueueStateEvent(mouse, new MouseState());
            yield return Frames(2);
            Assert.That(Attack.IsAttacking, Is.False);
            yield return ClickLight();
            SetKeys(Key.LeftShift);
            yield return Frames(2);
            Assert.That(Attack.IsAttacking && !Dodge.IsDodging, Is.True);
            SetKeys();
            yield return WaitForAttackEnd();
            yield return HoldHeavy();
            SetKeys(Key.LeftShift);
            yield return Frames(2);
            Assert.That(Attack.IsCharging && !Dodge.IsDodging, Is.True);
            SetKeys();
            PlayerReceiver.TryReceiveDamage(10);
            SetKeys(Key.LeftShift);
            yield return Frames(2);
            Assert.That(HitReaction.IsStunned && !Dodge.IsDodging, Is.True);
            yield return Frames(50);
            Assert.That(Dodge.IsDodging || Attack.IsAttacking, Is.False);
        }

        [UnityTest]
        public IEnumerator DodgeHoldDoesNotRepeatAndCooldownPressIsDiscarded()
        {
            Teleport(new Vector3(-4, 0, 0));
            yield return Frames(2);
            var start = player.position;
            SetKeys(Key.LeftShift);
            yield return Frames(100);
            Assert.That(Dodge.IsDodging, Is.False);
            Assert.That(HorizontalDistance(start, player.position), Is.EqualTo(3).Within(0.02f));
            SetKeys();
            yield return Frames(2);
            SetKeys(Key.LeftShift);
            yield return Frames(2);
            Assert.That(Dodge.IsDodging, Is.True);
            SetKeys();
            yield return WaitForDodgeEnd();
            Assert.That(Dodge.CooldownRemaining, Is.GreaterThan(0));
            start = player.position;
            SetKeys(Key.LeftShift);
            yield return Frames(40);
            Assert.That(Dodge.IsDodging, Is.False);
            Assert.That(HorizontalDistance(start, player.position), Is.LessThan(0.001f));
            SetKeys();
            yield return Frames(2);
            SetKeys(Key.LeftShift);
            yield return Frames(2);
            Assert.That(Dodge.IsDodging, Is.True);
        }

        [UnityTest]
        public IEnumerator DodgeStopsAtWallAndTargetWithoutSinking()
        {
            Teleport(new Vector3(8.7f, 0, 0));
            yield return Frames(2);
            SetKeys(Key.D, Key.LeftShift);
            yield return Frames(2);
            SetKeys();
            yield return WaitForDodgeEnd();
            Assert.That(player.position.x, Is.InRange(9.5f, 9.75f));
            Assert.That(player.position.y, Is.EqualTo(0).Within(0.08f));
            PlayerReceiver.Health.ResetForEncounter();
            Teleport(new Vector3(0, 0, 3.6f));
            yield return Frames(2);
            SetKeys(Key.W, Key.LeftShift);
            yield return Frames(2);
            SetKeys();
            yield return WaitForDodgeEnd();
            Assert.That(player.position.z, Is.InRange(4.1f, 4.5f));
            Assert.That(motor.IsGrounded, Is.True);
        }

        [UnityTest]
        public IEnumerator LiveEnemyHitAfterInvulnerabilityDamagesAndInterruptsDodge()
        {
            Teleport(new Vector3(0, 0, 3.6f));
            yield return Frames(2);
            EnemyAttack.enabled = true;
            yield return WaitForEnemyPhase(AttackPhase.Windup);
            // 提前发动，使敌人命中发生在无敌窗口结束后，继续验证闪避收尾可受击。
            for (var frame = 0; frame < 60 && EnemyAttack.Elapsed < EnemyAttack.Definition.Windup - 0.32f; frame++)
                yield return null;
            SetKeys(Key.W, Key.LeftShift);
            yield return Frames(2);
            Assert.That(Dodge.IsDodging, Is.True);
            SetKeys();
            yield return WaitForLivePlayerHits(1);
            Assert.That(PlayerReceiver.Health.Current, Is.EqualTo(90));
            Assert.That(HitReaction.IsStunned, Is.True);
            Assert.That(Dodge.IsDodging, Is.False);
            Assert.That(Dodge.FrameDisplacement, Is.EqualTo(Vector3.zero));
            var stopped = player.position;
            yield return Frames(8);
            Assert.That(HorizontalDistance(stopped, player.position), Is.LessThan(0.001f));
        }

        [UnityTest]
        public IEnumerator FocusFreezesDodgeAndDisableStillCancelsIt()
        {
            SetKeys(Key.LeftShift);
            yield return Frames(2);
            Assert.That(Dodge.IsDodging, Is.True);
            reader.SendMessage("OnApplicationFocus", false);
            var stopped = player.position;
            Assert.That(Dodge.IsDodging, Is.True);
            yield return Frames(30);
            Assert.That(HorizontalDistance(stopped, player.position), Is.LessThan(0.001f));
            yield return ResumeAfterFocus();
            yield return Frames(60);
            Assert.That(Dodge.IsDodging || Attack.IsAttacking, Is.False);
            Assert.That(HorizontalDistance(stopped, player.position), Is.GreaterThan(0.1f));
            SetKeys();
            yield return Frames(2);
            SetKeys(Key.LeftShift);
            yield return Frames(2);
            Assert.That(Dodge.IsDodging, Is.True);
            Dodge.enabled = false;
            stopped = player.position;
            yield return Frames(30);
            Dodge.enabled = true;
            yield return Frames(30);
            Assert.That(Dodge.IsDodging, Is.False);
            Assert.That(HorizontalDistance(stopped, player.position), Is.LessThan(0.001f));
        }

        [UnityTest]
        public IEnumerator DeathAndEncounterResetClearDodgeAndCooldown()
        {
            SetKeys(Key.LeftShift);
            yield return Frames(2);
            Assert.That(Dodge.IsDodging, Is.True);
            PlayerReceiver.TryReceiveDamage(100);
            Assert.That(Dodge.IsDodging || motor.enabled, Is.False);
            var stopped = player.position;
            SetKeys();
            yield return Frames(4);
            Assert.That(HorizontalDistance(stopped, player.position), Is.LessThan(0.001f));
            PlayerReceiver.Health.ResetForEncounter();
            Assert.That(Dodge.CooldownRemaining, Is.Zero);
            yield return Frames(2);
            SetKeys(Key.LeftShift);
            yield return Frames(2);
            Assert.That(Dodge.IsDodging, Is.True);
            yield return ReloadEncounterForTest();
            AssertRestoredEncounter();
            Assert.That(Dodge.IsDodging, Is.False);
            Assert.That(Dodge.CooldownRemaining, Is.Zero);
        }

        [UnityTest]
        public IEnumerator DodgeDistanceMatchesThirtySixtyOneTwentyAndLargeTimeSteps()
        {
            foreach (var step in new[] { 1f / 30, 1f / 60, 1f / 120, 1f })
            {
                Time.captureDeltaTime = step;
                SetKeys();
                PlayerReceiver.Health.ResetForEncounter();
                Teleport(new Vector3(-4, 0, -4));
                yield return Frames(2);
                var start = player.position;
                SetKeys(Key.LeftShift);
                yield return Frames(2);
                SetKeys();
                yield return WaitForDodgeEnd();
                var distance = HorizontalDistance(start, player.position);
                Debug.Log($"[Dodge] simulated step={step:F6}s, distance={distance:F6}m");
                Assert.That(distance, Is.EqualTo(3).Within(0.02f));
                Assert.That(player.position.y, Is.EqualTo(0).Within(0.08f));
            }
        }

        [UnityTest]
        public IEnumerator DodgeDoesNotResetOrExtendNaturalComboContinuation()
        {
#if UNITY_EDITOR
            // 保留旧规则的覆盖：关闭额外续势时仍只使用自然期限。
            var settings = new UnityEditor.SerializedObject(Attack);
            settings.FindProperty("dodgeContinuationWindow").floatValue = 0;
            settings.ApplyModifiedPropertiesWithoutUndo();
#endif
            yield return ClickLight();
            yield return WaitForAttackEnd();
            Assert.That(Attack.Combo.NextIndex, Is.EqualTo(1));
            SetKeys(Key.LeftShift);
            yield return Frames(2);
            Assert.That(Dodge.IsDodging, Is.True);
            Assert.That(Attack.Combo.NextIndex, Is.EqualTo(1), "闪避发动本身不能清除尚未到期的连段。");
            SetKeys();
            yield return WaitForDodgeEnd();
            Assert.That(Attack.Combo.NextIndex, Is.Zero, "关闭额外续势时，闪避过程不能暂停自然连段期限。");
            yield return ClickLight();
            Assert.That(Attack.CurrentAttackIndex, Is.Zero);
        }

        private IEnumerator WaitForDodgeEnd()
        {
            for (var frame = 0; frame < 180 && Dodge.IsDodging; frame++)
                yield return null;
            Assert.That(Dodge.IsDodging, Is.False, "闪避应在有限游戏时间内结束。");
        }
    }
}
