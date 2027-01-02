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
        public IEnumerator FourLightsChainInOrderWithDistinctAnimationAndDamage()
        {
            Teleport(new Vector3(0, 0, 3.6f));
            var receiver = Target("TargetCenter").GetComponent<DamageReceiver>();
            var extra = receiver.gameObject.AddComponent<BoxCollider>();
            extra.center = Vector3.up;
            extra.size = new Vector3(0.5f, 1, 0.5f);
            Physics.SyncTransforms();
            var animator = player.Find("Visual").GetComponent<Animator>();
            yield return ClickLight();
            Assert.That(Attack.CurrentAttackIndex, Is.Zero);
            for (var next = 1; next < 4; next++)
            {
                yield return WaitForRecoveryTail();
                yield return ClickLight();
                Assert.That(Attack.HasBufferedLight, Is.True);
                yield return WaitForAttackIndex(next);
                Assert.That(animator.GetCurrentAnimatorStateInfo(0).shortNameHash,
                    Is.EqualTo(Animator.StringToHash("LightAttack" + (next + 1))));
                Assert.That(receiver.HitCount, Is.EqualTo(next));
            }
            Assert.That(Attack.Stamina.Current, Is.EqualTo(58));
            yield return WaitForAttackEnd();
            Assert.That(receiver.HitCount, Is.EqualTo(4));
            Assert.That(receiver.TotalDamage, Is.EqualTo(66));
            Assert.That(EnemyAttack.Posture.Current, Is.EqualTo(207));
            Assert.That(Attack.Combo.NextIndex, Is.Zero);
            Assert.That(Attack.HasBufferedLight, Is.False);
        }

        [UnityTest]
        public IEnumerator RepeatedBufferedClicksOnlyScheduleOneFollowup()
        {
            Teleport(new Vector3(0, 0, 3.6f));
            var receiver = Target("TargetCenter").GetComponent<DamageReceiver>();
            yield return ClickLight();
            yield return WaitForRecoveryTail(0.18f);
            yield return ClickLight();
            yield return ClickLight();
            Assert.That(Attack.CurrentAttackIndex, Is.Zero);
            yield return Frames(90);
            Assert.That(receiver.HitCount, Is.EqualTo(2));
            Assert.That(receiver.TotalDamage, Is.EqualTo(22));
            Assert.That(Attack.IsAttacking, Is.False);
            Assert.That(Attack.Combo.NextIndex, Is.Zero);
        }

        [UnityTest]
        public IEnumerator IdleContextContinuesWithinWindowAndResetsOnTimeout()
        {
            Teleport(new Vector3(0, 0, 3.6f));
            yield return ClickLight();
            yield return WaitForAttackEnd();
            Assert.That(Attack.Combo.NextIndex, Is.EqualTo(1));
            Assert.That(Attack.Combo.Remaining, Is.GreaterThan(0));
            yield return Frames(5);
            yield return ClickLight();
            Assert.That(Attack.CurrentAttackIndex, Is.EqualTo(1));
            yield return WaitForAttackEnd();
            Assert.That(Attack.Combo.NextIndex, Is.EqualTo(2));
            yield return Frames(30);
            Assert.That(Attack.Combo.NextIndex, Is.Zero);
            yield return ClickLight();
            Assert.That(Attack.CurrentAttackIndex, Is.Zero);
            yield return WaitForAttackEnd();
            Assert.That(Target("TargetCenter").GetComponent<DamageReceiver>().TotalDamage, Is.EqualTo(32));
        }

        [UnityTest]
        public IEnumerator FinisherDoesNotBufferOrLoopIntoFirstAttack()
        {
            Teleport(new Vector3(0, 0, 3.6f));
            var receiver = Target("TargetCenter").GetComponent<DamageReceiver>();
            yield return ClickLight();
            for (var next = 1; next < 4; next++)
            {
                yield return WaitForRecoveryTail();
                yield return ClickLight();
                yield return WaitForAttackIndex(next);
            }
            yield return WaitForRecoveryTail();
            InputSystem.QueueStateEvent(mouse, new MouseState().WithButton(MouseButton.Left));
            yield return Frames(2);
            Assert.That(Attack.HasBufferedLight, Is.False);
            yield return Frames(90);
            Assert.That(receiver.HitCount, Is.EqualTo(4));
            Assert.That(Attack.IsAttacking, Is.False);
            InputSystem.QueueStateEvent(mouse, new MouseState());
            yield return Frames(2);
            yield return ClickLight();
            Assert.That(Attack.CurrentAttackIndex, Is.Zero);
            yield return WaitForAttackEnd();
            Assert.That(receiver.TotalDamage, Is.EqualTo(76));
        }

        [UnityTest]
        public IEnumerator FocusClearsBufferedLightAndPreservesCombo()
        {
            Teleport(new Vector3(0, 0, 3.6f));
            var receiver = Target("TargetCenter").GetComponent<DamageReceiver>();
            yield return ClickLight();
            yield return WaitForRecoveryTail();
            yield return ClickLight();
            Assert.That(Attack.HasBufferedLight, Is.True);
            reader.SendMessage("OnApplicationFocus", false);
            Assert.That(Attack.HasBufferedLight, Is.False);
            Assert.That(Attack.Combo.NextIndex, Is.EqualTo(1));
            yield return Frames(60);
            Assert.That(receiver.HitCount, Is.EqualTo(1));
            yield return ResumeAfterFocus();
            yield return WaitForAttackEnd();
            Assert.That(receiver.HitCount, Is.EqualTo(1));
            yield return ClickLight();
            Assert.That(Attack.CurrentAttackIndex, Is.EqualTo(1));
            yield return WaitForAttackEnd();
            Assert.That(receiver.HitCount, Is.EqualTo(2));
        }

        [UnityTest]
        public IEnumerator DisableClearsBufferedLightBeforeReactivation()
        {
            Teleport(new Vector3(0, 0, 3.6f));
            var receiver = Target("TargetCenter").GetComponent<DamageReceiver>();
            yield return ClickLight();
            yield return WaitForRecoveryTail();
            yield return ClickLight();
            Assert.That(Attack.HasBufferedLight, Is.True);
            Attack.enabled = false;
            Assert.That(Attack.Combo.NextIndex, Is.Zero);
            Assert.That(Attack.HasBufferedLight, Is.False);
            yield return Frames(60);
            Assert.That(receiver.HitCount, Is.EqualTo(1));
            Attack.enabled = true;
            yield return ClickLight();
            Assert.That(Attack.CurrentAttackIndex, Is.Zero);
            yield return WaitForAttackEnd();
            Assert.That(receiver.TotalDamage, Is.EqualTo(20));
        }

        [UnityTest]
        public IEnumerator BufferedComboUsesCompletionTimeWhenFrameCrossesEnd()
        {
            Teleport(new Vector3(0, 0, 3.6f));
            yield return ClickLight();
            yield return WaitForRecoveryTail();
            yield return ClickLight();
            Assert.That(Attack.HasBufferedLight, Is.True);
            Time.captureDeltaTime = 0.32f;
            yield return Frames(2);
            Assert.That(Attack.CurrentAttackIndex, Is.EqualTo(1));
            yield return Frames(4);
            var receiver = Target("TargetCenter").GetComponent<DamageReceiver>();
            Assert.That(receiver.HitCount, Is.EqualTo(2));
            Assert.That(receiver.TotalDamage, Is.EqualTo(22));
            Assert.That(Attack.IsAttacking, Is.False);
        }

        [UnityTest]
        public IEnumerator BufferedWhiffComboKeepsMovementStoppedUntilItEnds()
        {
            Teleport(new Vector3(-6, 2, -6));
            yield return ClickLight();
            var position = player.position;
            var rotation = player.rotation;
            SetKeys(Key.D, Key.LeftCtrl);
            yield return WaitForRecoveryTail();
            yield return ClickLight();
            yield return WaitForAttackIndex(1);
            yield return Frames(5);
            Assert.That(HorizontalDistance(position, player.position), Is.LessThan(0.001f));
            // 第一刀在空中，落地后缓存的第二刀可在前摇修正到限角，尚未开始踏步。
            Assert.That(Quaternion.Angle(rotation, player.rotation), Is.EqualTo(35).Within(0.05f));
            Assert.That(player.position.y, Is.LessThan(position.y));
            Assert.That(Target("TargetCenter").GetComponent<DamageReceiver>().HitCount, Is.Zero);
            yield return Frames(70);
            Assert.That(Attack.IsAttacking, Is.False);
            Assert.That(HorizontalDistance(position, player.position), Is.GreaterThan(1));
        }

        private IEnumerator WaitForRecoveryTail(float remaining = 0.12f)
        {
            for (var frame = 0; frame < 90 && Attack.IsAttacking
                && Attack.Elapsed < Attack.Timing.Duration - remaining; frame++)
                yield return null;
            Assert.That(Attack.Phase, Is.EqualTo(AttackPhase.Recovery));
            Assert.That(Attack.Elapsed, Is.LessThan(Attack.Timing.Duration));
        }

        private IEnumerator WaitForAttackIndex(int index)
        {
            for (var frame = 0; frame < 60 && Attack.CurrentAttackIndex != index; frame++)
            {
                Assert.That(Attack.IsAttacking, Is.True, "缓冲衔接期间不应有放开运动的空闲帧。");
                yield return null;
            }
            Assert.That(Attack.CurrentAttackIndex, Is.EqualTo(index));
        }

        private IEnumerator WaitForAttackEnd()
        {
            for (var frame = 0; frame < 180 && Attack.IsAttacking; frame++)
                yield return null;
            Assert.That(Attack.IsAttacking, Is.False);
        }
    }
}
