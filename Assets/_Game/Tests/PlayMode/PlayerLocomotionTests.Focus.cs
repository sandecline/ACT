using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.TestTools;

namespace UnityARPG.Tests
{
    public partial class PlayerLocomotionTests
    {
        private IEnumerator ResumeAfterFocus()
        {
            Assert.That(Pause.IsPaused && reader.IsMenuPaused && !reader.IsGameplayActive, Is.True);
            Assert.That(Time.timeScale, Is.Zero);
            reader.SendMessage("OnApplicationFocus", true);
            yield return Frames(3);
            Assert.That(Pause.IsPaused && !reader.IsGameplayActive, Is.True);
            SetKeys(Key.Escape);
            yield return null;
            SetKeys();
            yield return Frames(2);
            Assert.That(!Pause.IsPaused && reader.IsGameplayActive, Is.True);
        }

        [UnityTest]
        public IEnumerator FocusFreezesHealingBeforeAndAfterCommitAndRequiresFreshConfirmation()
        {
            yield return InjureAndRecover(60);
            yield return StartDrinking();
            yield return Frames(44);
            var potion = Attack.Healing;
            var elapsed = potion.Elapsed;
            reader.SendMessage("OnApplicationFocus", false);
            reader.SendMessage("OnApplicationFocus", false);
            Assert.That(Pause.IsPaused && !reader.HasFocus, Is.True);
            Assert.That(Time.timeScale, Is.Zero);
            SetKeys(Key.Enter, Key.Escape);
            InputSystem.QueueStateEvent(mouse, new MouseState().WithButton(MouseButton.Left));
            yield return Frames(45);
            reader.SendMessage("OnApplicationFocus", true);
            reader.SendMessage("OnApplicationFocus", true);
            yield return Frames(30);
            Assert.That(Pause.IsPaused && !reader.IsGameplayActive, Is.True);
            SetKeys();
            InputSystem.QueueStateEvent(mouse, new MouseState());
            yield return Frames(5);
            Assert.That(potion.Elapsed, Is.EqualTo(elapsed));
            Assert.That(potion.Remaining, Is.EqualTo(5));
            Assert.That(PlayerReceiver.Health.Current, Is.EqualTo(40));
            UiEvidenceCapture.Save("Focus/Paused.png");
            yield return UiClick(Pause.transform, "ResumePractice");
            Assert.That(Time.timeScale, Is.EqualTo(1));
            for (var i = 0; i < 30 && !potion.Applied; i++) yield return null;
            Assert.That(potion.Active && potion.Applied, Is.True);
            reader.SendMessage("OnApplicationFocus", false);
            yield return Frames(40);
            Assert.That(potion.Active && potion.Applied, Is.True);
            yield return ResumeAfterFocus();
            yield return Frames(60);
            Assert.That(potion.Active || Attack.IsAttacking, Is.False);
            Assert.That(potion.Remaining, Is.EqualTo(4));
            Assert.That(potion.TotalRestored, Is.EqualTo(35));
            Assert.That(PlayerReceiver.Health.Current, Is.EqualTo(75));
        }

        [UnityTest]
        public IEnumerator FocusResumeSuppressesHeldGameplayAndReleaseUntilFreshPress()
        {
            yield return InjureAndRecover(30);
            var position = player.position;
            reader.SendMessage("OnApplicationFocus", false);
            reader.SendMessage("OnApplicationFocus", true);
            yield return Frames(4);
            SetKeys(Key.W, Key.LeftCtrl, Key.F, Key.LeftShift, Key.R, Key.Escape);
            InputSystem.QueueStateEvent(mouse, new MouseState().WithButton(MouseButton.Right).WithButton(MouseButton.Middle));
            yield return Frames(6);
            Assert.That(reader.IsGameplayActive, Is.True);
            Assert.That(Attack.IsAttacking || Attack.IsCharging || Attack.Healing.Active || Attack.Defense.IsGuarding, Is.False);
            Assert.That(Lock.IsLocked || Dodge.IsDodging || reader.SprintHeld, Is.False);
            Assert.That(HorizontalDistance(position, player.position), Is.LessThan(0.001f));
            SetKeys();
            InputSystem.QueueStateEvent(mouse, new MouseState());
            yield return Frames(12);
            Assert.That(Attack.IsAttacking || Attack.IsCharging || Attack.Healing.Active, Is.False);
            yield return ClickHeavy();
            Assert.That(Attack.IsAttacking, Is.True);
            yield return WaitForAttackEnd();
            SetKeys(Key.W);
            yield return Frames(10);
            Assert.That(HorizontalDistance(position, player.position), Is.GreaterThan(0.1f));
        }

        [UnityTest]
        public IEnumerator FocusPreservesIaiAndDoesNotSpendSpiritTwice()
        {
            using var file = new AttackConfigFile();
            file.UseForReloads();
            yield return PrepareIai(file, 100);
            reader.SendMessage("OnApplicationFocus", false);
            yield return Frames(90);
            Assert.That(Attack.Stance.Active, Is.True);
            yield return ResumeAfterFocus();
            yield return ChargeIai(1);
            yield return ReleaseIai();
            var elapsed = Attack.Elapsed;
            reader.SendMessage("OnApplicationFocus", false);
            yield return Frames(60);
            Assert.That(Attack.Iai.Active, Is.True);
            Assert.That(Attack.Elapsed, Is.EqualTo(elapsed));
            Assert.That(Attack.Iai.Spent, Is.EqualTo(100));
            yield return ResumeAfterFocus();
            yield return WaitForAttackEnd();
            Assert.That(Attack.Spirit.Current, Is.Zero);
            Assert.That(Attack.Iai.Active, Is.False);
        }

        [UnityTest]
        public IEnumerator FocusWithoutMenuFallsBackToInterruptAndClickCapture()
        {
            Pause.enabled = false;
            yield return ClickLight();
            reader.SendMessage("OnApplicationFocus", false);
            Assert.That(Attack.IsAttacking || reader.IsMenuPaused, Is.False);
            Assert.That(Time.timeScale, Is.EqualTo(1));
            reader.SendMessage("OnApplicationFocus", true);
            yield return Capture();
            Assert.That(Attack.IsAttacking, Is.False);
        }
    }
}
