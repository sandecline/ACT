#if UNITY_EDITOR
using System.Collections;
using NUnit.Framework;
using UnityARPG.Combat;
using UnityEditor;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.TestTools;

namespace UnityARPG.Tests
{
    public partial class PlayerLocomotionTests
    {
        [UnityTest]
        public IEnumerator ContinuationChainsFirstThreeDodgeIntoNextLights()
        {
            Teleport(new Vector3(-4, 0, -4));
            yield return Frames(2);
            double previousDeadline = 0;
            for (var index = 0; index < 3; index++)
            {
                yield return ClickLight();
                Assert.That(Attack.CurrentAttackIndex, Is.EqualTo(index));
                Assert.That(Attack.Combo.DodgePreservationUsed, Is.False, "新轻击消费旧机会。");
                yield return WaitForCancelElapsed(Attack.Definition.DodgeCancelStartTime);
                yield return PressContinuationDodge(Key.D);
                Assert.That(Attack.Combo.DodgePreservationUsed, Is.True);
                Assert.That(Attack.Combo.NextIndex, Is.EqualTo(index + 1));
                Assert.That(Attack.Combo.ExpiresAt, Is.GreaterThan(previousDeadline));
                previousDeadline = Attack.Combo.ExpiresAt;
                yield return WaitForDodgeEnd();
                Assert.That(Attack.Combo.Remaining, Is.GreaterThan(0.45f).And.LessThan(0.65f));
            }
            // 四刀加四次闪避已超过初始体力，单独补足费用以验证末刀取消。
            Attack.Stamina.Restore(40);
            yield return ClickLight();
            Assert.That(Attack.CurrentAttackIndex, Is.EqualTo(3));
            Assert.That(Attack.Combo.DodgePreservationUsed, Is.False);
            yield return WaitForCancelElapsed(Attack.Definition.DodgeCancelStartTime);
            yield return PressContinuationDodge();
            AssertContinuationCleared();
        }

        [UnityTest]
        public IEnumerator ContinuationAfterNaturalRecoveryExpiresWithoutRevival()
        {
            Teleport(new Vector3(-4, 0, -4));
            yield return Frames(2);
            yield return ClickLight();
            yield return WaitForAttackEnd();
            var naturalDeadline = Attack.Combo.ExpiresAt;
            yield return PressContinuationDodge();
            Assert.That(Attack.Combo.ExpiresAt, Is.GreaterThan(naturalDeadline));
            yield return WaitForDodgeEnd();
            Assert.That(Attack.Combo.NextIndex, Is.EqualTo(1));
            yield return ClickLight();
            Assert.That(Attack.CurrentAttackIndex, Is.EqualTo(1));
            yield return WaitForAttackEnd();
            yield return PressContinuationDodge(Key.D);
            yield return WaitForDodgeEnd();
            Assert.That(Attack.Combo.NextIndex, Is.EqualTo(2));
            yield return WaitForContinuationExpiry();
            yield return PressContinuationDodge(Key.D);
            AssertContinuationCleared();
            yield return WaitForDodgeEnd();
            yield return ClickLight();
            Assert.That(Attack.CurrentAttackIndex, Is.Zero);
        }

        [UnityTest]
        public IEnumerator ConsecutiveDodgesNeverRefreshOneProgressEvenWithoutCooldown()
        {
            SetContinuationFloat(Dodge, "cooldown", 0);
            Teleport(new Vector3(-4, 0, -4));
            yield return Frames(2);
            yield return ClickLight();
            yield return WaitForCancelElapsed(Attack.Definition.DodgeCancelStartTime);
            yield return PressContinuationDodge(Key.D);
            var deadline = Attack.Combo.ExpiresAt;
            yield return WaitForDodgeEnd();
            yield return PressContinuationDodge(Key.A);
            Assert.That(Attack.Combo.ExpiresAt, Is.EqualTo(deadline));
            yield return WaitForDodgeEnd();
            Assert.That(Attack.Combo.Remaining, Is.GreaterThan(0).And.LessThan(0.2f));
            yield return PressContinuationDodge(Key.D);
            Assert.That(Attack.Combo.ExpiresAt, Is.EqualTo(deadline));
            yield return WaitForDodgeEnd();
            AssertContinuationCleared();
            yield return PressContinuationDodge(Key.A);
            AssertContinuationCleared();
        }

