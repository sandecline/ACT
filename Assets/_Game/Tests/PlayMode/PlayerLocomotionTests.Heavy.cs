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
        public IEnumerator HeavyHasLongNarrowHitAndAnimatedThrust()
        {
            Teleport(Vector3.zero);
            var center = Target("TargetCenter");
            center.transform.position = new Vector3(0, 0, 3.17f);
            Target("TargetRight").transform.position = new Vector3(0, 0, -1.4f);
            Physics.SyncTransforms();
            yield return ClickLight();
            yield return WaitForAttackEnd();
            var receiver = center.GetComponent<DamageReceiver>();
            Assert.That(receiver.HitCount, Is.Zero, "此位置应超出第一轻击范围。");
            Teleport(Vector3.zero);
            yield return Frames(2);
            Target("TargetLeft").transform.position = new Vector3(1.1f, 0, 1.6f);
            var extra = center.gameObject.AddComponent<BoxCollider>();
            extra.center = Vector3.up;
            extra.size = new Vector3(0.5f, 1, 0.5f);
            Physics.SyncTransforms();
            var pivot = player.Find("Visual/WeaponPivot");
            var rest = pivot.localPosition;
            var position = player.position;
            yield return ClickHeavy();
            Assert.That(Attack.Phase, Is.EqualTo(AttackPhase.Windup));
            Assert.That(Attack.CurrentKind, Is.EqualTo(AttackKind.Heavy));
            Assert.That(receiver.HitCount, Is.Zero);
            var maximumThrust = 0f;
            var sawActive = false;
            var sawRecovery = false;
            for (var frame = 0; frame < 80; frame++)
            {
                yield return null;
                maximumThrust = Mathf.Max(maximumThrust, pivot.localPosition.z - rest.z);
                sawActive |= Attack.Phase == AttackPhase.Active;
                sawRecovery |= Attack.Phase == AttackPhase.Recovery;
            }
            Assert.That(sawActive && sawRecovery, Is.True);
            Assert.That(maximumThrust, Is.GreaterThan(0.5f));
            Assert.That(Vector3.Distance(rest, pivot.localPosition), Is.LessThan(0.0001f));
            Assert.That(HorizontalDistance(position, player.position), Is.EqualTo(0.88f).Within(0.003f));
            Assert.That(receiver.HitCount, Is.EqualTo(1));
            Assert.That(receiver.TotalDamage, Is.EqualTo(22));
            Assert.That(Target("TargetLeft").GetComponent<DamageReceiver>().HitCount, Is.Zero);
            Assert.That(Target("TargetRight").GetComponent<DamageReceiver>().HitCount, Is.Zero);
            Assert.That(Attack.IsAttacking, Is.False);
        }

        [UnityTest]
        public IEnumerator HeavyRejectsWallAndHitsOnceAcrossActiveWindow()
        {
            Teleport(Vector3.zero);
            var target = Target("TargetCenter");
            target.transform.position = new Vector3(0, 0, 2.6f);
            var receiver = target.GetComponent<DamageReceiver>();
            var wall = new GameObject("HeavyOcclusionTest");
            try
            {
                wall.layer = LayerMask.NameToLayer("CameraObstacle");
                wall.transform.position = new Vector3(0, 1, 1);
                wall.AddComponent<BoxCollider>().size = new Vector3(2, 2, 0.1f);
                Physics.SyncTransforms();
                yield return ClickHeavy();
                yield return WaitForAttackEnd();
                Assert.That(receiver.HitCount, Is.Zero);
                wall.SetActive(false);
                Physics.SyncTransforms();
                yield return ClickHeavy();
                Time.captureDeltaTime = 0.32f;
                yield return Frames(5);
                Assert.That(receiver.HitCount, Is.EqualTo(1));
                Assert.That(receiver.TotalDamage, Is.EqualTo(22));
                Assert.That(Attack.IsAttacking, Is.False);
            }
            finally { Object.Destroy(wall); }
        }

        [UnityTest]
        public IEnumerator LightHeavyLightRestartsComboWithoutIdleFrame()
        {
            Teleport(new Vector3(0, 0, 3.6f));
            var receiver = Target("TargetCenter").GetComponent<DamageReceiver>();
            yield return ClickLight();
            var position = player.position;
            var pivot = player.Find("Visual/WeaponPivot");
            var rest = pivot.localPosition;
            // 持续前推验证没有移动空帧，同时让三次前摇都保持朝向正面靶。
            SetKeys(Key.W, Key.LeftCtrl);
            yield return WaitForRecoveryTail();
            yield return ClickHeavy();
            Assert.That(Attack.BufferedAttack, Is.EqualTo(AttackKind.Heavy));
            yield return WaitForAttackKind(AttackKind.Heavy);
            Assert.That(Attack.Combo.NextIndex, Is.Zero);
            yield return WaitForRecoveryTail();
            yield return ClickLight();
            yield return WaitForAttackKind(AttackKind.Light);
            Assert.That(Attack.CurrentAttackIndex, Is.Zero);
            Assert.That(HorizontalDistance(position, player.position), Is.EqualTo(1.4f - 1.12f).Within(0.001f),
                "贴身限位后，突刺和衔接帧都不能继续推进。");
            Assert.That(Vector3.Distance(rest, pivot.localPosition), Is.LessThan(0.0001f));
            SetKeys();
            yield return WaitForAttackEnd();
            Assert.That(receiver.HitCount, Is.EqualTo(3));
            Assert.That(receiver.TotalDamage, Is.EqualTo(42));
        }

        [UnityTest]
        public IEnumerator MixedBufferOnlyKeepsLatestLegalRequest()
        {
            Teleport(new Vector3(0, 0, 3.6f));
            yield return ClickLight();
            yield return WaitForRecoveryTail(0.18f);
            yield return ClickHeavy();
            yield return ClickLight();
            Assert.That(Attack.BufferedAttack, Is.EqualTo(AttackKind.Light));
            yield return WaitForAttackIndex(1);
            Assert.That(Attack.CurrentKind, Is.EqualTo(AttackKind.Light));
            yield return WaitForRecoveryTail(0.18f);
            yield return ClickLight();
            yield return ClickHeavy();
            Assert.That(Attack.BufferedAttack, Is.EqualTo(AttackKind.Heavy));
            yield return WaitForAttackKind(AttackKind.Heavy);
            yield return Frames(90);
            var receiver = Target("TargetCenter").GetComponent<DamageReceiver>();
            Assert.That(receiver.HitCount, Is.EqualTo(3));
            Assert.That(receiver.TotalDamage, Is.EqualTo(44));
            Assert.That(Attack.IsAttacking, Is.False);
        }

        [UnityTest]
        public IEnumerator LightFinisherCanBranchToHeavy()
        {
            Teleport(new Vector3(0, 0, 3.6f));
            yield return ClickLight();
            for (var next = 1; next < 4; next++)
            {
                yield return WaitForRecoveryTail();
                yield return ClickLight();
                yield return WaitForAttackIndex(next);
            }
            yield return WaitForRecoveryTail();
            yield return ClickHeavy();
            yield return WaitForAttackKind(AttackKind.Heavy);
            yield return WaitForAttackEnd();
            Assert.That(Attack.Combo.NextIndex, Is.Zero);
            var receiver = Target("TargetCenter").GetComponent<DamageReceiver>();
            Assert.That(receiver.HitCount, Is.EqualTo(5));
            Assert.That(receiver.TotalDamage, Is.EqualTo(88));
        }

        [UnityTest]
        public IEnumerator SimultaneousButtonsPreferChargeAndHoldDoesNotRepeat()
        {
            Teleport(new Vector3(0, 0, 3.6f));
            InputSystem.QueueStateEvent(mouse, new MouseState().WithButton(MouseButton.Left).WithButton(MouseButton.Right));
            yield return Frames(2);
            Assert.That(Attack.CurrentKind, Is.EqualTo(AttackKind.Heavy));
            Assert.That(Attack.IsCharging, Is.True);
            yield return Frames(150);
            var receiver = Target("TargetCenter").GetComponent<DamageReceiver>();
            Assert.That(receiver.HitCount, Is.EqualTo(1), "蓄满自动攻击一次，持续按住不能重复攻击。");
            Assert.That(receiver.TotalDamage, Is.EqualTo(36));
            Assert.That(Attack.IsAttacking, Is.False);
            InputSystem.QueueStateEvent(mouse, new MouseState());
            yield return Frames(2);
            Assert.That(Attack.IsAttacking, Is.False, "自动出招完成后松开不能补发普通重击。");
            Assert.That(receiver.HitCount, Is.EqualTo(1));
            Assert.That(receiver.TotalDamage, Is.EqualTo(36));
            yield return ClickHeavy();
            yield return ClickHeavy();
            yield return Frames(100);
            Assert.That(receiver.HitCount, Is.EqualTo(2), "过早重击请求应在收招前过期。");
        }

        [UnityTest]
        public IEnumerator HeavyInterruptionsClearBufferAndRestoreWeapon()
        {
            Teleport(new Vector3(0, 0, 3.6f));
            var pivot = player.Find("Visual/WeaponPivot");
            var rest = pivot.localPosition;
            var receiver = Target("TargetCenter").GetComponent<DamageReceiver>();
            foreach (var disable in new[] { false, true })
            {
                yield return ClickHeavy();
                yield return WaitForRecoveryTail();
                yield return ClickLight();
                Assert.That(Attack.BufferedAttack, Is.EqualTo(AttackKind.Light));
                if (disable) Attack.enabled = false;
                else reader.SendMessage("OnApplicationFocus", false);
                var hits = receiver.HitCount;
                Assert.That(Attack.BufferedAttack, Is.EqualTo(AttackKind.None));
                Assert.That(Attack.Combo.NextIndex, Is.Zero);
                yield return Frames(60);
                Assert.That(receiver.HitCount, Is.EqualTo(hits));
                if (disable) Attack.enabled = true;
                else
                {
                    yield return ResumeAfterFocus();
                    yield return WaitForAttackEnd();
                }
                Assert.That(Vector3.Distance(rest, pivot.localPosition), Is.LessThan(0.0001f));
            }
            yield return ClickHeavy();
            yield return WaitForAttackEnd();
            Assert.That(receiver.TotalDamage, Is.EqualTo(66));
        }

        [UnityTest]
        public IEnumerator RecaptureSuppressesBothAttackButtonsUntilReleased()
        {
            Teleport(new Vector3(0, 0, 3.6f));
            reader.SendMessage("OnApplicationFocus", false);
            yield return Frames(2);
            reader.SendMessage("OnApplicationFocus", true);
            InputSystem.QueueStateEvent(mouse, new MouseState().WithButton(MouseButton.Left));
            yield return Frames(3);
            Assert.That(reader.IsGameplayActive, Is.False);
            InputSystem.QueueStateEvent(mouse, new MouseState().WithButton(MouseButton.Left).WithButton(MouseButton.Right));
            yield return Frames(3);
            Assert.That(Attack.IsAttacking, Is.False);
            InputSystem.QueueStateEvent(mouse, new MouseState().WithButton(MouseButton.Right));
            yield return Frames(3);
            Assert.That(Attack.IsAttacking, Is.False);
            InputSystem.QueueStateEvent(mouse, new MouseState());
            yield return ResumeAfterFocus();
            yield return ClickHeavy();
            Assert.That(Attack.CurrentKind, Is.EqualTo(AttackKind.Heavy));
            yield return WaitForAttackEnd();
            Assert.That(Target("TargetCenter").GetComponent<DamageReceiver>().TotalDamage, Is.EqualTo(22));
        }

        [UnityTest]
        public IEnumerator HeavyStopsHorizontalMovementKeepsGravityAndRecovers()
        {
            Teleport(new Vector3(-6, 2, -6));
            SetKeys(Key.D, Key.LeftCtrl);
            yield return Frames(4);
            yield return ClickHeavy();
            var position = player.position;
            var rotation = player.rotation;
            yield return Frames(12);
            Assert.That(HorizontalDistance(position, player.position), Is.LessThan(0.001f));
            Assert.That(player.position.y, Is.LessThan(position.y));
            Assert.That(Quaternion.Angle(rotation, player.rotation), Is.LessThan(0.01f));
            yield return Frames(70);
            Assert.That(Attack.IsAttacking, Is.False);
            Assert.That(HorizontalDistance(position, player.position), Is.GreaterThan(1));
        }

        private IEnumerator ClickHeavy()
        {
            InputSystem.QueueStateEvent(mouse, new MouseState().WithButton(MouseButton.Right));
            yield return Frames(2);
            InputSystem.QueueStateEvent(mouse, new MouseState());
            yield return null;
        }

        private IEnumerator WaitForAttackKind(AttackKind kind)
        {
            for (var frame = 0; frame < 90 && Attack.CurrentKind != kind; frame++)
            {
                Assert.That(Attack.IsAttacking, Is.True, "轻重衔接期间不应出现空闲帧。");
                yield return null;
            }
            Assert.That(Attack.CurrentKind, Is.EqualTo(kind));
        }
    }
}
