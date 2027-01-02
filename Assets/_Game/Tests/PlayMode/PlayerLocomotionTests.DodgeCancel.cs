#if UNITY_EDITOR
using System;
using System.Collections;
using NUnit.Framework;
using UnityARPG.Combat;
using UnityEditor;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace UnityARPG.Tests
{
    public partial class PlayerLocomotionTests
    {
        [UnityTest]
        public IEnumerator SixPlayerAttacksCancelInLateRecoveryAndRestoreWeapon()
        {
            var pivot = player.Find("Visual/WeaponPivot");
            var restPosition = pivot.localPosition;
            var restRotation = pivot.localRotation;
            var animator = player.Find("Visual").GetComponent<Animator>();
            for (var attackIndex = 0; attackIndex < 6; attackIndex++)
            {
                Attack.CancelAttack();
                PlayerReceiver.Health.ResetForEncounter();
                Teleport(new Vector3(-4, 0, -4));
                yield return Frames(2);
                if (attackIndex < 4)
                {
                    for (var light = 0; light <= attackIndex; light++)
                    {
                        yield return ClickLight();
                        Assert.That(Attack.CurrentAttackIndex, Is.EqualTo(light));
                        if (light < attackIndex)
                            yield return WaitForAttackEnd();
                    }
                }
                else
                {
                    yield return HoldHeavy();
                    if (attackIndex == 5)
                        yield return WaitForFullCharge();
                    yield return ReleaseHeavy();
                    Assert.That(Attack.CurrentKind, Is.EqualTo(attackIndex == 4 ? AttackKind.Heavy : AttackKind.ChargedHeavy));
                }
                Assert.That(Attack.Definition.DodgeCancelEnabled, Is.True);
                var start = attackIndex < 2 ? 0.4f : attackIndex == 3 ? 0.7f : 0.5f;
                Assert.That(Attack.Definition.DodgeCancelRecoveryStart, Is.EqualTo(start));
                yield return WaitForCancelElapsed(Attack.Definition.DodgeCancelStartTime);
                SetKeys(Key.LeftShift);
                yield return Frames(2);
                Assert.That(Dodge.IsDodging && !Attack.IsAttacking, Is.True, $"招式 {attackIndex} 应取消为闪避。");
                Assert.That(Attack.Combo.NextIndex, Is.EqualTo(attackIndex < 3 ? attackIndex + 1 : 0));
                Assert.That(Attack.BufferedAttack, Is.EqualTo(AttackKind.None));
                Assert.That(animator.GetCurrentAnimatorStateInfo(0).IsName("Idle"), Is.True);
                Assert.That(Vector3.Distance(pivot.localPosition, restPosition), Is.LessThan(0.0001f));
                Assert.That(Quaternion.Angle(pivot.localRotation, restRotation), Is.LessThan(0.1f));
                SetKeys();
                yield return WaitForDodgeEnd();
                Assert.That(Attack.Combo.NextIndex, Is.EqualTo(attackIndex < 3 ? attackIndex + 1 : 0),
                    "前三段跨过闪避继续保留；终结段和重击仍无下一段。");
            }
        }

        [UnityTest]
        public IEnumerator CancelWindowIncludesStartAndBuffersOnlyRecentShift()
        {
            Time.captureDeltaTime = 1f / 64;
            using var definition = new CancelDefinitionScope(Attack);
            Teleport(new Vector3(-4, 0, -4));
            yield return Frames(2);
            foreach (var tick in new[] { 24, 31, 32 })
            {
                Attack.CancelAttack();
                PlayerReceiver.Health.ResetForEncounter();
                SetKeys();
                yield return Frames(2);
                yield return ClickLight();
                yield return WaitForCancelElapsed(tick / 64f);
                Assert.That(Attack.Elapsed, Is.EqualTo(tick / 64f).Within(0.000001f));
                SetKeys(Key.LeftShift);
                yield return null;
                Assert.That(Dodge.IsDodging, Is.EqualTo(tick == 32));
                Assert.That(Dodge.HasBufferedDodge, Is.EqualTo(tick == 31));
                if (tick == 24)
                {
                    yield return Frames(9);
                    Assert.That(Attack.Elapsed, Is.GreaterThanOrEqualTo(0.5f));
                    Assert.That(Dodge.IsDodging, Is.False, "提前 125 毫秒按住已超过缓存，不应自动刷新。");
                    SetKeys();
                    yield return Frames(2);
                    SetKeys(Key.LeftShift);
                }
                yield return null;
                Assert.That(Dodge.IsDodging, Is.True);
                Assert.That(Dodge.HasBufferedDodge, Is.False);
                SetKeys();
                yield return WaitForDodgeEnd();
            }
        }

        [UnityTest]
        public IEnumerator LargeFrameCrossingActiveCannotCancelPendingHitOrMoveEarly()
        {
            Time.captureDeltaTime = 1f / 64;
            using var definition = new CancelDefinitionScope(Attack);
            Teleport(new Vector3(0, 0, 3.6f));
            yield return Frames(2);
            var receiver = Target("TargetCenter").GetComponent<DamageReceiver>();
            yield return ClickLight();
            yield return WaitForCancelElapsed(7f / 64);
            Assert.That(receiver.HitCount, Is.Zero);
            var position = player.position;
            Time.captureDeltaTime = 26f / 64;
            SetKeys(Key.LeftShift);
            yield return null;
            Time.captureDeltaTime = 1f / 64;
            Assert.That(Attack.Phase, Is.EqualTo(AttackPhase.Recovery));
            Assert.That(Attack.Elapsed, Is.GreaterThanOrEqualTo(definition.Asset.DodgeCancelStartTime));
            Assert.That(Dodge.IsDodging, Is.False);
            Assert.That(HorizontalDistance(position + Vector3.forward * 0.25f, player.position),
                Is.LessThan(0.0001f), "跨过整个生效段只完成首刀踏步，不能提前后撤。");
            // yield null 在 Update 后恢复；再过一帧才观察上一帧 LateUpdate 的命中结算。
            yield return null;
            Assert.That(receiver.HitCount, Is.EqualTo(1), "跨过生效段仍须保留原命中结算。");
            yield return Frames(2);
            Assert.That(Dodge.IsDodging, Is.False);
            SetKeys();
            yield return Frames(2);
            SetKeys(Key.LeftShift);
            yield return Frames(2);
            Assert.That(Dodge.IsDodging, Is.True);
            SetKeys();
            yield return WaitForDodgeEnd();
            Assert.That(receiver.HitCount, Is.EqualTo(1));
            Assert.That(receiver.TotalDamage, Is.EqualTo(10));
        }

        [UnityTest]
        public IEnumerator DisabledOrEmptyCancelWindowPreservesAttackAndConfigurationBounds()
        {
            using var definition = new CancelDefinitionScope(Attack);
            Assert.That(definition.Asset.IsDodgeCancelWindow(0.5f), Is.True);
            Assert.That(definition.Asset.IsDodgeCancelWindow(definition.Asset.Duration), Is.False);
            foreach (var enabled in new[] { false, true })
            {
                definition.Configure(enabled, enabled ? 1 : 0.5f);
                Teleport(new Vector3(-4, 0, -4));
                yield return Frames(2);
                yield return ClickLight();
                yield return WaitForCancelElapsed(0.5f);
                SetKeys(Key.LeftShift);
                yield return Frames(2);
                Assert.That(Attack.IsAttacking && !Dodge.IsDodging, Is.True);
                SetKeys();
                yield return WaitForAttackEnd();
                Attack.CancelAttack();
            }
            definition.Configure(true, -1);
            Assert.That(definition.Asset.DodgeCancelRecoveryStart, Is.Zero);
            definition.Configure(true, 2);
            Assert.That(definition.Asset.DodgeCancelRecoveryStart, Is.EqualTo(1));
            definition.Configure(true, float.NaN);
            Assert.That(definition.Asset.DodgeCancelRecoveryStart, Is.EqualTo(0.5f));
            var fresh = ScriptableObject.CreateInstance<AttackDefinition>();
            Assert.That(fresh.DodgeCancelEnabled, Is.False, "新增或敌人配置不自动获得玩家取消权限。");
            Object.Destroy(fresh);
        }

        [UnityTest]
        public IEnumerator IllegalDodgeKeepsRecoveryAndBufferedFollowup()
        {
            using var definition = new CancelDefinitionScope(Attack);
            var dodgeSettings = new SerializedObject(Dodge);
            dodgeSettings.FindProperty("cooldown").floatValue = 10;
            dodgeSettings.ApplyModifiedPropertiesWithoutUndo();
            foreach (var reason in new[] { "cooldown", "air", "motor" })
            {
                Attack.CancelAttack();
                PlayerReceiver.Health.ResetForEncounter();
                motor.enabled = true;
                Teleport(new Vector3(-4, 0, -4));
                yield return Frames(2);
                if (reason == "cooldown")
                {
                    SetKeys(Key.LeftShift);
                    yield return Frames(2);
                    SetKeys();
                    yield return WaitForDodgeEnd();
                }
                yield return ClickLight();
                yield return WaitForCancelElapsed(0.5f);
                if (reason == "air")
                {
                    Teleport(player.position + Vector3.up * 3);
                    yield return Frames(2);
                    Assert.That(controller.isGrounded, Is.False);
                }
                if (reason == "motor")
                    motor.enabled = false;
                SetKeys(Key.LeftShift);
                InputSystem.QueueStateEvent(mouse, new MouseState().WithButton(MouseButton.Left));
                yield return Frames(2);
                Assert.That(Attack.IsAttacking && !Dodge.IsDodging, Is.True, reason);
                Assert.That(Attack.HasPendingChord, Is.True, "非法闪避不能吞掉等待收刀组合的首键。");
                SetKeys();
                InputSystem.QueueStateEvent(mouse, new MouseState());
                // 再按一次刷新原 0.2 秒缓存，确保等待完整后摇时请求仍有效。
                yield return Frames(2);
                Assert.That(Attack.HasBufferedLight, Is.True, "松开后需要落入正常轻击缓存。");
                yield return ClickLight();
                yield return WaitForAttackIndex(1);
                motor.enabled = true;
                yield return WaitForAttackEnd();
            }
        }

        [UnityTest]
        public IEnumerator SuccessfulCancelClearsOldBufferAndConsumesSimultaneousAttackButtons()
        {
            Teleport(new Vector3(-4, 0, -4));
            yield return Frames(2);
            yield return ClickLight();
            yield return WaitForCancelElapsed(0.36f);
            yield return ClickLight();
            Assert.That(Attack.HasBufferedLight, Is.True);
            yield return WaitForCancelElapsed(Attack.Definition.DodgeCancelStartTime);
            SetKeys(Key.LeftShift);
            InputSystem.QueueStateEvent(mouse, new MouseState().WithButton(MouseButton.Left).WithButton(MouseButton.Right));
            yield return Frames(2);
            Assert.That(Dodge.IsDodging && !Attack.IsAttacking, Is.True);
            Assert.That(Attack.BufferedAttack, Is.EqualTo(AttackKind.None));
            Assert.That(Attack.Combo.NextIndex, Is.EqualTo(1));
            SetKeys();
            yield return WaitForDodgeEnd();
            yield return Frames(5);
            Assert.That(Attack.IsAttacking, Is.False, "取消前缓存和闪避同帧按键不能延迟出招。");
            InputSystem.QueueStateEvent(mouse, new MouseState());
            yield return Frames(2);
            Assert.That(Attack.IsAttacking, Is.False);
            InputSystem.QueueStateEvent(mouse, new MouseState().WithButton(MouseButton.Right));
            yield return Frames(2);
            Assert.That(Attack.HasPendingChord && !Attack.IsCharging, Is.True);
            yield return Frames(5);
            Assert.That(Attack.IsCharging, Is.True, "重新按下后等待组合超时，应按原按压时长蓄力。");
            Assert.That(Attack.ChargeElapsed, Is.GreaterThanOrEqualTo(0.09f));
        }

        [UnityTest]
        public IEnumerator HitAfterCancelClearsNaturalComboAndInterruptsDodge()
        {
            Teleport(new Vector3(-4, 0, -4));
            yield return Frames(2);
            yield return ClickLight();
            yield return WaitForCancelElapsed(Attack.Definition.DodgeCancelStartTime);
            SetKeys(Key.LeftShift);
            yield return Frames(2);
            Assert.That(Attack.Combo.NextIndex, Is.EqualTo(1));
            Assert.That(Dodge.Elapsed, Is.LessThan(Dodge.InvulnerabilityStart));
            Assert.That(PlayerReceiver.TryReceiveDamage(10), Is.True);
            Assert.That(HitReaction.IsStunned, Is.True);
            Assert.That(Dodge.IsDodging || Attack.IsAttacking, Is.False);
            Assert.That(Attack.Combo.NextIndex, Is.Zero);
            yield return Frames(40);
            Assert.That(Dodge.IsDodging || Attack.IsAttacking, Is.False);
        }

        [UnityTest]
        public IEnumerator FocusAfterCancelPreservesComboWithoutReplayingAttacks()
        {
            yield return ClickLight();
            yield return WaitForCancelElapsed(Attack.Definition.DodgeCancelStartTime);
            SetKeys(Key.LeftShift);
            yield return Frames(2);
            Assert.That(Dodge.IsDodging, Is.True);
            reader.SendMessage("OnApplicationFocus", false);
            Assert.That(Attack.Combo.NextIndex, Is.EqualTo(1));
            Assert.That(!Attack.IsAttacking && Dodge.IsDodging, Is.True);
            SetKeys();
            yield return ResumeAfterFocus();
            yield return WaitForDodgeEnd();
            Assert.That(Attack.IsAttacking || Dodge.IsDodging, Is.False);
        }

        [UnityTest]
        public IEnumerator RecoveryCancelKeepsDamageAndDistanceAtThreeTimeSteps()
        {
            foreach (var step in new[] { 1f / 30, 1f / 60, 1f / 120 })
            {
                Time.captureDeltaTime = step;
                Attack.CancelAttack();
                PlayerReceiver.Health.ResetForEncounter();
                var receiver = Target("TargetCenter").GetComponent<DamageReceiver>();
                receiver.Health.ResetForEncounter();
                Teleport(new Vector3(0, 0, 3.6f));
                player.rotation = Quaternion.identity;
                yield return Frames(2);
                yield return ClickLight();
                yield return WaitForCancelElapsed(Attack.Definition.DodgeCancelStartTime);
                Assert.That(receiver.HitCount, Is.EqualTo(1));
                var start = player.position;
                SetKeys(Key.LeftShift);
                yield return Frames(2);
                Assert.That(Dodge.IsDodging && !Attack.IsAttacking, Is.True);
                SetKeys();
                yield return WaitForDodgeEnd();
                Assert.That(HorizontalDistance(start, player.position), Is.EqualTo(3).Within(0.02f));
                Assert.That(receiver.HitCount, Is.EqualTo(1));
                Assert.That(receiver.TotalDamage, Is.EqualTo(10));
                Assert.That(Attack.Combo.NextIndex, Is.EqualTo(1));
                Debug.Log($"[DodgeCancel] simulated step={step:F6}s; damage=10; distance={HorizontalDistance(start, player.position):F6}m");
            }
        }

        private IEnumerator WaitForCancelElapsed(float target)
        {
            for (var frame = 0; frame < 240 && Attack.IsAttacking && Attack.Elapsed < target; frame++)
                yield return null;
            Assert.That(Attack.IsAttacking, Is.True, "等待取消窗口前攻击不应结束。");
            Assert.That(Attack.Elapsed, Is.GreaterThanOrEqualTo(target));
        }

        // 仅替换测试实例引用，所有边界参数写入临时克隆，避免测试污染共享资产。
        private sealed class CancelDefinitionScope : IDisposable
        {
            private readonly PlayerAttackController attacks;
            private readonly AttackDefinition original;
            public AttackDefinition Asset { get; }

            public CancelDefinitionScope(PlayerAttackController attacks)
            {
                this.attacks = attacks;
                original = attacks.GetLightAttack(0);
                Asset = Object.Instantiate(original);
                var data = new SerializedObject(Asset);
                data.FindProperty("windup").floatValue = 0.125f;
                data.FindProperty("active").floatValue = 0.125f;
                data.FindProperty("recovery").floatValue = 0.5f;
                data.ApplyModifiedPropertiesWithoutUndo();
                Configure(true, 0.5f);
                Bind(Asset);
            }

            public void Configure(bool enabled, float ratio)
            {
                var data = new SerializedObject(Asset);
                data.FindProperty("dodgeCancelEnabled").boolValue = enabled;
                data.FindProperty("dodgeCancelRecoveryStart").floatValue = ratio;
                data.ApplyModifiedPropertiesWithoutUndo();
            }

            private void Bind(AttackDefinition definition)
            {
                var data = new SerializedObject(attacks);
                data.FindProperty("lightAttack").objectReferenceValue = definition;
                data.ApplyModifiedPropertiesWithoutUndo();
            }

            public void Dispose()
            {
                if (attacks != null)
                {
                    attacks.CancelAttack();
                    Bind(original);
                }
                Object.Destroy(Asset);
            }
        }
    }
}
#endif