        [UnityTest]
        public IEnumerator ContinuationContextHasExactDeadlineAndSingleUsePerLight()
        {
            var combo = new ComboContext();
            Assert.That(combo.BeginNext(3), Is.Zero);
            combo.OpenContinuation(0.5f, 10);
            Assert.That(combo.TryPreserveThroughDodge(0.25f, 10.125), Is.True);
            Assert.That(combo.ExpiresAt, Is.EqualTo(10.5), "较短续势不能缩短自然期限。");
            Assert.That(combo.TryPreserveThroughDodge(100, 10.25), Is.False);
            Assert.That(combo.ExpiresAt, Is.EqualTo(10.5));
            combo.Tick(10.5 - 1.0 / 1024);
            Assert.That(combo.NextIndex, Is.EqualTo(1));
            combo.Tick(10.5);
            Assert.That(combo.NextIndex, Is.Zero, "截止时刻本身已过期。");
            Assert.That(combo.TryPreserveThroughDodge(1, 10.5), Is.False);
            Assert.That(combo.BeginNext(3), Is.Zero);
            combo.OpenContinuation(0.35f, 20, 1);
            Assert.That(combo.DodgePreservationUsed, Is.True);
            Assert.That(combo.BeginNext(3), Is.EqualTo(1));
            Assert.That(combo.DodgePreservationUsed, Is.False);
            combo.OpenContinuation(0.35f, 30, 1);
            Assert.That(combo.ExpiresAt, Is.EqualTo(31));
            Assert.That(combo.BeginNext(3), Is.EqualTo(2));
            combo.OpenContinuation(0.35f, 40, 1);
            Assert.That(combo.NextIndex, Is.Zero);
            Assert.That(combo.DodgePreservationUsed, Is.False);
            yield return null;
        }

        [UnityTest]
        public IEnumerator ContinuationRejectsInvalidDurationAndSupportsZeroNaturalWindow()
        {
            var combo = new ComboContext();
            combo.BeginNext(3);
            combo.OpenContinuation(0.5f, 10);
            foreach (var duration in new[] { 0, -1, float.NaN, float.PositiveInfinity })
            {
                Assert.That(combo.TryPreserveThroughDodge(duration, 10.125), Is.False);
                Assert.That(combo.ExpiresAt, Is.EqualTo(10.5));
                Assert.That(combo.DodgePreservationUsed, Is.False);
            }
            SetContinuationFloat(Attack, "dodgeContinuationWindow", -1);
            Assert.That(Attack.DodgeContinuationWindow, Is.Zero);
            SetContinuationFloat(Attack, "dodgeContinuationWindow", float.NaN);
            Assert.That(Attack.DodgeContinuationWindow, Is.EqualTo(1));
            SetContinuationFloat(Attack, "comboContinuationWindow", 0);
            Teleport(new Vector3(-4, 0, -4));
            yield return Frames(2);
            yield return ClickLight();
            yield return WaitForCancelElapsed(Attack.Definition.DodgeCancelStartTime);
            yield return PressContinuationDodge();
            Assert.That(Attack.Combo.DodgePreservationUsed, Is.True);
            yield return WaitForDodgeEnd();
            yield return ClickLight();
            Assert.That(Attack.CurrentAttackIndex, Is.EqualTo(1), "自然窗口为 0 不应禁用合法攻击取消的续势。");
        }

        [UnityTest]
        public IEnumerator HeavyAndFullChargeAfterPreservedSecondLightClearCombo()
        {
            foreach (var charged in new[] { false, true })
            {
                Attack.CancelAttack();
                PlayerReceiver.Health.ResetForEncounter();
                Teleport(new Vector3(-4, 0, -4));
                yield return Frames(2);
                yield return ClickLight();
                yield return WaitForAttackEnd();
                yield return ClickLight();
                Assert.That(Attack.CurrentAttackIndex, Is.EqualTo(1));
                yield return WaitForCancelElapsed(Attack.Definition.DodgeCancelStartTime);
                yield return PressContinuationDodge();
                yield return WaitForDodgeEnd();
                Assert.That(Attack.Combo.NextIndex, Is.EqualTo(2));
                yield return HoldHeavy();
                AssertContinuationCleared();
                if (charged)
                    yield return WaitForFullCharge();
                yield return ReleaseHeavy();
                Assert.That(Attack.CurrentKind, Is.EqualTo(charged ? AttackKind.ChargedHeavy : AttackKind.Heavy));
                yield return WaitForAttackEnd();
                yield return ClickLight();
                Assert.That(Attack.CurrentAttackIndex, Is.Zero);
                yield return WaitForAttackEnd();
            }
        }

