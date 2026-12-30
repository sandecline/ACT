using System;
using System.Linq;
using UnityARPG.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using static UnityARPG.Editor.MainMenuSetup;

namespace UnityARPG.Editor
{
    public static class AudioSettingsSetup
    {
        [MenuItem("UnityARPG/UI/Install Audio Settings G3b")]
        public static void InstallAndValidate()
        {
            if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            Install(ScenePath);
            Install(CombatSandboxBuilder.ScenePath);
            Debug.Log("[AudioSettings-G3b] PASS");
        }

        private static SettingsPanel Settings(Scene scene) => scene.GetRootGameObjects()
            .SelectMany(o => o.GetComponentsInChildren<SettingsPanel>(true)).Single();

        private static void Install(string path)
        {
            var scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Single);
            BindingSettingsSetup.Validate(scene);
            MenuAudioSetup.Validate(scene);
            var settings = Settings(scene);
            var parent = settings.transform;
            var data = new SerializedObject(settings);
            if (parent.Find("AudioSettingsRow") != null || data.FindProperty("volume").objectReferenceValue != null)
            {
                Validate(scene);
                return;
            }

            MoveRow(parent, "DisplayMode", 516);
            MoveRow(parent, "DisplayLabel", 526);
            MoveRow(parent, "Resolution", 608);
            MoveRow(parent, "ResolutionLabel", 618);
            MoveRow(parent, "ResolutionHint", 680);
            var row = FullPanel(parent, "AudioSettingsRow").transform;
            row.SetSiblingIndex(parent.Find("DisplayConfirmation").GetSiblingIndex());
            Label(row, "VolumeLabel", "主音量", 140, 746, 250, 60, 32, Hex("E5DFD0"));
            var mute = MenuButton(row, "ToggleMute", "静音：关", 432, 728, width: 300);
            var slider = SettingsMenuSetup.CreateSlider(row, "MasterVolume", 805, 738, 505, 0, 100, 100);
            slider.wholeNumbers = true;
            Set(data, "volume", slider);
            Set(data, "volumeValue", Label(row, "VolumeValue", "100%", 1350, 746, 150, 60, 30, Hex("C69751")));
            Set(data, "mute", mute);
            Set(data, "muteValue", mute.GetComponentInChildren<Text>());
            Set(data, "audition", MenuButton(row, "PreviewSound", "试听", 1530, 728, width: 250));
            data.ApplyModifiedPropertiesWithoutUndo();
            Validate(scene);
            EditorSceneManager.MarkSceneDirty(scene);
            if (!EditorSceneManager.SaveScene(scene)) throw new InvalidOperationException("音量设置保存失败：" + path);
            Validate(EditorSceneManager.OpenScene(path, OpenSceneMode.Single));
        }

        private static void MoveRow(Transform parent, string name, float y)
        {
            var rect = (RectTransform)parent.Find(name);
            rect.anchoredPosition = new Vector2(rect.anchoredPosition.x, -y);
        }

        public static void Validate(Scene scene)
        {
            var settings = Settings(scene);
            var row = settings.transform.Find("AudioSettingsRow");
            var data = new SerializedObject(settings);
            foreach (var field in new[] { "volume", "volumeValue", "mute", "muteValue", "audition" })
            {
                var component = data.FindProperty(field).objectReferenceValue as Component;
                if (row == null || component == null || !component.transform.IsChildOf(row))
                    throw new InvalidOperationException("音量设置缺少引用：" + field);
            }
            var slider = (Slider)data.FindProperty("volume").objectReferenceValue;
            if (slider.minValue != 0 || slider.maxValue != 100 || !slider.wholeNumbers)
                throw new InvalidOperationException("主音量滑块应使用 0 至 100 的整数百分比。");
        }
    }
}
