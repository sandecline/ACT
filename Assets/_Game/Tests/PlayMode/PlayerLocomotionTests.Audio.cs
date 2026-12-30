using System.Collections;
using System.Linq;
using NUnit.Framework;
using UnityARPG.UI;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace UnityARPG.Tests
{
    public partial class PlayerLocomotionTests
    {
        [UnityTest]
        public IEnumerator PausedMenuAudioPlaysAtZeroScaleAndFocusStopsIt()
        {
            yield return TogglePause();
            var source = Pause.GetComponentInChildren<AudioSource>(true);
            Assert.That(source, Is.Not.Null); Assert.That(source.ignoreListenerPause, Is.True);
            var observedPlaying = false;
            var button = Pause.GetComponentsInChildren<Button>(true).Single(b => b.name == "OpenSettings");
            button.onClick.AddListener(() => observedPlaying = source.isPlaying && Time.timeScale == 0);
            yield return UiClick(Pause.transform, "OpenSettings");
            Assert.That(observedPlaying, Is.True, "暂停时仍应向 AudioSource 提交播放。");
            Assert.That(source.clip.name, Is.EqualTo("MenuConfirm"));
            reader.SendMessage("OnApplicationFocus", false); yield return Frames(2);
            Assert.That(source.isPlaying, Is.False); source.clip = null;
            yield return UiClick(Pause.transform, "BackFromSettings"); Assert.That(source.clip, Is.Null);
            reader.SendMessage("OnApplicationFocus", true); yield return Frames(3);
            yield return UiClick(Pause.transform, "BackFromSettings");
            Assert.That(source.clip.name, Is.EqualTo("MenuBack"));
            source.Stop(); source.clip = null;
            yield return TogglePause(); Assert.That(Pause.IsPaused, Is.False);
            Assert.That(source.clip.name, Is.EqualTo("MenuBack"));
        }

        [UnityTest]
        public IEnumerator DeathMenuAudioRejectsOldConfirmationAndAllowsFreshReturn()
        {
            SetKeys(Key.Enter);
            yield return KillForDeathMenu();
            var source = Pause.GetComponentInChildren<AudioSource>(true);
            source.Stop(); source.clip = null;
            var button = Pause.GetComponentsInChildren<Button>(true).Single(b => b.name == "DeathRestart");
            button.onClick.Invoke();
            Assert.That(source.clip, Is.Null, "死亡前按住的确认输入尚未释放，不发提示或重开。");
            SetKeys(); yield return Frames(5);
            using (var failure = new SceneLoadScope("null"))
            {
                yield return UiClick(Pause.transform, "DeathRestart");
                Assert.That(source.clip.name, Is.EqualTo("MenuConfirm"));
                Assert.That(Pause.IsDeathVisible, Is.True);
            }
            var old = Pause.GetComponent<MenuAudioFeedback>();
            yield return UiClick(Pause.transform, "DeathReturnMain");
            yield return WaitForUiScene(PauseMenuController.MainScenePath);
            Assert.That(old == null, Is.True);
            Assert.That(Object.FindObjectsByType<MenuAudioFeedback>(FindObjectsSortMode.None).Length, Is.EqualTo(1));
            Assert.That(Object.FindObjectsByType<AudioSource>(FindObjectsSortMode.None).Length, Is.EqualTo(1));
        }
    }
}
