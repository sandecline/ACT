using System.Collections;
using System.Linq;
using NUnit.Framework;
using UnityARPG.Combat;
using UnityARPG.Input;
using UnityARPG.UI;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace UnityARPG.Tests
{
    public partial class PlayerLocomotionTests
    {
        private BindingSettingsPanel Bindings => Settings.GetComponentInChildren<BindingSettingsPanel>(true);

        [UnityTest]
        public IEnumerator PauseBindingPageAppliesAndResumesWithoutAttacking()
        {
            yield return OpenPauseSettings(); yield return UiClick(Settings.transform, "OpenBindings");
            yield return UiClick(Bindings.transform, "Binding6"); yield return Frames(3);
            Assert.That(Bindings.IsListening, Is.True);
            SetKeys(Key.J); yield return Frames(3); SetKeys(); yield return Frames(3);
            yield return UiClick(Bindings.transform, "ApplyBindings");
            Assert.That(reader.GetBindingLabel("Gameplay/Dodge"), Is.EqualTo("J"));
            Assert.That(reader.IsGameplayActive, Is.False); Assert.That(Time.timeScale, Is.Zero);
            yield return SettingsEscape(); Assert.That(Settings.IsOpen, Is.True);
            yield return SettingsEscape(); Assert.That(Pause.IsPaused, Is.True);
            yield return UiClick(Pause.transform, "ResumePractice"); Time.captureDeltaTime = 1f / 60;
            Assert.That(Attack.IsAttacking, Is.False);
            SetKeys(Key.LeftShift); yield return Frames(3); Assert.That(Dodge.IsDodging, Is.False);
            SetKeys(); yield return Frames(2); SetKeys(Key.J); yield return Frames(2);
            Assert.That(Dodge.IsDodging, Is.True);
            SetKeys(); yield return WaitForDodgeEnd();
            Assert.That(HudPart<Text>("Hint").text, Does.Contain("J 闪避"));
        }

        [UnityTest]
        public IEnumerator DeathDuringBindingCaptureDiscardsDraftAndRestoresDeathInput()
        {
            yield return OpenPauseSettings(); yield return UiClick(Settings.transform, "OpenBindings");
            yield return UiClick(Bindings.transform, "Binding6"); yield return Frames(3);
            Assert.That(Bindings.IsListening, Is.True);
            player.GetComponent<DamageReceiver>().TryReceiveDamage(100); yield return Frames(3);
            Assert.That(Pause.IsDeathVisible, Is.True);
            Assert.That(Bindings.IsOpen || Bindings.BlocksMenuInput, Is.False);
            Assert.That(Time.timeScale, Is.EqualTo(1));
            SetKeys(Key.J); yield return Frames(2); SetKeys(); yield return Frames(2);
            Assert.That(PlayerPrefs.HasKey(BindingPreferences.StorageKey), Is.False);
            var old = player;
            yield return UiClick(Pause.transform, "DeathRestart"); yield return AwaitDeathMenuReload(old);
            Assert.That(reader.GetBindingLabel("Gameplay/Dodge"), Is.EqualTo("左 Shift"));
        }

        [UnityTest] public IEnumerator BindingLayoutsAt720p() => CheckBindingLayout(1280, 720);
        [UnityTest] public IEnumerator BindingLayoutsAt1080p() => CheckBindingLayout(1920, 1080);
        [UnityTest] public IEnumerator BindingLayoutsAt1440p() => CheckBindingLayout(2560, 1440);

        [UnityTest]
        public IEnumerator BindingLongKeyboardHintsFitAcrossMenusAndHud()
        {
            yield return OpenPauseSettings();
            var draft = new BindingSettingsDraft(RuntimeBindings);
            SetDraft(draft, "闪避", "<Keyboard>/printScreen");
            SetDraft(draft, "轻击", "<Keyboard>/numpadDivide");
            SetDraft(draft, "重击", "<Keyboard>/numpadMultiply");
            SetDraft(draft, "锁定 / 解锁", "<Keyboard>/numpadEnter");
            SetDraft(draft, "喝药", "<Keyboard>/pageDown");
            Assert.That(draft.TrySave(out var error), Is.True, error);
            yield return UiClick(Settings.transform, "OpenBindings");
            foreach (var size in new[] { new Vector2Int(1280, 720), new Vector2Int(1920, 1080), new Vector2Int(2560, 1440) })
                using (var view = new UiEvidenceCapture.View(size.x, size.y))
                {
                    yield return Frames(2);
                    CheckLayoutAndCapture(view, $"BindingLongLayout/{size.x}x{size.y}/Page.png");
                }
            yield return SettingsEscape(); yield return SettingsEscape();
            yield return UiClick(Pause.transform, "ResumePractice"); Time.captureDeltaTime = 1f / 60;
            foreach (var size in new[] { new Vector2Int(1280, 720), new Vector2Int(1920, 1080), new Vector2Int(2560, 1440) })
                using (var view = new UiEvidenceCapture.View(size.x, size.y))
                {
                    yield return Frames(2);
                    CheckLayoutAndCapture(view, $"BindingLongLayout/{size.x}x{size.y}/Hud.png");
                }
            yield return TogglePause(); yield return UiClick(Pause.transform, "ReturnMainMenu");
            yield return WaitForUiScene(PauseMenuController.MainScenePath);
            var main = Object.FindFirstObjectByType<MainMenuController>(); main.SendMessage("OnApplicationFocus", true); yield return Frames(3);
            yield return UiClick(main.transform, "OpenHelp"); Assert.That(main.HelpVisible, Is.True);
            foreach (var size in new[] { new Vector2Int(1280, 720), new Vector2Int(1920, 1080), new Vector2Int(2560, 1440) })
                using (var view = new UiEvidenceCapture.View(size.x, size.y))
                {
                    yield return Frames(2);
                    CheckLayoutAndCapture(view, $"BindingLongLayout/{size.x}x{size.y}/Help.png");
                }
        }

        private IEnumerator CheckBindingLayout(int width, int height)
        {
            yield return OpenPauseSettings(); yield return UiClick(Settings.transform, "OpenBindings");
            using (var view = new UiEvidenceCapture.View(width, height))
            {
                yield return Frames(3);
                CheckLayoutAndCapture(view, $"BindingLayout/{width}x{height}/Pause.png");
                yield return UiClick(Bindings.transform, "Binding6"); yield return Frames(3);
                InputSystem.QueueStateEvent(mouse, new MouseState().WithButton(MouseButton.Back)); yield return Frames(3);
                InputSystem.QueueStateEvent(mouse, new MouseState()); yield return Frames(4);
                Assert.That(Bindings.Draft.Entries[6].Path, Is.EqualTo("<Mouse>/backButton"));
                CheckLayoutAndCapture(view, $"BindingLayout/{width}x{height}/MouseBinding.png");
                yield return UiClick(Bindings.transform, "Binding6"); yield return Frames(3);
                SetKeys(Key.W); yield return Frames(3); SetKeys(); yield return Frames(4);
                CheckLayoutAndCapture(view, $"BindingLayout/{width}x{height}/Conflict.png");
                yield return SettingsEscape(); yield return SettingsEscape();
                yield return UiClick(Pause.transform, "ReturnMainMenu");
            }
            yield return WaitForUiScene(PauseMenuController.MainScenePath);
            var main = Object.FindFirstObjectByType<MainMenuController>(); main.SendMessage("OnApplicationFocus", true); yield return Frames(3);
            using (var view = new UiEvidenceCapture.View(width, height))
            {
                yield return Frames(2); yield return UiClick(main.transform, "OpenSettings");
                yield return UiClick(Settings.transform, "OpenBindings");
                CheckLayoutAndCapture(view, $"BindingLayout/{width}x{height}/Main.png");
            }
        }
    }
}
