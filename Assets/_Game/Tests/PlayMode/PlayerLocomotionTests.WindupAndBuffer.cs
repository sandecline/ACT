#if UNITY_EDITOR
using System.Collections;
using System.Text.RegularExpressions;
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
        public IEnumerator WindupTurnUsesOriginAndLocksAtActiveAtThreeSteps()
        {
            foreach (var fps in new[] { 30, 60, 120 })
            {
                Time.captureDeltaTime = 1f / fps;
                Teleport(new Vector3(-4, 0, -4));
                yield return Frames(2);
                yield return ClickLight();
                var origin = player.position;
                SetKeys(Key.D);
                yield return WaitForCancelElapsed(Attack.Timing.Windup);
                Assert.That(Quaternion.Angle(Quaternion.identity, player.rotation), Is.EqualTo(35).Within(0.05f));
                var t = (Attack.Elapsed - Attack.Timing.Windup + 0.055f) / (0.055f + 0.6f * Attack.Timing.Active);
                var partial = 0.5f * t * t * (3 - 2 * t);
                Assert.That(HorizontalDistance(origin, player.position), Is.EqualTo(partial).Within(0.001f));
                var committed = player.rotation;
                SetKeys(Key.A);
                yield return WaitForRecoveryTail();
                Assert.That(Quaternion.Angle(committed, player.rotation), Is.LessThan(0.05f));
                var expected = origin + committed * Vector3.forward * 0.5f;
                Assert.That(HorizontalDistance(expected, player.position), Is.LessThan(0.002f));
                SetKeys();
                Attack.CancelAttack();
                yield return Frames(2);
            }
        }

        [UnityTest]
        public IEnumerator WindupTurnRedirectsBufferedThrustAwayFromOriginalTarget()
        {
            Teleport(new Vector3(0, 0, 3.6f));
            var receiver = Target("TargetCenter").GetComponent<DamageReceiver>();
            yield return ClickLight();
            SetKeys(Key.D, Key.LeftCtrl);
            yield return WaitForRecoveryTail();
            Assert.That(receiver.HitCount, Is.EqualTo(1));
            var first = player.rotation;
            yield return ClickHeavy();
            yield return WaitForAttackKind(AttackKind.Heavy);
            yield return WaitForRecoveryTail();
            Assert.That(Quaternion.Angle(first, player.rotation), Is.EqualTo(20).Within(0.05f));
            Assert.That(receiver.HitCount, Is.EqualTo(1), "转向后的突刺不应继续命中原正面靶。");
            SetKeys();
        }

        [UnityTest]
        public IEnumerator WindupTurnTracksOriginalLockAndKeepsFinalHitDirection()
        {
            var target = Target("TargetCenter");
            yield return PressLock();
            yield return Frames(20);
            Teleport(new Vector3(0, 0, 3.6f));
            yield return Frames(2);
            Assert.That(Lock.CurrentTarget, Is.EqualTo(target));
            yield return ClickLight();
            target.transform.position += Vector3.right * 0.6f;
            Physics.SyncTransforms();
            yield return WaitForCancelElapsed(Attack.Timing.Windup);
            var committed = player.rotation;
            Assert.That(player.forward.x, Is.GreaterThan(0.1f));
            yield return Frames(2);
            Assert.That(target.GetComponent<DamageReceiver>().HitCount, Is.EqualTo(1));
            target.transform.position -= Vector3.right * 1.2f;
            yield return WaitForRecoveryTail();
            Assert.That(Quaternion.Angle(player.rotation, committed), Is.LessThan(0.05f));
        }

        [UnityTest]
        public IEnumerator WindupTurnConfigClipsFinalStepAndRejectsOutOfRange()
        {
            using var file = new AttackConfigFile();
            file.UseForReloads();
            file.Write(@"{""light1"":{""windup"":0.125,""windupTurnDegrees"":90},""heavy"":{""windupTurnDegrees"":0}}");
            yield return ReloadForAttackConfig();
            Time.captureDeltaTime = 1f / 64;
            yield return ClickLight();
            yield return WaitForCancelElapsed(7f / 64);
            var before = player.rotation;
            SetKeys(Key.D);
            Time.captureDeltaTime = 0.125f;
            yield return null;
            Time.captureDeltaTime = 1f / 64;
            Assert.That(Quaternion.Angle(before, player.rotation), Is.EqualTo(540f / 64).Within(0.05f));
            SetKeys();
            yield return WaitForAttackEnd();
            yield return ClickHeavy();
            before = player.rotation;
            SetKeys(Key.A);
            yield return WaitForCancelElapsed(Attack.Timing.Windup);
            Assert.That(Quaternion.Angle(before, player.rotation), Is.LessThan(0.05f));
            SetKeys();
            var version = Attack.ConfigVersion;
            file.Write(@"{""light1"":{""windupTurnDegrees"":181}}");
            LogAssert.Expect(LogType.Warning, new Regex("上一次有效配置.*windupTurnDegrees"));
            yield return ReloadForAttackConfig();
            Assert.That(Attack.ConfigVersion, Is.EqualTo(version));
            Assert.That(Attack.UsedConfigFallback, Is.True);
        }

        [UnityTest]
        public IEnumerator DodgeBufferUsesDirectionAtExecutionAndPreservesComboOnce()
        {
            using var definition = new CancelDefinitionScope(Attack);
            Time.captureDeltaTime = 1f / 64;
            Teleport(new Vector3(-4, 0, -4));
            yield return Frames(2);
            yield return ClickLight();
            yield return WaitForCancelElapsed(26f / 64);
            SetKeys(Key.LeftShift, Key.A);
            yield return null;
            Assert.That(Dodge.HasBufferedDodge && !Dodge.IsDodging, Is.True);
            SetKeys(Key.D);
            yield return Frames(6);
            Assert.That(Dodge.IsDodging && !Dodge.HasBufferedDodge, Is.True);
            Assert.That(Vector3.Dot(Dodge.Direction, motor.GetMoveDirection(Vector2.right)), Is.GreaterThan(0.99f));
            Assert.That(Attack.Combo.DodgePreservationUsed, Is.True);
            SetKeys();
            yield return WaitForDodgeEnd();
            yield return Frames(26);
            Assert.That(Dodge.IsDodging, Is.False);
        }

        [UnityTest]
        public IEnumerator DodgeBufferExpiresAndClearsOnPauseHitAndLostGround()
        {
            using var definition = new CancelDefinitionScope(Attack);
            foreach (var cause in new[] { "expiry", "pause", "ground", "hit" })
            {
                Time.captureDeltaTime = 1f / 64;
                Attack.CancelAttack();
                Teleport(new Vector3(-4, 0, -4));
                yield return Frames(2);
                yield return ClickLight();
                yield return WaitForCancelElapsed(27f / 64);
                SetKeys(Key.LeftShift);
                yield return null;
                Assert.That(Dodge.HasBufferedDodge, Is.True, cause);
                SetKeys();
                switch (cause)
                {
                    case "expiry":
                        Time.captureDeltaTime = 0.15f;
                        yield return null;
                        Time.captureDeltaTime = 1f / 64;
                        break;
                    case "pause":
                        yield return TogglePause();
                        Assert.That(Dodge.HasBufferedDodge, Is.False);
                        yield return TogglePause();
                        break;
                    case "ground":
                        Teleport(player.position + Vector3.up * 2);
                        yield return Frames(2);
                        break;
                    case "hit":
                        Assert.That(PlayerReceiver.TryReceiveDamage(1), Is.True);
                        break;
                }
                Assert.That(Dodge.HasBufferedDodge, Is.False, cause);
                yield return Frames(10);
                Assert.That(Dodge.IsDodging, Is.False, cause);
            }
        }

        [UnityTest]
        public IEnumerator DodgeBufferRechecksCooldownAndLosesToCommittedAttack()
        {
            Teleport(new Vector3(-4, 0, 0));
            yield return Frames(2);
            foreach (var beginAttack in new[] { false, true })
            {
                SetKeys(Key.LeftShift);
                yield return Frames(2);
                Assert.That(Dodge.IsDodging, Is.True);
                SetKeys();
                yield return WaitForDodgeEnd();
                for (var frame = 0; frame < 30 && Dodge.CooldownRemaining > 0.08f; frame++) yield return null;
                SetKeys(Key.LeftShift);
                yield return null;
                Assert.That(Dodge.HasBufferedDodge, Is.True);
                SetKeys();
                if (beginAttack)
                {
                    // 闪避后有组合窗口，单击必须在冷却结束前松开才算提交。
                    InputSystem.QueueStateEvent(mouse, new MouseState().WithButton(MouseButton.Left));
                    yield return null;
                    Assert.That(Attack.HasPendingChord, Is.True);
                    InputSystem.QueueStateEvent(mouse, new MouseState());
                    yield return null;
                    Assert.That(Attack.IsAttacking, Is.True);
                    Assert.That(Dodge.HasBufferedDodge, Is.False);
                }
                yield return Frames(7);
                Assert.That(Dodge.IsDodging, Is.EqualTo(!beginAttack));
                Assert.That(Attack.IsAttacking, Is.EqualTo(beginAttack));
                Assert.That(Dodge.HasBufferedDodge, Is.False);
                yield return WaitForDodgeEnd();
                yield return Frames(24);
            }
        }

        [UnityTest]
        public IEnumerator DodgeBufferConfigZeroDisablesEarlyRequestsOnly()
        {
            using var file = new AttackConfigFile();
            file.UseForReloads(typeof(PlayerDodgeController));
            file.Write(@"{""inputBufferDuration"":0}");
            yield return ReloadForAttackConfig();
            Assert.That(Dodge.InputBufferDuration, Is.Zero);
            yield return ClickLight();
            yield return WaitForCancelElapsed(Attack.Timing.DodgeCancelStartTime - 0.07f);
            SetKeys(Key.LeftShift);
            yield return Frames(6);
            Assert.That(Dodge.IsDodging || Dodge.HasBufferedDodge, Is.False);
            SetKeys();
            yield return null;
            SetKeys(Key.LeftShift);
            yield return null;
            Assert.That(Dodge.IsDodging, Is.True);
            SetKeys();
        }
    }
}
#endif
