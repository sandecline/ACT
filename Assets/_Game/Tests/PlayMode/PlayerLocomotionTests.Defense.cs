using System.Collections;
using System.Text.RegularExpressions;
using NUnit.Framework;
using UnityARPG.Combat;
using UnityARPG.Input;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace UnityARPG.Tests
{
    public partial class PlayerLocomotionTests
    {
        private IEnumerator HoldGuard()
        {
            SetKeys(Key.F);
            yield return Frames(14);
            Assert.That(Attack.Defense.IsGuarding, Is.True);
        }

        private bool StrikeFrom(float angle)
        {
            var direction = Quaternion.AngleAxis(angle, Vector3.up) * player.forward;
            return PlayerReceiver.TryReceiveMeleeDamage(10, player.position + direction * 2);
        }

        [UnityTest]
        public IEnumerator DefenseBlocksFrontEdgesAndRejectsFlankAndRear()
        {
            yield return HoldGuard();
            Assert.That(HudPart<Text>("StaminaTitle").text, Does.Contain("防御"));
            Assert.That(StrikeFrom(-60) && StrikeFrom(60), Is.True);
            Assert.That(Attack.Stamina.Current, Is.EqualTo(60));
            Assert.That(PlayerReceiver.HitCount, Is.Zero);
            Assert.That(HitReaction.IsStunned, Is.False);
            Assert.That(StrikeFrom(60.1f), Is.True);
            Assert.That(PlayerReceiver.TotalDamage, Is.EqualTo(10));
            Assert.That(Attack.Defense.IsGuarding, Is.False);
            SetKeys();
            yield return Frames(24);
            yield return HoldGuard();
            Assert.That(StrikeFrom(180), Is.True);
            Assert.That(PlayerReceiver.TotalDamage, Is.EqualTo(20));
            Assert.That(HitReaction.IsGuardBroken, Is.False);
        }

        [UnityTest]
        public IEnumerator DefenseRealEnemySpendsOnceAndBreakAppliesOneHalfHit()
        {
            using var file = new AttackConfigFile();
            file.UseForReloads(typeof(PlayerStamina));
            file.Write(@"{""staminaMaximum"":20,""staminaRecovery"":0}");
            yield return ReloadForAttackConfig();
            yield return HoldGuard();
            EnemyAttack.enabled = true;
            yield return WaitForEnemyPhase(AttackPhase.Recovery);
            Assert.That(Attack.Stamina.Current, Is.EqualTo(0));
            Assert.That(PlayerReceiver.HitCount, Is.Zero);
            Assert.That(Attack.Defense.IsGuarding, Is.True);
            yield return WaitForEnemyEnd();
            yield return WaitForEnemyPhase(AttackPhase.Active);
            yield return Frames(2);
            Assert.That(PlayerReceiver.HitCount, Is.EqualTo(1));
            Assert.That(PlayerReceiver.TotalDamage, Is.EqualTo(5));
            Assert.That(HitReaction.Remaining, Is.InRange(1.14f, 1.21f));
            Assert.That(HitReaction.IsGuardBroken && !Attack.Defense.IsGuarding, Is.True);
            Assert.That(HudPart<Text>("StaminaTitle").text, Does.Contain("破防"));
            UiEvidenceCapture.Save("Defense/GuardBreak.png");
            yield return WaitForEnemyPhase(AttackPhase.Recovery);
            EnemyAttack.enabled = false;
            SetKeys();
            Assert.That(PlayerReceiver.HitCount, Is.EqualTo(1));
            yield return Frames(76);
            Assert.That(HitReaction.IsGuardBroken || HitReaction.IsStunned, Is.False);
        }

        [UnityTest]
        public IEnumerator DefenseBreakKeepsDebtAndClearsContinuation()
        {
            using var file = new AttackConfigFile();
            file.UseForReloads(typeof(PlayerStamina));
            file.Write(@"{""staminaMaximum"":8,""staminaRecovery"":0}");
            yield return ReloadForAttackConfig();
            yield return ClickLight();
            yield return WaitForRecoveryTail();
            yield return HoldGuard();
            Assert.That(Attack.Stamina.Current, Is.EqualTo(-2));
            Assert.That(Attack.Combo.NextIndex, Is.EqualTo(1));
            Assert.That(StrikeFrom(0), Is.True);
            Assert.That(PlayerReceiver.TotalDamage, Is.EqualTo(5));
            Assert.That(Attack.Stamina.Current, Is.EqualTo(-2));
            Assert.That(Attack.Combo.NextIndex, Is.Zero);
            Assert.That(HitReaction.IsGuardBroken, Is.True);
            PlayerReceiver.Health.ResetForEncounter();
            Assert.That(HitReaction.IsGuardBroken || Attack.Defense.IsGuarding, Is.False);
        }

        [UnityTest]
        public IEnumerator DefenseRechecksCancelWindowAndClearsComboOnlyOnBlock()
        {
            yield return ClickLight();
            SetKeys(Key.F);
            yield return Frames(4);
            Assert.That(Attack.IsAttacking && !Attack.Defense.IsGuarding, Is.True);
            yield return WaitForCancelElapsed(Attack.Timing.DodgeCancelStartTime);
            yield return Frames(2);
            Assert.That(!Attack.IsAttacking && Attack.Defense.IsGuarding, Is.True);
            Assert.That(Attack.Combo.NextIndex, Is.EqualTo(1));
            yield return Frames(11);
            Assert.That(StrikeFrom(0), Is.True);
            Assert.That(Attack.Combo.NextIndex, Is.Zero);
            Assert.That(Attack.Stamina.Current, Is.EqualTo(72));
            Assert.That(PlayerReceiver.HitCount, Is.Zero);
        }

        [UnityTest]
        public IEnumerator DefenseLosesToDodgeAndWinsAgainstAttackAfterRemap()
        {
            var draft = new BindingSettingsDraft(RuntimeBindings);
            SetDraft(draft, "防御", "<Keyboard>/k");
            Assert.That(draft.TrySave(out var error), Is.True, error);
            yield return Frames(2);
            SetKeys(Key.F);
            yield return Frames(2);
            Assert.That(Attack.Defense.IsGuarding, Is.False);
            SetKeys(Key.K);
            yield return ClickLight();
            Assert.That(Attack.Defense.IsGuarding && !Attack.IsAttacking, Is.True);
            Assert.That(HudPart<Text>("Hint").text, Does.Contain("K 防御"));
            SetKeys(Key.K, Key.LeftShift);
            yield return Frames(2);
            Assert.That(Dodge.IsDodging && !Attack.Defense.IsGuarding, Is.True);
            Assert.That(Attack.Stamina.Current, Is.EqualTo(84));
            SetKeys();
            yield return WaitForDodgeEnd();
            Assert.That(Attack.IsAttacking || Attack.Defense.IsGuarding, Is.False);
        }

        [UnityTest]
        public IEnumerator DefenseSlowRecoveryDisablesSprintAndStopsOnPauseOrFocusLoss()
        {
            Teleport(new Vector3(-4, 0, -4));
            yield return Frames(2);
            yield return HoldGuard();
            Assert.That(StrikeFrom(0), Is.True);
            var start = Time.timeAsDouble;
            SetKeys(Key.F, Key.W, Key.LeftCtrl);
            yield return Frames(60);
            Assert.That(Attack.Stamina.IsSprinting, Is.False);
            Assert.That(Attack.Stamina.Current, Is.EqualTo(80 + (Time.timeAsDouble - start - 0.65) * 8).Within(0.01));
            yield return TogglePause();
            Assert.That(Attack.Defense.IsGuarding, Is.False);
            yield return TogglePause();
            yield return HoldGuard();
            reader.SendMessage("OnApplicationFocus", false);
            Assert.That(Attack.Defense.IsGuarding, Is.False);
        }

        [UnityTest]
        public IEnumerator DefenseTuningChangesGuardBreakAndInvalidFileRollsBack()
        {
            using var file = new AttackConfigFile();
            file.UseForReloads(typeof(PlayerDefense));
            file.Write(@"{""guardAngle"":60,""guardCost"":101,""breakDamageRatio"":0.25,""breakStun"":0.6}");
            yield return ReloadForAttackConfig();
            yield return HoldGuard();
            Assert.That(StrikeFrom(30), Is.True);
            Assert.That(Attack.Stamina.Current, Is.Zero);
            Assert.That(PlayerReceiver.TotalDamage, Is.EqualTo(2.5f));
            Assert.That(HitReaction.Remaining, Is.EqualTo(0.6f).Within(0.001f));
            var version = Attack.ConfigVersion;
            SetKeys();
            file.Write(@"{""guardAngle"":361}");
            LogAssert.Expect(LogType.Warning, new Regex(@"Defense\.json.*上一次有效配置.*guardAngle"));
            yield return ReloadForAttackConfig();
            Assert.That(Attack.ConfigVersion, Is.EqualTo(version));
            yield return HoldGuard();
            Assert.That(StrikeFrom(31), Is.True);
            Assert.That(PlayerReceiver.TotalDamage, Is.EqualTo(10));
        }
    }
}
