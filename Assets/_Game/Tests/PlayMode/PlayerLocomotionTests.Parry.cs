using System.Collections;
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
        private IEnumerator TapParry()
        {
            SetKeys(Key.F);
            yield return null;
            SetKeys();
            yield return null;
        }

        [UnityTest]
        public IEnumerator ParryRealEnemyTapBeforeContactAtThreeSteps()
        {
            foreach (var fps in new[] { 30, 60, 120 })
            {
                Time.captureDeltaTime = 1f / fps;
                Teleport(new Vector3(0, 0, 3.6f));
                PlayerReceiver.Health.ResetForEncounter();
                yield return Frames(2);
                EnemyAttack.enabled = true;
                yield return WaitForEnemyPhase(AttackPhase.Windup);
                for (var i = 0; i < 200 && EnemyAttack.Elapsed < EnemyAttack.Timing.Windup - 0.09f; i++)
                    yield return null;
                yield return TapParry();
                yield return WaitForEnemyPhase(AttackPhase.Active);
                yield return Frames(2);
                Assert.That(Attack.Defense.SuccessfulParries, Is.EqualTo(1), $"步长 1/{fps}");
                Assert.That(Attack.Spirit.Current, Is.EqualTo(30));
                Assert.That(PlayerReceiver.HitCount, Is.Zero);
                Assert.That(HudPart<Text>("StaminaTitle").text, Is.EqualTo("弹反成功"));
                if (fps == 60) UiEvidenceCapture.Save("Defense/ParrySuccess.png");
                yield return WaitForEnemyPhase(AttackPhase.Recovery);
                Assert.That(Attack.Defense.SuccessfulParries, Is.EqualTo(1));
                Assert.That(Attack.Stamina.Current, Is.EqualTo(100));
                EnemyAttack.enabled = false;
            }
        }

        [UnityTest]
        public IEnumerator ParryTwoFreshPressesRepayDebtWithoutPermittingAnotherOverdraft()
        {
            using var file = new AttackConfigFile();
            file.UseForReloads(typeof(PlayerStamina));
            file.Write(@"{""staminaMaximum"":8,""staminaRecovery"":0}");
            yield return ReloadForAttackConfig();
            yield return Frames(2);
            SetKeys(Key.LeftShift);
            yield return Frames(2);
            SetKeys();
            yield return WaitForDodgeEnd();
            Assert.That(Attack.Stamina.Current, Is.EqualTo(-12));
            yield return TapParry();
            Assert.That(StrikeFrom(0), Is.True);
            Assert.That(Attack.Stamina.Current, Is.EqualTo(-2));
            Assert.That(Attack.Stamina.CanAct, Is.False);
            yield return ClickLight();
            Assert.That(Attack.IsAttacking, Is.False);
            yield return TapParry();
            Assert.That(StrikeFrom(-50), Is.True);
            Assert.That(Attack.Stamina.Current, Is.EqualTo(8));
            Assert.That(Attack.Defense.SuccessfulParries, Is.EqualTo(2));
            Assert.That(PlayerReceiver.TotalDamage, Is.Zero);
            yield return ClickLight();
            Assert.That(Attack.CurrentAttackIndex, Is.Zero);
        }

        [UnityTest]
        public IEnumerator ParryHeldButtonRevertsToBlockAndRequiresNewPress()
        {
            SetKeys(Key.F);
            yield return null;
            Assert.That(StrikeFrom(0), Is.True);
            Assert.That(Attack.Defense.IsParrying, Is.False);
            Assert.That(StrikeFrom(0), Is.True);
            Assert.That(Attack.Defense.SuccessfulParries, Is.EqualTo(1));
            Assert.That(Attack.Stamina.Current, Is.EqualTo(80));
            yield return Frames(4);
            Assert.That(Attack.Defense.IsParrying, Is.False);
            SetKeys();
            yield return null;
            SetKeys(Key.F);
            yield return null;
            Assert.That(StrikeFrom(0), Is.True);
            Assert.That(Attack.Defense.SuccessfulParries, Is.EqualTo(2));
            Assert.That(Attack.Stamina.Current, Is.EqualTo(90));
        }

        [UnityTest]
        public IEnumerator ParryExclusiveEndAndMissCooldownDoNotBufferPresses()
        {
            using var file = new AttackConfigFile();
            file.UseForReloads(typeof(PlayerDefense));
            file.Write(@"{""parryWindow"":0.125,""missCooldown"":0.25}");
            yield return ReloadForAttackConfig();
            Time.captureDeltaTime = 1f / 64;
            yield return Frames(2);
            SetKeys(Key.F);
            yield return null;
            yield return Frames(7);
            Assert.That(Attack.Defense.IsParrying, Is.True);
            yield return null;
            Assert.That(Attack.Defense.IsParrying, Is.False);
            Assert.That(Attack.Defense.CooldownRemaining, Is.EqualTo(0.25).Within(0.0001));
            Assert.That(StrikeFrom(0), Is.True);
            Assert.That(Attack.Stamina.Current, Is.EqualTo(80));
            SetKeys();
            yield return Frames(14);
            SetKeys(Key.F);
            yield return Frames(3);
            Assert.That(Attack.Defense.CooldownRemaining, Is.Zero);
            Assert.That(Attack.Defense.IsGuarding && !Attack.Defense.IsParrying, Is.True);
            SetKeys();
            yield return null;
            yield return TapParry();
            Assert.That(Attack.Defense.IsParrying, Is.True);
        }

        [UnityTest]
        public IEnumerator ParryRefreshesOnlyLiveComboAndNeverRestoresExpiredLight()
        {
            yield return ClickLight();
            yield return WaitForAttackEnd();
            yield return TapParry();
            Assert.That(StrikeFrom(0), Is.True);
            var first = Attack.Combo.ExpiresAt;
            Assert.That(first - Time.timeAsDouble, Is.EqualTo(1.8).Within(0.001));
            Assert.That(Attack.Combo.NextIndex, Is.EqualTo(1));
            yield return Frames(12);
            Assert.That(HudPanelVisible("ContinuationPanel"), Is.True);
            yield return TapParry();
            Assert.That(StrikeFrom(0), Is.True);
            Assert.That(Attack.Combo.ExpiresAt, Is.GreaterThan(first));
            Assert.That(Attack.Combo.Remaining, Is.EqualTo(1.8f).Within(0.001f));
            yield return Frames(115);
            Assert.That(Attack.Combo.NextIndex, Is.Zero);
            yield return TapParry();
            Assert.That(StrikeFrom(0), Is.True);
            Assert.That(Attack.Combo.NextIndex, Is.Zero);
            Assert.That(Attack.Combo.ExpiresAt, Is.Zero);
            Assert.That(Attack.Defense.SuccessfulParries, Is.EqualTo(3));
        }

        [UnityTest]
        public IEnumerator ParryEarlyWindupPressCanOnlyGuardAtCancelWindow()
        {
            yield return ClickLight();
            SetKeys(Key.F);
            yield return Frames(2);
            Assert.That(Attack.IsAttacking && !Attack.Defense.IsParrying, Is.True);
            yield return WaitForCancelElapsed(Attack.Timing.DodgeCancelStartTime);
            yield return Frames(2);
            Assert.That(Attack.Defense.IsGuarding && !Attack.Defense.IsParrying, Is.True);
            Assert.That(StrikeFrom(0), Is.True);
            Assert.That(Attack.Defense.SuccessfulParries, Is.Zero);
            Assert.That(Attack.Stamina.Current, Is.EqualTo(70));
        }

        [UnityTest]
        public IEnumerator ParryTapWithinOneUpdateIsCanceledByPauseAndIgnoresRearHit()
        {
            InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.F));
            InputSystem.QueueStateEvent(keyboard, new KeyboardState());
            yield return null;
            Assert.That(Attack.Defense.IsParrying && !Attack.Defense.IsGuarding, Is.True);
            yield return TogglePause();
            Assert.That(Attack.Defense.IsParrying, Is.False);
            yield return TogglePause();
            Assert.That(Attack.Defense.IsParrying, Is.False);
            PlayerReceiver.Health.ResetForEncounter();
            yield return TapParry();
            Assert.That(Attack.Defense.IsParrying, Is.True);
            Assert.That(StrikeFrom(180), Is.True);
            Assert.That(Attack.Defense.SuccessfulParries, Is.Zero);
            Assert.That(Attack.Defense.IsParrying, Is.False);
            Assert.That(PlayerReceiver.TotalDamage, Is.EqualTo(10));
        }
    }
}