        [UnityTest]
        public IEnumerator InvalidDodgeRequestDoesNotAcquireContinuation()
        {
            Teleport(new Vector3(-4, 0, -4));
            yield return Frames(2);
            yield return ClickLight();
            SetKeys(Key.LeftShift);
            yield return WaitForAttackEnd();
            Assert.That(Dodge.IsDodging, Is.False);
            Assert.That(Attack.Combo.DodgePreservationUsed, Is.False);
            Assert.That(Attack.Combo.Remaining, Is.LessThanOrEqualTo(0.35f));
            SetKeys();
            yield return WaitForContinuationExpiry();
            yield return PressContinuationDodge();
            AssertContinuationCleared();
        }

        [UnityTest]
        public IEnumerator ForcedInterruptionsClearContinuationWhileFocusPreservesIt()
        {
            foreach (var interruption in new[] { "hit", "death", "focus", "input", "attack", "dodge", "motor", "healthReset" })
            {
                PlayerReceiver.Health.ResetForEncounter();
                reader.enabled = Attack.enabled = Dodge.enabled = motor.enabled = true;
                Attack.CancelAttack();
                SetKeys();
                InputSystem.QueueStateEvent(mouse, new MouseState());
                reader.SendMessage("OnApplicationFocus", true);
                yield return Capture();
                Teleport(new Vector3(-4, 0, -4));
                yield return Frames(2);
                yield return ClickLight();
                yield return WaitForCancelElapsed(Attack.Definition.DodgeCancelStartTime);
                yield return PressContinuationDodge();
                for (var frame = 0; frame < 30 && Dodge.Elapsed < Dodge.InvulnerabilityEnd; frame++)
                    yield return null;
                Assert.That(Dodge.IsDodging, Is.True);
                Assert.That(Attack.Combo.DodgePreservationUsed, Is.True);
                switch (interruption)
                {
                    case "hit": Assert.That(PlayerReceiver.TryReceiveDamage(10), Is.True); break;
                    case "death": Assert.That(PlayerReceiver.TryReceiveDamage(100), Is.True); break;
                    case "focus":
                        reader.SendMessage("OnApplicationFocus", false);
                        yield return ResumeAfterFocus();
                        Assert.That(Attack.Combo.DodgePreservationUsed, Is.True);
                        yield return WaitForDodgeEnd();
                        yield return Frames(60);
                        continue;
                    case "input": reader.enabled = false; break;
                    case "attack": Attack.enabled = false; break;
                    case "dodge": Dodge.enabled = false; break;
                    case "motor": motor.enabled = false; yield return null; break;
                    case "healthReset": PlayerReceiver.Health.ResetForEncounter(); break;
                }
                AssertContinuationCleared();
            }
        }

        [UnityTest]
        public IEnumerator EncounterReloadClearsOldAndNewContinuationContexts()
        {
            yield return ClickLight();
            yield return WaitForCancelElapsed(Attack.Definition.DodgeCancelStartTime);
            yield return PressContinuationDodge();
            var oldCombo = Attack.Combo;
            Assert.That(oldCombo.DodgePreservationUsed, Is.True);
            yield return ReloadEncounterForTest();
            AssertRestoredEncounter();
            AssertContinuationCleared();
            Assert.That(Attack.Combo, Is.Not.SameAs(oldCombo));
            Assert.That(oldCombo.NextIndex, Is.Zero);
            Assert.That(oldCombo.DodgePreservationUsed, Is.False);
            Assert.That(Attack.DodgeContinuationWindow, Is.EqualTo(1));
        }

