using System.Collections;
using System.Linq;
using NUnit.Framework;
using UnityARPG.Combat;
using UnityARPG.Input;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UI;
using UnityEngine.InputSystem;

namespace UnityARPG.Tests
{
    public partial class PlayerLocomotionTests
    {
        private static void SetDraft(BindingSettingsDraft draft, string label, string path)
        {
            Assert.That(draft.TrySetBinding(BindingPreferencesTests.Index(draft, label), path, out var error), Is.True, error);
        }

        [UnityTest]
        public IEnumerator SavedBindingsApplyDuringPauseWithoutResumingActions()
        {
            Teleport(new Vector3(-5, 0, -5));
            yield return ClickLight(); yield return TogglePause();
            var elapsed = Attack.Elapsed;
            var draft = new BindingSettingsDraft(RuntimeBindings);
            SetDraft(draft, "闪避", "<Keyboard>/j");
            SetDraft(draft, "向前", "<Keyboard>/i");
            Assert.That(draft.TrySave(out var error), Is.True, error);
            yield return Frames(3);
            Assert.That(Pause.IsPaused, Is.True);
            Assert.That(reader.IsGameplayActive, Is.False);
            Assert.That(RuntimeBindings.FindActionMap("Gameplay").enabled, Is.False);
            Assert.That(Attack.Elapsed, Is.EqualTo(elapsed));
            Assert.That(HudPart<Text>("Hint").text, Does.Contain("J 闪避"));
            yield return TogglePause(); yield return WaitForAttackEnd();
            SetKeys(Key.LeftShift); yield return Frames(2);
            Assert.That(Dodge.IsDodging, Is.False);
            SetKeys(); yield return Frames(2);
            SetKeys(Key.J); yield return Frames(2);
            Assert.That(Dodge.IsDodging, Is.True);
            SetKeys(); yield return WaitForDodgeEnd();
            SetKeys(Key.W); yield return Frames(5);
            Assert.That(reader.Move, Is.EqualTo(Vector2.zero));
            SetKeys(Key.I); yield return Frames(30);
            Assert.That(reader.Move, Is.EqualTo(Vector2.up));
            Assert.That(motor.PlanarVelocity.magnitude, Is.GreaterThan(3));
            SetKeys(); yield return Frames(5);
            UiEvidenceCapture.Save("Bindings/SavedHud.png");
            yield return TogglePause();
            var defaults = new BindingSettingsDraft(RuntimeBindings);
            defaults.RestoreDefaults();
            Assert.That(defaults.TrySave(out error), Is.True, error);
            yield return TogglePause(); yield return Frames(2);
            Assert.That(reader.GetBindingLabel("Gameplay/Dodge"), Is.EqualTo("左 Shift"));
            Assert.That(PlayerPrefs.HasKey(BindingPreferences.StorageKey), Is.False);
        }

        [UnityTest]
        public IEnumerator SavedAttackKeysDoNotReplayHeldInputWhenResuming()
        {
            yield return TogglePause();
            var draft = new BindingSettingsDraft(RuntimeBindings);
            SetDraft(draft, "轻击", "<Keyboard>/j");
            SetDraft(draft, "重击", "<Keyboard>/g");
            Assert.That(draft.TrySave(out var error), Is.True, error);
            SetKeys(Key.J, Key.G); yield return Frames(3);
            yield return UiClick(Pause.transform, "ResumePractice");
            Time.captureDeltaTime = 1f / 60;
            yield return Frames(5);
            Assert.That(Attack.IsAttacking, Is.False);
            Assert.That(Attack.IsCharging, Is.False);
            SetKeys(Key.J); yield return Frames(3);
            Assert.That(Attack.IsAttacking, Is.False);
            SetKeys(); yield return Frames(3);
            SetKeys(Key.J); yield return Frames(2);
            Assert.That(Attack.IsAttacking, Is.True);
            SetKeys(); yield return WaitForAttackEnd();
            reader.SendMessage("OnApplicationFocus", false); yield return Frames(2);
            yield return ResumeAfterFocus();
            Assert.That(Attack.IsAttacking, Is.False);
            SetKeys(Key.G); yield return Frames(3);
            Assert.That(Attack.IsCharging, Is.True);
            SetKeys(); yield return Frames(2);
            Assert.That(Attack.IsAttacking, Is.True);
        }

        [UnityTest]
        public IEnumerator SavedBindingsSurviveDisableDeathAndSceneReload()
        {
            reader.enabled = false;
            var draft = new BindingSettingsDraft(RuntimeBindings);
            SetDraft(draft, "闪避", "<Keyboard>/j");
            SetDraft(draft, "喝药", "<Keyboard>/t");
            Assert.That(draft.TrySave(out var error), Is.True, error);
            reader.enabled = true; reader.SendMessage("OnApplicationFocus", true); yield return Capture();
            Assert.That(reader.GetBindingLabel("Gameplay/Dodge"), Is.EqualTo("J"));
            player.GetComponent<DamageReceiver>().TryReceiveDamage(100); yield return Frames(3);
            var hint = Pause.GetComponentsInChildren<Text>(true).Single(t => t.name == "DeathHint");
            Assert.That(hint.text, Is.EqualTo("选择菜单项后确认"));
            UiEvidenceCapture.Save("Bindings/SavedDeath.png");
            var old = player;
            SetKeys(Key.R); yield return Frames(3); SetKeys(); yield return Frames(2);
            Assert.That(old != null && Pause.IsDeathVisible, Is.True);
            SetKeys(Key.T); yield return Frames(3); SetKeys(); yield return Frames(2);
            Assert.That(old != null && Pause.IsDeathVisible, Is.True);
            yield return UiClick(Pause.transform, "DeathRestart");
            yield return AwaitDeathMenuReload(old);
            Assert.That(reader.GetBindingLabel("Gameplay/Heal"), Is.EqualTo("T"));
            Assert.That(reader.GetBindingLabel("Gameplay/Dodge"), Is.EqualTo("J"));
            Assert.That(HudPart<Text>("Hint").text, Does.Contain("J 闪避").And.Contain("T 喝药"));
            Assert.That(new BindingSettingsDraft(RuntimeBindings).LoadError, Is.Null);
        }
    }
}
