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
        public IEnumerator ChargeThresholdUsesGameTimeAt30And60And120Steps()
        {
            foreach (var fps in new[] { 30, 60, 120 })
            {
                // 各步长独立测试一对突刺，避免上一组的体力消耗改变下一组起始条件。
                PlayerReceiver.Health.ResetForEncounter();
                Time.captureDeltaTime = 1f / fps;
                yield return HoldHeavy();
                while (Attack.ChargeElapsed < Attack.FullChargeDuration - 4f / fps)
                    yield return null;
                Assert.That(Attack.ChargeProgress, Is.LessThan(1));
                yield return ReleaseHeavy();
                Assert.That(Attack.CurrentKind, Is.EqualTo(AttackKind.Heavy), $"{fps} 步长下未蓄满应为普通重击。");
                Attack.CancelAttack();
                yield return HoldHeavy();
                var start = Time.time;
                var initialCharge = Attack.ChargeElapsed;
                yield return WaitForFullCharge();
                var duration = Time.time - start + initialCharge;
                Assert.That(duration, Is.EqualTo(Attack.FullChargeDuration).Within(2f / fps));
                TestContext.WriteLine($"Auto charge at {fps} simulated steps/s: {duration:F6}s; threshold={Attack.FullChargeDuration:F6}s");
                yield return ReleaseHeavy();
                Assert.That(Attack.CurrentKind, Is.EqualTo(AttackKind.ChargedHeavy));
                Assert.That(Attack.Stamina.Current, Is.EqualTo(58), $"步长 {fps} 应只扣 18 和 24 点。");
                Attack.CancelAttack();
                yield return Frames(2);
            }
        }

        [UnityTest]
        public IEnumerator ChargedThrustHasLongerReachOneHitAndContinuousPreparation()
        {
            Teleport(Vector3.zero);
            var center = Target("TargetCenter");
            center.transform.position = new Vector3(0, 0, 3.85f);
            Target("TargetLeft").transform.position = new Vector3(1.1f, 0, 2);
            Target("TargetRight").transform.position = new Vector3(0, 0, -1.4f);
            var extra = center.gameObject.AddComponent<BoxCollider>();
            extra.center = Vector3.up;
            extra.size = new Vector3(0.5f, 1, 0.5f);
            Physics.SyncTransforms();
            var receiver = center.GetComponent<DamageReceiver>();
            var pivot = player.Find("Visual/WeaponPivot");
            var rest = pivot.localPosition;
            yield return ClickHeavy();
            yield return WaitForAttackEnd();
            Assert.That(receiver.HitCount, Is.Zero, "该位置应超过普通重击范围。");
            Assert.That(player.position.z, Is.EqualTo(0.88f).Within(0.003f));
            Teleport(Vector3.zero);
            yield return Frames(2);
            yield return HoldHeavy();
            yield return WaitForChargeNearThreshold();
            Assert.That(receiver.HitCount, Is.Zero);
            var prepared = pivot.localPosition;
            Assert.That(prepared.z, Is.LessThan(rest.z - 0.2f));
            yield return WaitForFullCharge();
            Assert.That(receiver.HitCount, Is.Zero, "自动出招仍须经过前摇才结算伤害。");
            Assert.That(Vector3.Distance(prepared, pivot.localPosition), Is.LessThan(0.05f));
            var maximumThrust = 0f;
            for (var frame = 0; frame < 80; frame++)
            {
                yield return null;
                maximumThrust = Mathf.Max(maximumThrust, pivot.localPosition.z - rest.z);
            }
            Assert.That(receiver.HitCount, Is.EqualTo(1));
            Assert.That(receiver.TotalDamage, Is.EqualTo(36));
            Assert.That(maximumThrust, Is.GreaterThan(0.9f));
            Assert.That(Vector3.Distance(rest, pivot.localPosition), Is.LessThan(0.0001f));
            Assert.That(Target("TargetLeft").GetComponent<DamageReceiver>().HitCount, Is.Zero);
            Assert.That(Target("TargetRight").GetComponent<DamageReceiver>().HitCount, Is.Zero);
            Assert.That(HorizontalDistance(Vector3.zero, player.position), Is.EqualTo(1.42f).Within(0.003f));
            yield return ReleaseHeavy();
            yield return Frames(60);
            Assert.That(receiver.HitCount, Is.EqualTo(1), "自动攻击完成后松开不得补发第二击。");
        }

        [UnityTest]
        public IEnumerator BufferedHoldStartsChargeAfterRecoveryThenBranchesToFirstLight()
        {
            Teleport(new Vector3(0, 0, 3.6f));
            yield return ClickLight();
            yield return WaitForRecoveryTail(0.2f);
            InputSystem.QueueStateEvent(mouse, new MouseState().WithButton(MouseButton.Right));
            yield return Frames(2);
            Assert.That(Attack.HasPendingChord, Is.True);
            yield return Frames(8);
            Assert.That(Attack.BufferedAttack, Is.EqualTo(AttackKind.Heavy));
            Assert.That(Attack.ChargeElapsed, Is.Zero);
            for (var frame = 0; frame < 20 && !Attack.IsCharging; frame++)
            {
                Assert.That(Attack.IsAttacking, Is.True);
                yield return null;
            }
            Assert.That(Attack.IsCharging, Is.True);
            Assert.That(Attack.ChargeElapsed, Is.LessThanOrEqualTo(2f / 60));
            Assert.That(Attack.Combo.NextIndex, Is.Zero);
            yield return WaitForFullCharge();
            yield return ReleaseHeavy();
            yield return WaitForRecoveryTail();
            yield return ClickLight();
            yield return WaitForAttackKind(AttackKind.Light);
            Assert.That(Attack.CurrentAttackIndex, Is.Zero);
            yield return WaitForAttackEnd();
            var receiver = Target("TargetCenter").GetComponent<DamageReceiver>();
            Assert.That(receiver.HitCount, Is.EqualTo(3));
            Assert.That(receiver.TotalDamage, Is.EqualTo(56));
        }

        [UnityTest]
        public IEnumerator ExpiredHeldRequestDoesNotStartLateOrAttackOnRelease()
        {
            Teleport(new Vector3(0, 0, 3.6f));
            yield return ClickLight();
            InputSystem.QueueStateEvent(mouse, new MouseState().WithButton(MouseButton.Right));
            yield return Frames(90);
            Assert.That(Attack.IsAttacking, Is.False);
            Assert.That(Attack.BufferedAttack, Is.EqualTo(AttackKind.None));
            var receiver = Target("TargetCenter").GetComponent<DamageReceiver>();
            Assert.That(receiver.HitCount, Is.EqualTo(1));
            yield return ReleaseHeavy();
            yield return Frames(60);
            Assert.That(Attack.IsAttacking, Is.False);
            Assert.That(receiver.HitCount, Is.EqualTo(1));
            yield return ClickHeavy();
            yield return WaitForAttackEnd();
            Assert.That(receiver.TotalDamage, Is.EqualTo(32));
        }

        [UnityTest]
        public IEnumerator ChargeBlocksMovementAndLightRequestsButKeepsGravity()
        {
            Teleport(new Vector3(-6, 2, -6));
            SetKeys(Key.D, Key.LeftCtrl);
            yield return HoldHeavy();
            var position = player.position;
            var rotation = player.rotation;
            InputSystem.QueueStateEvent(mouse, new MouseState().WithButton(MouseButton.Left).WithButton(MouseButton.Right));
            yield return Frames(12);
            Assert.That(Attack.IsCharging, Is.True);
            Assert.That(Attack.BufferedAttack, Is.EqualTo(AttackKind.None));
            Assert.That(HorizontalDistance(position, player.position), Is.LessThan(0.001f));
            Assert.That(player.position.y, Is.LessThan(position.y));
            Assert.That(Quaternion.Angle(rotation, player.rotation), Is.LessThan(0.01f));
            yield return ReleaseHeavy();
            Assert.That(Attack.CurrentKind, Is.EqualTo(AttackKind.Heavy));
            yield return WaitForAttackEnd();
            yield return Frames(30);
            Assert.That(Attack.IsAttacking, Is.False);
            Assert.That(HorizontalDistance(position, player.position), Is.GreaterThan(1));
        }

        [UnityTest]
        public IEnumerator ChargeCancellationClearsStateAndRequiresFreshPress()
        {
            Teleport(new Vector3(0, 0, 3.6f));
            var receiver = Target("TargetCenter").GetComponent<DamageReceiver>();
            var pivot = player.Find("Visual/WeaponPivot");
            var rest = pivot.localPosition;
            for (var mode = 0; mode < 3; mode++)
            {
                yield return HoldHeavy();
                yield return WaitForChargeNearThreshold();
                if (mode == 0) Attack.CancelAttack();
                else if (mode == 1) Attack.enabled = false;
                else reader.enabled = false;
                Assert.That(Attack.IsAttacking, Is.False);
                Assert.That(Attack.ChargeElapsed, Is.Zero);
                Assert.That(Attack.ReleasedChargeProgress, Is.Zero);
                Assert.That(Attack.BufferedAttack, Is.EqualTo(AttackKind.None));
                Assert.That(Attack.Combo.NextIndex, Is.Zero);
                yield return Frames(3);
                if (mode == 1) Attack.enabled = true;
                if (mode == 2)
                {
                    Assert.That(reader.HeavyAttackHeld || reader.HeavyAttackReleased, Is.False);
                    reader.enabled = true;
                    reader.SendMessage("OnApplicationFocus", true);
                    yield return Capture();
                }
                yield return Frames(60);
                Assert.That(Attack.IsAttacking, Is.False, "恢复组件时仍按住右键不能自动开始蓄力。");
                yield return ReleaseHeavy();
                yield return Frames(3);
                Assert.That(receiver.HitCount, Is.Zero);
                Assert.That(Vector3.Distance(rest, pivot.localPosition), Is.LessThan(0.0001f));
            }
            yield return ClickHeavy();
            yield return WaitForAttackEnd();
            Assert.That(receiver.TotalDamage, Is.EqualTo(22));
        }

        [UnityTest]
        public IEnumerator FocusCancelsPendingChargeButPreservesCommittedWindup()
        {
            Teleport(new Vector3(0, 0, 3.6f));
            foreach (var automaticWindup in new[] { false, true })
            {
                yield return HoldHeavy();
                if (automaticWindup) yield return WaitForFullCharge();
                else yield return WaitForChargeNearThreshold();
                reader.SendMessage("OnApplicationFocus", false);
                Assert.That(Attack.IsAttacking, Is.EqualTo(automaticWindup));
                Assert.That(reader.HeavyAttackHeld || reader.HeavyAttackReleased, Is.False);
                yield return Frames(3);
                reader.SendMessage("OnApplicationFocus", true);
                InputSystem.QueueStateEvent(mouse, new MouseState().WithButton(MouseButton.Left).WithButton(MouseButton.Right));
                yield return Frames(3);
                Assert.That(reader.IsGameplayActive, Is.False);
                Assert.That(reader.HeavyAttackHeld, Is.False);
                InputSystem.QueueStateEvent(mouse, new MouseState().WithButton(MouseButton.Right));
                yield return Frames(50);
                Assert.That(Attack.IsAttacking, Is.EqualTo(automaticWindup));
                InputSystem.QueueStateEvent(mouse, new MouseState());
                yield return ResumeAfterFocus();
                yield return Frames(70);
                Assert.That(Target("TargetCenter").GetComponent<DamageReceiver>().HitCount, Is.EqualTo(automaticWindup ? 1 : 0));
            }
            var receiver = Target("TargetCenter").GetComponent<DamageReceiver>();
            var previous = receiver.TotalDamage;
            yield return ClickHeavy();
            yield return WaitForAttackEnd();
            Assert.That(receiver.TotalDamage - previous, Is.EqualTo(22));
        }

        [UnityTest]
        public IEnumerator NewLightRequestReplacesBufferedHoldWithoutDelayedCharge()
        {
            Teleport(new Vector3(0, 0, 3.6f));
            yield return ClickLight();
            yield return WaitForRecoveryTail(0.18f);
            // 两次按下有交叠但相隔超过收刀容差，后一个轻击才应替换重击。
            var time = System.Math.Max(InputState.currentTime, mouse.lastUpdateTime) + 0.001;
            InputSystem.QueueStateEvent(mouse, new MouseState().WithButton(MouseButton.Right), time);
            yield return Frames(2);
            InputSystem.QueueStateEvent(mouse, BothAttacks(), time + 0.15);
            yield return Frames(2);
            Assert.That(Attack.BufferedAttack, Is.EqualTo(AttackKind.Light));
            InputSystem.QueueStateEvent(mouse, new MouseState().WithButton(MouseButton.Right));
            yield return WaitForAttackIndex(1);
            yield return Frames(90);
            Assert.That(Attack.IsAttacking, Is.False);
            yield return ReleaseHeavy();
            yield return Frames(60);
            var receiver = Target("TargetCenter").GetComponent<DamageReceiver>();
            Assert.That(receiver.HitCount, Is.EqualTo(2));
            Assert.That(receiver.TotalDamage, Is.EqualTo(22));
        }

        [UnityTest]
        public IEnumerator SameFrameRightTapProducesOneNormalHeavy()
        {
            Teleport(new Vector3(0, 0, 3.6f));
            InputSystem.QueueStateEvent(mouse, new MouseState().WithButton(MouseButton.Right));
            InputSystem.QueueStateEvent(mouse, new MouseState());
            yield return Frames(2);
            Assert.That(Attack.IsCharging, Is.False);
            Assert.That(Attack.CurrentKind, Is.EqualTo(AttackKind.Heavy));
            yield return Frames(90);
            var receiver = Target("TargetCenter").GetComponent<DamageReceiver>();
            Assert.That(receiver.HitCount, Is.EqualTo(1));
            Assert.That(receiver.TotalDamage, Is.EqualTo(22));
        }

        [UnityTest]
        public IEnumerator ChargedThrustChecksWallAndLargeFrameOnlyHitsOnce()
        {
            Teleport(new Vector3(0, 0, 3.6f));
            var receiver = Target("TargetCenter").GetComponent<DamageReceiver>();
            var wall = new GameObject("ChargeOcclusionTest");
            try
            {
                wall.layer = LayerMask.NameToLayer("CameraObstacle");
                wall.transform.position = new Vector3(0, 1, 4.3f);
                wall.AddComponent<BoxCollider>().size = new Vector3(2, 2, 0.1f);
                Physics.SyncTransforms();
                yield return HoldHeavy();
                yield return WaitForFullCharge();
                yield return ReleaseHeavy();
                yield return WaitForAttackEnd();
                Assert.That(receiver.HitCount, Is.Zero);
                wall.SetActive(false);
                Physics.SyncTransforms();
                yield return HoldHeavy();
                yield return WaitForFullCharge();
                yield return ReleaseHeavy();
                Time.captureDeltaTime = 0.32f;
                yield return Frames(5);
                Assert.That(receiver.HitCount, Is.EqualTo(1));
                Assert.That(receiver.TotalDamage, Is.EqualTo(36));
                Assert.That(Attack.IsAttacking, Is.False);
            }
            finally { Object.Destroy(wall); }
        }

        private IEnumerator HoldHeavy()
        {
            InputSystem.QueueStateEvent(mouse, new MouseState().WithButton(MouseButton.Right));
            yield return Frames(2);
            if (Attack.HasPendingChord)
            {
                Assert.That(Attack.IsCharging, Is.False);
                var deadline = Time.timeAsDouble + Attack.CurrentChordWindowMs / 1000.0;
                while (Attack.HasPendingChord && Time.timeAsDouble < deadline) yield return null;
                Assert.That(Attack.HasPendingChord, Is.False);
            }
            Assert.That(Attack.IsCharging, Is.True);
        }

        private IEnumerator ReleaseHeavy()
        {
            InputSystem.QueueStateEvent(mouse, new MouseState());
            yield return Frames(2);
        }

        private IEnumerator WaitForFullCharge()
        {
            var limit = Mathf.CeilToInt(Attack.FullChargeDuration / Time.deltaTime) + 3;
            for (var frame = 0; frame < limit && Attack.IsCharging; frame++)
                yield return null;
            Assert.That(Attack.IsCharging, Is.False);
            Assert.That(Attack.CurrentKind, Is.EqualTo(AttackKind.ChargedHeavy));
            Assert.That(Attack.Phase, Is.EqualTo(AttackPhase.Windup));
            Assert.That(Attack.ReleasedChargeProgress, Is.EqualTo(1));
        }

        private IEnumerator WaitForChargeNearThreshold()
        {
            var limit = Mathf.CeilToInt(Attack.FullChargeDuration / Time.deltaTime) + 3;
            for (var frame = 0; frame < limit && Attack.ChargeElapsed < Attack.FullChargeDuration - 0.1f; frame++)
                yield return null;
            Assert.That(Attack.IsCharging, Is.True);
            Assert.That(Attack.ChargeProgress, Is.LessThan(1));
        }
    }
}
