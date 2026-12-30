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
        [UnityTest]
        public IEnumerator ActionPermissionDirectCancelCannotBypassMovementOrLoseBuffer()
        {
            Teleport(new Vector3(-4, 0, -4));
            yield return Frames(2);
            yield return ClickLight();
            Assert.That(Dodge.StartBlockReason, Is.EqualTo(ActionBlockReason.AttackLocked));
            yield return WaitForRecoveryTail();
            yield return ClickLight();
            Assert.That(Attack.CanCancelIntoDodge && Attack.HasBufferedLight, Is.True);
            motor.enabled = false;
            Assert.That(Dodge.StartBlockReason, Is.EqualTo(ActionBlockReason.MovementUnavailable));
            Assert.That(Attack.TryCancelIntoDodge(), Is.False);
            Assert.That(Attack.HasBufferedLight && Attack.IsAttacking, Is.True);
            Assert.That(Attack.Combo.DodgePreservationUsed, Is.False);
            motor.enabled = true;
            Assert.That(Dodge.StartBlockReason, Is.EqualTo(ActionBlockReason.None));
            yield return WaitForAttackIndex(1);
            Assert.That(PlayerReceiver.TryReceiveDamage(1), Is.True);
            Assert.That(Dodge.StartBlockReason, Is.EqualTo(ActionBlockReason.Stunned));
            Assert.That(Attack.IsAttacking || Attack.HasBufferedLight || Dodge.IsDodging, Is.False);
            Assert.That(Attack.Combo.NextIndex, Is.Zero);
        }

        [UnityTest]
        public IEnumerator ActionPermissionAirborneDodgeFallsThroughToOneHeavy()
        {
            Teleport(new Vector3(-4, 2, -4));
            yield return Frames(2);
            Assert.That(controller.isGrounded, Is.False);
            SetKeys(Key.LeftShift);
            InputSystem.QueueStateEvent(mouse, new MouseState().WithButton(MouseButton.Left).WithButton(MouseButton.Right));
            yield return Frames(2);
            Assert.That(Attack.IsCharging, Is.True);
            Assert.That(Dodge.IsDodging, Is.False);
            yield return ReleaseHeavy();
            Assert.That(Attack.CurrentKind, Is.EqualTo(AttackKind.Heavy));
            Assert.That(Attack.BufferedAttack, Is.EqualTo(AttackKind.None));
            yield return WaitForAttackEnd();
            yield return Frames(4);
            Assert.That(controller.isGrounded, Is.True);
            Assert.That(Dodge.IsDodging || Attack.IsAttacking, Is.False, "落地后不能补发先前拒绝的闪避或轻击。");
            SetKeys();
        }

        [UnityTest]
        public IEnumerator ActionPermissionCooldownDoesNotSwallowLightOrReplayDodge()
        {
            Teleport(new Vector3(-4, 0, -4));
            yield return Frames(2);
            SetKeys(Key.LeftShift);
            yield return Frames(2);
            Assert.That(Dodge.IsDodging, Is.True);
            SetKeys();
            yield return WaitForDodgeEnd();
            Assert.That(Dodge.CooldownRemaining, Is.GreaterThan(0));
            SetKeys(Key.LeftShift);
            yield return ClickLight();
            Assert.That(Attack.CurrentAttackIndex, Is.Zero);
            yield return WaitForAttackEnd();
            Assert.That(Dodge.IsDodging, Is.False, "冷却时拒绝的按下不能在后摇取消窗内补发。");
            Assert.That(Attack.Combo.DodgePreservationUsed, Is.False);
            SetKeys();
            yield return Frames(2);
            SetKeys(Key.LeftShift);
            yield return Frames(2);
            Assert.That(Dodge.IsDodging && Attack.Combo.DodgePreservationUsed, Is.True);
            SetKeys();
        }

        [UnityTest]
        public IEnumerator ActionPermissionGameplayBlockClearsBothActionsAndRequiresNewPress()
        {
            Teleport(new Vector3(-4, 0, -4));
            yield return Frames(2);
            yield return ClickLight();
            yield return ClickLight();
            Assert.That(Attack.HasBufferedLight, Is.True);
            reader.SetGameplayBlocked(true);
            Assert.That(Attack.IsAttacking || Attack.HasBufferedLight, Is.False);
            Assert.That(Attack.Combo.NextIndex, Is.Zero);
            SetKeys(Key.LeftShift);
            InputSystem.QueueStateEvent(mouse, new MouseState().WithButton(MouseButton.Right));
            yield return Frames(2);
            reader.SetGameplayBlocked(false);
            yield return Frames(5);
            Assert.That(Attack.IsAttacking || Dodge.IsDodging, Is.False);
            SetKeys();
            yield return ReleaseHeavy();
            SetKeys(Key.LeftShift);
            yield return Frames(2);
            Assert.That(Dodge.IsDodging, Is.True);
            reader.SetGameplayBlocked(true);
            Assert.That(Dodge.IsDodging || Dodge.IsInvulnerable, Is.False);
            Assert.That(Dodge.FrameDisplacement, Is.EqualTo(Vector3.zero));
            reader.SetGameplayBlocked(false);
            SetKeys();
            yield return Frames(2);
            yield return ClickLight();
            Assert.That(Attack.CurrentAttackIndex, Is.Zero);
        }

        [UnityTest]
        public IEnumerator ActionPermissionDisabledAttackStillAllowsIndependentDodge()
        {
            Teleport(new Vector3(-4, 0, -4));
            yield return Frames(2);
            Attack.enabled = false;
            SetKeys(Key.LeftShift);
            yield return ClickLight();
            Assert.That(Dodge.IsDodging, Is.True);
            SetKeys();
            Attack.enabled = true;
            yield return WaitForDodgeEnd();
            Assert.That(Attack.IsAttacking, Is.False);
            Dodge.enabled = false;
            SetKeys(Key.LeftShift);
            yield return ClickLight();
            Assert.That(Attack.CurrentAttackIndex, Is.Zero);
            Dodge.enabled = true;
            yield return WaitForAttackEnd();
            Assert.That(Dodge.IsDodging, Is.False);
            SetKeys();
        }
    }
}