        [UnityTest]
        public IEnumerator WallAndLockedTargetLossDoNotRefreshOrClearContinuation()
        {
            Teleport(new Vector3(8.7f, 0, -4));
            yield return Frames(2);
            yield return PressLock();
            Assert.That(Lock.IsLocked, Is.True);
            yield return ClickLight();
            yield return WaitForCancelElapsed(Attack.Definition.DodgeCancelStartTime);
            var start = player.position;
            yield return PressContinuationDodge(Key.D);
            var deadline = Attack.Combo.ExpiresAt;
            Lock.CurrentTarget.gameObject.SetActive(false);
            yield return WaitForDodgeEnd();
            Assert.That(Lock.IsLocked, Is.False);
            Assert.That(player.position.x, Is.InRange(9.5f, 9.75f));
            Assert.That(HorizontalDistance(start, player.position), Is.LessThan(2.95f));
            Assert.That(Attack.Combo.NextIndex, Is.EqualTo(1));
            Assert.That(Attack.Combo.ExpiresAt, Is.EqualTo(deadline));
            yield return WaitForContinuationExpiry();
        }

        [UnityTest]
        public IEnumerator ContinuationUsesScaledGameClockAndExpiresAfterPause()
        {
            yield return ClickLight();
            yield return WaitForCancelElapsed(Attack.Definition.DodgeCancelStartTime);
            yield return PressContinuationDodge();
            yield return WaitForDodgeEnd();
            var deadline = Attack.Combo.ExpiresAt;
            var gameTime = Time.timeAsDouble;
            var scale = Time.timeScale;
            var captureDelta = Time.captureDeltaTime;
            try
            {
                // 取消固定捕获步长，以真实游戏暂停语义检查 scaled clock。
                Time.captureDeltaTime = 0;
                Time.timeScale = 0;
                yield return Frames(5);
                Assert.That(Time.timeAsDouble, Is.EqualTo(gameTime).Within(0.000001));
                Assert.That(Attack.Combo.ExpiresAt, Is.EqualTo(deadline));
                Assert.That(Attack.Combo.NextIndex, Is.EqualTo(1));
            }
            finally
            {
                Time.timeScale = scale;
                Time.captureDeltaTime = captureDelta;
            }
            yield return WaitForContinuationExpiry();
        }

        [UnityTest]
        public IEnumerator ContinuationSelectsSameNextLightAtThreeTimeSteps()
        {
            foreach (var step in new[] { 1f / 30, 1f / 60, 1f / 120 })
            {
                Time.captureDeltaTime = step;
                Attack.CancelAttack();
                PlayerReceiver.Health.ResetForEncounter();
                Teleport(new Vector3(-4, 0, -4));
                yield return Frames(2);
                yield return ClickLight();
                yield return WaitForCancelElapsed(Attack.Definition.DodgeCancelStartTime);
                yield return PressContinuationDodge();
                yield return WaitForDodgeEnd();
                Assert.That(Attack.Combo.NextIndex, Is.EqualTo(1));
                Assert.That(Attack.Combo.Remaining, Is.GreaterThan(0.4f).And.LessThan(0.7f));
                var remaining = Attack.Combo.Remaining;
                yield return ClickLight();
                Assert.That(Attack.CurrentAttackIndex, Is.EqualTo(1));
                Debug.Log($"[Continuation] simulated step={step:F6}s; next light=2; remaining before input={remaining:F6}s");
                yield return WaitForAttackEnd();
            }
        }

        private IEnumerator PressContinuationDodge(params Key[] direction)
        {
            var keys = new Key[direction.Length + 1];
            direction.CopyTo(keys, 0);
            keys[direction.Length] = Key.LeftShift;
            SetKeys(keys);
            yield return Frames(2);
            Assert.That(Dodge.IsDodging && !Attack.IsAttacking, Is.True);
            SetKeys();
        }

        private IEnumerator WaitForContinuationExpiry()
        {
            for (var frame = 0; frame < 300 && Attack.Combo.NextIndex != 0; frame++)
                yield return null;
            AssertContinuationCleared();
        }

        private void AssertContinuationCleared()
        {
            Assert.That(Attack.Combo.NextIndex, Is.Zero);
            Assert.That(Attack.Combo.Remaining, Is.Zero);
            Assert.That(Attack.Combo.ExpiresAt, Is.Zero);
            Assert.That(Attack.Combo.DodgePreservationUsed, Is.False);
        }

        private static void SetContinuationFloat(Object target, string name, float value)
        {
            var data = new SerializedObject(target);
            data.FindProperty(name).floatValue = value;
            data.ApplyModifiedPropertiesWithoutUndo();
        }
    }
}
#endif
