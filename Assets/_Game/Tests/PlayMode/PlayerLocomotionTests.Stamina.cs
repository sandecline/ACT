using System.Collections;
using System.Text.RegularExpressions;
using NUnit.Framework;
using UnityARPG.Combat;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace UnityARPG.Tests
{
    public partial class PlayerLocomotionTests
    {
        [UnityTest]
        public IEnumerator StaminaDebtRejectsFurtherActionsUntilTwoRestores()
        {
            using var file = new AttackConfigFile();
            file.UseForReloads(typeof(PlayerStamina));
            file.Write(@"{""staminaMaximum"":8,""staminaRecovery"":0}");
            yield return ReloadForAttackConfig();
            Teleport(new Vector3(-4, 0, -4));
            yield return Frames(2);
            var stamina = Attack.Stamina;
            SetKeys(Key.LeftShift);
            yield return Frames(2);
            Assert.That(Dodge.IsDodging, Is.True);
            Assert.That(stamina.Current, Is.EqualTo(-12));
            SetKeys();
            yield return WaitForDodgeEnd();
            yield return Frames(24);
            Assert.That(Dodge.StartBlockReason, Is.EqualTo(ActionBlockReason.Exhausted));
            Assert.That(HudPart<Text>("StaminaValue").text, Is.EqualTo("0 / 8"));
            Assert.That(HudFill("StaminaFill"), Is.Zero);
            yield return ClickLight();
            Assert.That(Attack.IsAttacking || Attack.HasBufferedLight, Is.False);
            stamina.Restore(10);
            Assert.That(stamina.Current, Is.EqualTo(-2));
            SetKeys(Key.LeftShift);
            InputSystem.QueueStateEvent(mouse, new MouseState().WithButton(MouseButton.Right));
            yield return Frames(2);
            Assert.That(Dodge.IsDodging || Dodge.HasBufferedDodge || Attack.IsCharging, Is.False);
            SetKeys();
            yield return ReleaseHeavy();
            stamina.Restore(10);
            Assert.That(stamina.Current, Is.EqualTo(8));
            yield return ClickLight();
            Assert.That(Attack.IsAttacking, Is.True);
            Assert.That(stamina.Current, Is.EqualTo(-2));
            yield return WaitForRecoveryTail();
            SetKeys(Key.LeftShift);
            yield return ClickLight();
            Assert.That(Attack.IsAttacking && !Dodge.IsDodging && !Attack.HasBufferedLight, Is.True);
            SetKeys();
            yield return WaitForAttackEnd();
            PlayerReceiver.Health.ResetForEncounter();
            yield return Frames(2);
            Assert.That(stamina.Current, Is.EqualTo(8));
            Assert.That(HudFill("StaminaFill"), Is.EqualTo(1));
        }

        [UnityTest]
        public IEnumerator StaminaCostsApplyPerCommittedLightAndOncePerFinalThrust()
        {
            Teleport(new Vector3(-4, 0, -4));
            yield return Frames(2);
            var stamina = Attack.Stamina;
            yield return ClickLight();
            Assert.That(stamina.Current, Is.EqualTo(92));
            yield return WaitForRecoveryTail();
            yield return ClickLight();
            Assert.That(stamina.Current, Is.EqualTo(92), "缓存不预扣。");
            yield return WaitForAttackIndex(1);
            Assert.That(stamina.Current, Is.EqualTo(84));
            yield return WaitForRecoveryTail();
            yield return ClickLight();
            yield return WaitForAttackIndex(2);
            Assert.That(stamina.Current, Is.EqualTo(73));
            yield return WaitForAttackEnd();
            PlayerReceiver.Health.ResetForEncounter();
            yield return HoldHeavy();
            Assert.That(stamina.Current, Is.EqualTo(100));
            yield return ReleaseHeavy();
            Assert.That(stamina.Current, Is.EqualTo(82));
            yield return WaitForAttackEnd();
            PlayerReceiver.Health.ResetForEncounter();
            yield return HoldHeavy();
            yield return WaitForFullCharge();
            yield return Frames(2);
            Assert.That(stamina.Current, Is.EqualTo(76));
            yield return ReleaseHeavy();
            Assert.That(stamina.Current, Is.EqualTo(76));
        }

        [UnityTest]
        public IEnumerator StaminaCanceledChargeIsFreeAndCommittedDodgeIsNotRefunded()
        {
            Teleport(new Vector3(-4, 0, -4));
            yield return Frames(2);
            var stamina = Attack.Stamina;
            yield return HoldHeavy();
            Assert.That(PlayerReceiver.TryReceiveDamage(1), Is.True);
            yield return ReleaseHeavy();
            Assert.That(stamina.Current, Is.EqualTo(100));
            yield return Frames(24);
            yield return ClickLight();
            yield return WaitForCancelElapsed(Attack.Timing.DodgeCancelStartTime - 0.08f);
            SetKeys(Key.LeftShift);
            yield return null;
            Assert.That(Dodge.HasBufferedDodge, Is.True);
            Assert.That(stamina.Current, Is.EqualTo(92));
            SetKeys();
            for (var frame = 0; frame < 8 && !Dodge.IsDodging; frame++) yield return null;
            Assert.That(Dodge.IsDodging, Is.True);
            Assert.That(stamina.Current, Is.EqualTo(76));
            Assert.That(PlayerReceiver.TryReceiveDamage(1), Is.True);
            Assert.That(Dodge.IsDodging, Is.False);
            Assert.That(stamina.Current, Is.EqualTo(76));
        }

        [UnityTest]
        public IEnumerator StaminaRecoveryRespectsExhaustionPauseAndFractionalTime()
        {
            using var file = new AttackConfigFile();
            file.UseForReloads(typeof(PlayerStamina));
            file.Write(@"{""staminaMaximum"":8,""staminaRecovery"":20,""exhaustedDelay"":1.3}");
            yield return ReloadForAttackConfig();
            Time.captureDeltaTime = 1f / 32;
            yield return Frames(2);
            var stamina = Attack.Stamina;
            SetKeys(Key.LeftShift);
            yield return null;
            var start = Time.timeAsDouble;
            SetKeys();
            yield return WaitForDodgeEnd();
            yield return TogglePause();
            var frozen = Time.timeAsDouble;
            yield return Frames(8);
            Assert.That(Time.timeAsDouble, Is.EqualTo(frozen));
            Assert.That(stamina.Current, Is.EqualTo(-12));
            yield return TogglePause();
            // 暂停助手恢复为 60 Hz，按对局时间核对延迟与偿债，避免依赖暂停前帧率。
            for (var i = 0; i < 100 && Time.timeAsDouble - start < 1.3; i++)
            {
                Assert.That(stamina.Current, Is.EqualTo(-12));
                yield return null;
            }
            yield return Frames(10);
            Assert.That(stamina.Current, Is.EqualTo(-12 + (Time.timeAsDouble - start - 1.3) * 20).Within(0.002));
            Assert.That(stamina.CanAct, Is.False);
            for (var i = 0; i < 90 && Time.timeAsDouble - start < 2.32; i++) yield return null;
            Assert.That(stamina.Current, Is.EqualTo(8));
        }

        [UnityTest]
        public IEnumerator StaminaSprintCostsOnlyMovingTimeAndCannotOverdraw()
        {
            using var file = new AttackConfigFile();
            file.UseForReloads(typeof(PlayerStamina));
            file.Write(@"{""staminaMaximum"":5,""staminaRecovery"":0,""sprintCostPerSecond"":8}");
            yield return ReloadForAttackConfig();
            Time.captureDeltaTime = 1f / 32;
            Teleport(new Vector3(-4, 0, -4));
            var stamina = Attack.Stamina;
            SetKeys(Key.LeftCtrl);
            yield return Frames(8);
            Assert.That(stamina.Current, Is.EqualTo(5));
            SetKeys(Key.W, Key.LeftCtrl);
            for (var tick = 0; tick < 16; tick++) yield return null;
            Assert.That(stamina.Current, Is.EqualTo(1).Within(0.001f));
            Assert.That(stamina.IsSprinting, Is.True);
            yield return Frames(10);
            Assert.That(stamina.Current, Is.Zero);
            Assert.That(stamina.IsSprinting, Is.False);
            Assert.That(motor.PlanarVelocity.magnitude, Is.EqualTo(3.5f).Within(0.01f));
            SetKeys();
        }

        [UnityTest]
        public IEnumerator StaminaHudAndRecoveryRespectBusyTimeAndReset()
        {
            var stamina = Attack.Stamina;
            yield return HoldHeavy();
            yield return WaitForFullCharge();
            yield return ReleaseHeavy();
            yield return Frames(4);
            Assert.That(HudPart<Text>("StaminaValue").text, Is.EqualTo("76 / 100"));
            Assert.That(HudFill("StaminaFill"), Is.EqualTo(0.76f).Within(0.001f));
            UiEvidenceCapture.Save("Stamina/ChargedThrust.png");
            yield return WaitForRecoveryTail(0.04f);
            Assert.That(stamina.Current, Is.EqualTo(76), "即使恢复延迟已过，攻击中也不自然回复。");
            yield return WaitForAttackEnd();
            yield return Frames(12);
            Assert.That(stamina.Current, Is.InRange(81f, 84f));
            yield return ReloadForAttackConfig();
            Assert.That(Attack.Stamina, Is.Not.SameAs(stamina));
            Assert.That(Attack.Stamina.Current, Is.EqualTo(100));
        }

        [UnityTest]
        public IEnumerator StaminaConfigRejectsInvalidGroupAndRepairedFileTakesEffect()
        {
            using var file = new AttackConfigFile();
            file.UseForReloads(typeof(PlayerStamina));
            file.Write(@"{""staminaMaximum"":55,""light1Cost"":13}");
            yield return ReloadForAttackConfig();
            var version = Attack.ConfigVersion;
            file.WriteGroup("{}", @"{""distance"":2}", "{}", @"{""staminaMaximum"":0}");
            yield return ClickLight();
            Assert.That(Attack.Stamina.Current, Is.EqualTo(42));
            LogAssert.Expect(LogType.Warning, new Regex(@"Player\.json.*上一次有效配置.*staminaMaximum"));
            yield return ReloadForAttackConfig();
            Assert.That(Attack.ConfigVersion, Is.EqualTo(version));
            Assert.That(Attack.Stamina.Current, Is.EqualTo(55));
            Assert.That(Dodge.Distance, Is.EqualTo(3));
            file.Write(@"{""staminaMaximum"":40,""light1Cost"":40}");
            yield return ReloadForAttackConfig();
            Assert.That(Attack.ConfigVersion, Is.Not.EqualTo(version));
            Assert.That(Dodge.Distance, Is.EqualTo(2));
            yield return ClickLight();
            Assert.That(Attack.Stamina.Current, Is.Zero);
            Assert.That(Attack.Stamina.CanAct, Is.False);
        }
    }
}
