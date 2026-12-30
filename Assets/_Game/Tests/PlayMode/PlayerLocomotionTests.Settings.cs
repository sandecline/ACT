using System;
using System.Collections;
using System.Linq;
using NUnit.Framework;
using UnityARPG.Cameras;
using UnityARPG.UI;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace UnityARPG.Tests
{
    public partial class PlayerLocomotionTests
    {
        private SettingsPanel Settings => Object.FindFirstObjectByType<SettingsPanel>(FindObjectsInactive.Include);
        private Slider Sensitivity => Settings.transform.Find("Sensitivity").GetComponent<Slider>();
        private Slider Volume => Settings.transform.Find("AudioSettingsRow/MasterVolume").GetComponent<Slider>();

        // 每个用例只临时改动本功能的键，即使用例失败也恢复原偏好。
        private sealed class PreferenceScope : IDisposable
        {
            private readonly bool existed = PlayerPrefs.HasKey(GamePreferences.StorageKey);
            private readonly string stored = PlayerPrefs.GetString(GamePreferences.StorageKey);
            private readonly GameSettingsData original = GamePreferences.Current;
            public void Dispose()
            {
                if (existed) PlayerPrefs.SetString(GamePreferences.StorageKey, stored);
                else PlayerPrefs.DeleteKey(GamePreferences.StorageKey);
                PlayerPrefs.Save(); GamePreferences.Reload(); GamePreferences.Preview(original);
            }
        }

        private IEnumerator OpenPauseSettings()
        {
            yield return TogglePause(); yield return UiClick(Pause.transform, "OpenSettings");
            Assert.That(Settings.IsOpen, Is.True);
            Assert.That(Time.timeScale, Is.Zero);
        }

        private IEnumerator SettingsEscape()
        {
            SetKeys(Key.Escape); yield return Frames(2); SetKeys(); yield return Frames(2);
        }

        [UnityTest]
        public IEnumerator SettingsCancelDiscardsDraftAndEscReturnsToPause()
        {
            using var prefs = new PreferenceScope();
            var original = GamePreferences.Current;
            var stored = PlayerPrefs.GetString(GamePreferences.StorageKey);
            yield return OpenPauseSettings();
            Sensitivity.value = original.sensitivity < 2 ? 2.5f : 0.5f;
            yield return UiClick(Settings.transform, "DisplayMode");
            yield return SettingsEscape();
            Assert.That(Settings.IsOpen, Is.False);
            Assert.That(Pause.IsPaused, Is.True);
            Assert.That(GamePreferences.Current, Is.EqualTo(original));
            Assert.That(PlayerPrefs.GetString(GamePreferences.StorageKey), Is.EqualTo(stored));
            yield return TogglePause();
            Assert.That(reader.IsGameplayActive, Is.True);
        }

        [UnityTest]
        public IEnumerator SettingsApplyPersistsAndScalesRealCameraDelta()
        {
            using var prefs = new PreferenceScope();
            yield return OpenPauseSettings(); Sensitivity.value = 2;
            yield return UiClick(Settings.transform, "ApplySettings");
            Assert.That(Settings.AwaitingConfirmation, Is.False);
            GamePreferences.Reload(); Assert.That(GamePreferences.Current.sensitivity, Is.EqualTo(2));
            yield return UiClick(Settings.transform, "BackFromSettings"); yield return TogglePause();
            var rig = Object.FindFirstObjectByType<PlayerCameraController>().transform;
            var yaw = rig.eulerAngles.y;
            InputSystem.QueueDeltaStateEvent(mouse.delta, new Vector2(100, 0)); yield return Frames(1);
            Assert.That(Mathf.DeltaAngle(yaw, rig.eulerAngles.y), Is.EqualTo(24).Within(0.1f));
            var oldPlayer = player;
            yield return TogglePause(); yield return UiClick(Pause.transform, "RestartPractice");
            for (var i = 0; i < 180 && oldPlayer != null; i++) yield return null;
            Assert.That(oldPlayer == null, Is.True);
            Assert.That(GamePreferences.Current.sensitivity, Is.EqualTo(2));
            Assert.That(Object.FindObjectsByType<SettingsPanel>(FindObjectsInactive.Include, FindObjectsSortMode.None).Length, Is.EqualTo(1));
        }

        [UnityTest]
        public IEnumerator SettingsDisplayPreviewEscRollsBackBeforeLeaving()
        {
            using var prefs = new PreferenceScope();
            var before = GamePreferences.Current; var stored = PlayerPrefs.GetString(GamePreferences.StorageKey);
            yield return OpenPauseSettings();
            yield return UiClick(Settings.transform, "DisplayMode");
            yield return UiClick(Settings.transform, "Resolution");
            yield return UiClick(Settings.transform, "ApplySettings");
            Assert.That(Settings.AwaitingConfirmation, Is.True);
            Assert.That(GamePreferences.Current.fullscreen, Is.Not.EqualTo(before.fullscreen));
            Assert.That(PlayerPrefs.GetString(GamePreferences.StorageKey), Is.EqualTo(stored));
            UiEvidenceCapture.Save("Settings-UI3-Editor-2026-11-17/DisplayConfirmation.png"); yield return Frames(2);
            yield return SettingsEscape();
            Assert.That(Settings.IsOpen, Is.True); Assert.That(Settings.AwaitingConfirmation, Is.False);
            Assert.That(GamePreferences.Current, Is.EqualTo(before));
            yield return SettingsEscape(); Assert.That(Pause.IsPaused, Is.True);
        }

        [UnityTest]
        public IEnumerator SettingsDisplayConfirmationSavesAndDefaultsStayDraft()
        {
            using var prefs = new PreferenceScope();
            yield return OpenPauseSettings();
            Sensitivity.value = 2.25f; yield return UiClick(Settings.transform, "DisplayMode");
            yield return UiClick(Settings.transform, "ApplySettings");
            var chosen = Settings.Draft;
            yield return UiClick(Settings.transform, "ConfirmDisplay");
            Assert.That(Settings.AwaitingConfirmation, Is.False);
            GamePreferences.Reload(); Assert.That(GamePreferences.Current, Is.EqualTo(chosen));
            yield return UiClick(Settings.transform, "RestoreDefaults");
            Assert.That(Settings.Draft, Is.EqualTo(GamePreferences.Defaults));
            Assert.That(GamePreferences.Current, Is.EqualTo(chosen));
            yield return SettingsEscape(); Assert.That(GamePreferences.Current, Is.EqualTo(chosen));
        }

        [UnityTest]
        public IEnumerator SettingsPreviewTimeoutUsesRealtimeWhilePaused()
        {
            using var prefs = new PreferenceScope();
            var before = GamePreferences.Current;
            yield return OpenPauseSettings();
            var data = new UnityEditor.SerializedObject(Settings);
            Assert.That(data.FindProperty("confirmationSeconds").floatValue, Is.EqualTo(15));
            // 缩短测试等待，不修改场景中的十五秒默认值。
            data.FindProperty("confirmationSeconds").floatValue = 1; data.ApplyModifiedPropertiesWithoutUndo();
            yield return UiClick(Settings.transform, "DisplayMode"); yield return UiClick(Settings.transform, "ApplySettings");
            Assert.That(Settings.AwaitingConfirmation, Is.True);
            yield return new WaitForSecondsRealtime(1.1f);
            Assert.That(Settings.AwaitingConfirmation, Is.False);
            Assert.That(GamePreferences.Current, Is.EqualTo(before));
            Assert.That(Time.timeScale, Is.Zero);
        }

        [UnityTest]
        public IEnumerator SettingsPreviewFocusLossRollsBackWithoutResuming()
        {
            using var prefs = new PreferenceScope();
            var before = GamePreferences.Current;
            yield return OpenPauseSettings();
            yield return UiClick(Settings.transform, "DisplayMode"); yield return UiClick(Settings.transform, "ApplySettings");
            reader.SendMessage("OnApplicationFocus", false); yield return Frames(2);
            Assert.That(Settings.AwaitingConfirmation, Is.False); Assert.That(GamePreferences.Current, Is.EqualTo(before));
            reader.SendMessage("OnApplicationFocus", true); yield return Frames(2);
            Assert.That(Settings.IsOpen, Is.True); Assert.That(Pause.IsPaused, Is.True);
            Assert.That(reader.IsGameplayActive, Is.False);
            UiEvidenceCapture.Save("Settings-UI3-Editor-2026-11-17/Settings.png"); yield return Frames(2);
        }

        [UnityTest]
        public IEnumerator SettingsMainMenuAndPauseShareSavedPreferences()
        {
            using var prefs = new PreferenceScope();
            yield return TogglePause(); yield return UiClick(Pause.transform, "ReturnMainMenu");
            for (var i = 0; i < 180 && SceneManager.GetActiveScene().path != PauseMenuController.MainScenePath; i++) yield return null;
            Assert.That(SceneManager.GetActiveScene().path, Is.EqualTo(PauseMenuController.MainScenePath));
            var main = Object.FindFirstObjectByType<MainMenuController>();
            main.SendMessage("OnApplicationFocus", true); yield return Frames(2);
            yield return UiClick(main.transform, "OpenSettings");
            Assert.That(Settings.IsOpen, Is.True); Sensitivity.value = 1.75f;
            yield return UiClick(Settings.transform, "ApplySettings");
            yield return SettingsEscape();
            Assert.That(Settings.IsOpen, Is.False);
            UiEvidenceCapture.Save("Settings-UI3-Editor-2026-11-17/MainMenu.png"); yield return Frames(2);
            yield return UiClick(main.transform, "StartPractice");
            for (var i = 0; i < 180 && SceneManager.GetActiveScene().path != MainMenuController.CombatScenePath; i++) yield return null;
            Assert.That(SceneManager.GetActiveScene().name, Is.EqualTo("CombatSandbox"));
            Assert.That(GamePreferences.Current.sensitivity, Is.EqualTo(1.75f));
        }

        [Test]
        public void AudioSettingsLoadLegacyZeroAndOutOfRangeValues()
        {
            using var prefs = new PreferenceScope();
            PlayerPrefs.SetString(GamePreferences.StorageKey, "{\"sensitivity\":1.75}");
            GamePreferences.Reload();
            Assert.That(GamePreferences.Current.sensitivity, Is.EqualTo(1.75f));
            Assert.That(GamePreferences.Current.volumePercent, Is.EqualTo(100));
            Assert.That(AudioListener.volume, Is.EqualTo(1));
            foreach (var value in new[] { -5, 0, 140 })
            {
                PlayerPrefs.SetString(GamePreferences.StorageKey, "{\"volumePercent\":" + value + "}");
                GamePreferences.Reload();
                Assert.That(GamePreferences.Current.volumePercent, Is.EqualTo(Mathf.Clamp(value, 0, 100)));
                Assert.That(AudioListener.volume, Is.EqualTo(Mathf.Clamp01(value / 100f)));
            }
        }

        [UnityTest]
        public IEnumerator AudioSettingsCancelAndDisplayRevertRestoreAppliedVolume()
        {
            using var prefs = new PreferenceScope();
            yield return OpenPauseSettings();
            if (Settings.Draft.muted) yield return UiClick(Settings.transform, "ToggleMute");
            Volume.value = 37;
            yield return UiClick(Settings.transform, "ApplySettings");
            var saved = PlayerPrefs.GetString(GamePreferences.StorageKey);
            yield return UiClick(Settings.transform, "ToggleMute");
            Assert.That(AudioListener.volume, Is.Zero);
            yield return SettingsEscape();
            Assert.That(AudioListener.volume, Is.EqualTo(0.37f));
            yield return UiClick(Pause.transform, "OpenSettings");
            Volume.value = 18;
            yield return UiClick(Settings.transform, "DisplayMode");
            yield return UiClick(Settings.transform, "ApplySettings");
            Assert.That(Settings.AwaitingConfirmation, Is.True);
            Assert.That(AudioListener.volume, Is.EqualTo(0.18f));
            yield return SettingsEscape();
            Assert.That(Volume.value, Is.EqualTo(37));
            Assert.That(AudioListener.volume, Is.EqualTo(0.37f));
            Assert.That(PlayerPrefs.GetString(GamePreferences.StorageKey), Is.EqualTo(saved));
        }

        [UnityTest]
        public IEnumerator AudioSettingsSavedMuteReopensInMainWithRememberedVolume()
        {
            using var prefs = new PreferenceScope();
            yield return OpenPauseSettings();
            Volume.value = 43;
            if (!Settings.Draft.muted) yield return UiClick(Settings.transform, "ToggleMute");
            yield return UiClick(Settings.transform, "ApplySettings");
            GamePreferences.Reload();
            Assert.That(AudioListener.volume, Is.Zero);
            Assert.That(GamePreferences.Current.muted, Is.True);
            yield return SettingsEscape();
            yield return UiClick(Pause.transform, "ReturnMainMenu");
            yield return WaitForUiScene(PauseMenuController.MainScenePath);
            var main = Object.FindFirstObjectByType<MainMenuController>();
            main.SendMessage("OnApplicationFocus", true); yield return Frames(2);
            yield return UiClick(main.transform, "OpenSettings");
            Assert.That(Volume.value, Is.EqualTo(43));
            yield return UiClick(Settings.transform, "ToggleMute");
            Assert.That(AudioListener.volume, Is.EqualTo(0.43f));
            yield return UiClick(Settings.transform, "RestoreDefaults");
            Assert.That(AudioListener.volume, Is.EqualTo(1));
            yield return UiClick(Settings.transform, "BackFromSettings");
            Assert.That(AudioListener.volume, Is.Zero);
        }

        [Test]
        public void SettingsCorruptAndOutOfRangeStorageFallsBackSafely()
        {
            using var prefs = new PreferenceScope();
            PlayerPrefs.SetString(GamePreferences.StorageKey, "{ broken"); GamePreferences.Reload();
            Assert.That(GamePreferences.Current, Is.EqualTo(GamePreferences.Defaults));
            PlayerPrefs.SetString(GamePreferences.StorageKey, "{\"sensitivity\":99,\"width\":-1,\"height\":99999}"); GamePreferences.Reload();
            Assert.That(GamePreferences.Current.sensitivity, Is.EqualTo(3));
            Assert.That(GamePreferences.Current.width, Is.EqualTo(GamePreferences.Defaults.width));
            Assert.That(GamePreferences.Current.height, Is.EqualTo(GamePreferences.Defaults.height));
        }
    }
}
