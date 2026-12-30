using System;
using System.IO;
using System.Linq;
using System.Text;
using UnityARPG.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using static UnityARPG.Editor.MainMenuSetup;

namespace UnityARPG.Editor
{
    public static class MenuAudioSetup
    {
        public const string ConfirmPath = "Assets/_Game/Audio/MenuConfirm.wav";
        public const string BackPath = "Assets/_Game/Audio/MenuBack.wav";
        private static readonly string[] BackNames = { "BackToMain", "BackFromSettings", "RevertDisplay", "BackFromBindings",
            "ResumePractice", "ReturnMainMenu", "DeathReturnMain" };

        [MenuItem("UnityARPG/UI/Install Menu Audio G3a")]
        public static void InstallAndValidate()
        {
            if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            if (!AssetDatabase.IsValidFolder("Assets/_Game/Audio")) AssetDatabase.CreateFolder("Assets/_Game", "Audio");
            CreateTone(ConfirmPath, 660, 880, 0.09f);
            CreateTone(BackPath, 440, 330, 0.10f);
            Install(ScenePath); Install(CombatSandboxBuilder.ScenePath);
            Debug.Log("[MenuAudio-G3a] PASS: two generated clips imported, both scenes saved and reloaded; existing setup is validation only.");
        }

        // 确定性正弦与二次谐波加平滑包络，输出 PCM16 单声道；没有录音或第三方样本。
        private static void CreateTone(string path, float from, float to, float seconds)
        {
            if (File.Exists(path)) return;
            const int rate = 48000;
            var samples = Mathf.RoundToInt(rate * seconds);
            using (var writer = new BinaryWriter(File.Open(path, FileMode.CreateNew), new UTF8Encoding(false)))
            {
                writer.Write(Encoding.ASCII.GetBytes("RIFF")); writer.Write(36 + samples * 2);
                writer.Write(Encoding.ASCII.GetBytes("WAVEfmt ")); writer.Write(16);
                writer.Write((short)1); writer.Write((short)1); writer.Write(rate); writer.Write(rate * 2);
                writer.Write((short)2); writer.Write((short)16);
                writer.Write(Encoding.ASCII.GetBytes("data")); writer.Write(samples * 2);
                for (var i = 0; i < samples; i++)
                {
                    var t = i / (float)rate;
                    var phase = 2 * Mathf.PI * (from * t + (to - from) * t * t / (2 * seconds));
                    var attack = Mathf.SmoothStep(0, 1, Mathf.Clamp01(t / 0.004f));
                    var release = Mathf.Pow(1 - i / (float)(samples - 1), 2);
                    var value = attack * release * (0.28f * Mathf.Sin(phase) + 0.04f * Mathf.Sin(2 * phase));
                    writer.Write((short)Mathf.RoundToInt(value * short.MaxValue));
                }
            }
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
            var importer = (AudioImporter)AssetImporter.GetAtPath(path);
            var settings = importer.defaultSampleSettings;
            settings.loadType = AudioClipLoadType.DecompressOnLoad;
            settings.compressionFormat = AudioCompressionFormat.PCM;
            settings.sampleRateSetting = AudioSampleRateSetting.PreserveSampleRate;
            settings.preloadAudioData = true;
            importer.defaultSampleSettings = settings; importer.forceToMono = true;
            importer.SaveAndReimport();
        }

        private static void Install(string path)
        {
            var scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Single);
            BindingSettingsSetup.Validate(scene);
            var root = scene.GetRootGameObjects().SelectMany(o => o.GetComponentsInChildren<MonoBehaviour>(true))
                .Single(c => c is MainMenuController || c is PauseMenuController).gameObject;
            if (root.GetComponent<MenuAudioFeedback>() != null) { Validate(scene); return; }
            if (root.transform.Find("MenuAudio") != null) throw new InvalidOperationException("已有未接线的 MenuAudio，请先核对，不覆盖。");
            var node = new GameObject("MenuAudio"); node.transform.SetParent(root.transform, false);
            var source = node.AddComponent<AudioSource>();
            source.playOnAwake = false; source.loop = false; source.spatialBlend = 0; source.dopplerLevel = 0; source.volume = 0.5f;
            var feedback = root.AddComponent<MenuAudioFeedback>();
            var data = new SerializedObject(feedback);
            Set(data, "source", source);
            Set(data, "confirmClip", AssetDatabase.LoadAssetAtPath<AudioClip>(ConfirmPath));
            Set(data, "backClip", AssetDatabase.LoadAssetAtPath<AudioClip>(BackPath));
            var buttons = root.GetComponentsInChildren<Button>(true).Where(b => BackNames.Contains(b.name)).ToArray();
            var backs = data.FindProperty("backButtons"); backs.arraySize = buttons.Length;
            for (var i = 0; i < buttons.Length; i++) backs.GetArrayElementAtIndex(i).objectReferenceValue = buttons[i];
            data.ApplyModifiedPropertiesWithoutUndo();
            Validate(scene); EditorSceneManager.MarkSceneDirty(scene);
            if (!EditorSceneManager.SaveScene(scene)) throw new InvalidOperationException("菜单音频场景保存失败：" + path);
            Validate(EditorSceneManager.OpenScene(path, OpenSceneMode.Single));
        }

        public static void Validate(Scene scene)
        {
            var components = scene.GetRootGameObjects().SelectMany(o => o.GetComponentsInChildren<Component>(true)).ToArray();
            var feedback = components.OfType<MenuAudioFeedback>().Single();
            var data = new SerializedObject(feedback);
            var source = data.FindProperty("source").objectReferenceValue as AudioSource;
            if (source == null || !source.transform.IsChildOf(feedback.transform) || !source.gameObject.activeSelf
                || source.playOnAwake || source.loop || source.spatialBlend != 0 || source.clip != null
                || components.OfType<AudioListener>().Count() != 1)
                throw new InvalidOperationException("菜单音源或监听器配置不完整。");
            foreach (var field in new[] { "confirmClip", "backClip" })
            {
                var clip = data.FindProperty(field).objectReferenceValue as AudioClip;
                if (clip == null || clip.channels != 1 || clip.samples == 0 || clip.length > 1)
                    throw new InvalidOperationException("菜单短提示音缺失或格式不正确：" + field);
            }
            var buttons = feedback.GetComponentsInChildren<Button>(true).Where(b => BackNames.Contains(b.name)).ToArray();
            var backs = data.FindProperty("backButtons");
            if (backs.arraySize != buttons.Length) throw new InvalidOperationException("菜单返回音按钮数量不匹配。");
            for (var i = 0; i < buttons.Length; i++)
                if (backs.GetArrayElementAtIndex(i).objectReferenceValue != buttons[i])
                    throw new InvalidOperationException("菜单返回音按钮引用不匹配。");
        }
    }
}
