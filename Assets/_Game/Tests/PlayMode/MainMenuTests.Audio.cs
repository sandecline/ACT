using System.Collections;
using System.Linq;
using NUnit.Framework;
using UnityARPG.UI;
using Unity.Collections;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace UnityARPG.Tests
{
    public sealed partial class MainMenuTests
    {
        private AudioSource MenuSource => menu.GetComponentInChildren<AudioSource>(true);

        [UnityTest]
        public IEnumerator MenuAudioUsesMouseSubmitAndEscapeWithoutFocusLeak()
        {
            var source = MenuSource;
            Assert.That(source, Is.Not.Null); Assert.That(source.clip, Is.Null);
            Assert.That(source.playOnAwake || source.loop, Is.False);
            Assert.That(source.spatialBlend, Is.Zero);
            yield return Click("OpenHelp"); Assert.That(source.clip.name, Is.EqualTo("MenuConfirm"));
            AssertTone(source.clip);
            yield return Click("BackToMain"); Assert.That(source.clip.name, Is.EqualTo("MenuBack"));
            AssertTone(source.clip);
            yield return KeyPress(Key.Enter); Assert.That(menu.HelpVisible, Is.True);
            Assert.That(source.clip.name, Is.EqualTo("MenuConfirm"));
            yield return KeyPress(Key.Escape); Assert.That(menu.HelpVisible, Is.False);
            Assert.That(source.clip.name, Is.EqualTo("MenuBack"));
            source.Stop(); source.clip = null;
            menu.SendMessage("OnApplicationFocus", false); yield return Click("OpenHelp");
            Assert.That(source.clip, Is.Null); Assert.That(source.isPlaying, Is.False);
            menu.SendMessage("OnApplicationFocus", true); yield return Frames(3);
            yield return Click("OpenHelp"); Assert.That(source.clip.name, Is.EqualTo("MenuConfirm"));
            menu.enabled = false; Assert.That(source.isPlaying, Is.False);
        }

        [UnityTest]
        public IEnumerator MenuAudioIgnoresBindingCaptureAndDisabledButtons()
        {
            yield return OpenBindings();
            yield return Click("Binding6"); yield return Frames(3);
            var source = MenuSource; source.Stop(); source.clip = null;
            Assert.That(BindingPage.IsListening, Is.True);
            yield return KeyPress(Key.Escape); yield return Frames(3);
            Assert.That(source.clip, Is.Null, "捕获取消不能穿透为页面返回音。");
            yield return Click("BackFromBindings"); Assert.That(source.clip.name, Is.EqualTo("MenuBack"));
            var button = menu.GetComponentsInChildren<Button>(true).Single(b => b.name == "RestoreDefaults");
            button.interactable = false; source.Stop(); source.clip = null;
            yield return Click("RestoreDefaults"); Assert.That(source.clip, Is.Null);
            button.interactable = true;
        }

        [UnityTest]
        public IEnumerator MenuAudioRendersNonzeroOutputAndCleansUpAfterReload()
        {
            var originalVolume = AudioListener.volume;
            Assert.That(AudioRenderer.Start(), Is.True, "需要可录制的 Unity 音频输出。");
            var peak = 0f;
            try
            {
                AudioListener.volume = 1;
                yield return Click("OpenHelp");
                yield return MeasurePeak(value => peak = value);
            }
            finally { AudioRenderer.Stop(); AudioListener.volume = originalVolume; }
            Assert.That(peak, Is.GreaterThan(0.001f).And.LessThan(1));
            Debug.Log($"[MenuAudio-G3a] main output peak={peak:F6}");
            var old = menu.GetComponent<MenuAudioFeedback>();
            for (var cycle = 0; cycle < 3; cycle++)
            {
                yield return LoadMenu(); Assert.That(old == null, Is.True);
                Assert.That(Object.FindObjectsByType<MenuAudioFeedback>(FindObjectsSortMode.None).Length, Is.EqualTo(1));
                Assert.That(Object.FindObjectsByType<AudioSource>(FindObjectsSortMode.None).Length, Is.EqualTo(1));
                Assert.That(MenuSource.clip, Is.Null); yield return Click("OpenHelp");
                Assert.That(MenuSource.clip.name, Is.EqualTo("MenuConfirm"));
                old = menu.GetComponent<MenuAudioFeedback>();
            }
        }

        [UnityTest]
        public IEnumerator AudioSettingsAuditionRendersFullQuarterAndSilentMix()
        {
            yield return Click("OpenSettings");
            var panel = menu.GetComponentInChildren<SettingsPanel>();
            var volume = panel.transform.Find("AudioSettingsRow/MasterVolume").GetComponent<Slider>();
            if (panel.Draft.muted) yield return Click("ToggleMute");
            volume.value = 100;
            var full = 0f;
            var quarter = 0f;
            var silent = 1f;
            Assert.That(AudioRenderer.Start(), Is.True);
            try
            {
                yield return Click("PreviewSound");
                yield return MeasurePeak(value => full = value);
                volume.value = 25;
                yield return Click("PreviewSound");
                yield return MeasurePeak(value => quarter = value);
                yield return Click("ToggleMute");
                yield return Click("PreviewSound");
                yield return MeasurePeak(value => silent = value);
            }
            finally { AudioRenderer.Stop(); panel.CancelOrBack(); }
            Debug.Log($"[AudioSettings-G3b] full={full:F6}, quarter={quarter:F6}, muted={silent:F6}");
            Assert.That(full, Is.GreaterThan(0.001f));
            Assert.That(quarter / full, Is.EqualTo(0.25f).Within(0.025f));
            Assert.That(silent, Is.LessThan(0.00001f));
        }

        private static IEnumerator MeasurePeak(System.Action<float> measured)
        {
            var channels = AudioSettings.GetConfiguration().speakerMode switch {
                AudioSpeakerMode.Mono => 1, AudioSpeakerMode.Quad => 4, AudioSpeakerMode.Surround => 5,
                AudioSpeakerMode.Mode5point1 => 6, AudioSpeakerMode.Mode7point1 => 8, _ => 2
            };
            var peak = 0f;
            for (var frame = 0; frame < 16; frame++)
            {
                yield return null;
                // 固定采样块直接驱动离线混音，不依赖画面录制帧的采样计数。
                using var buffer = new NativeArray<float>(1024 * channels, Allocator.Temp);
                Assert.That(AudioRenderer.Render(buffer), Is.True);
                for (var i = 0; i < buffer.Length; i++) peak = Mathf.Max(peak, Mathf.Abs(buffer[i]));
            }
            measured(peak);
        }

        private static void AssertTone(AudioClip clip)
        {
            Assert.That(clip.channels, Is.EqualTo(1)); Assert.That(clip.frequency, Is.EqualTo(48000));
            var samples = new float[clip.samples]; Assert.That(clip.GetData(samples, 0), Is.True);
            Assert.That(samples.Max(v => Mathf.Abs(v)), Is.GreaterThan(0.05f).And.LessThan(0.5f));
            Assert.That(samples[0], Is.Zero); Assert.That(samples[samples.Length - 1], Is.Zero);
        }
    }
}
