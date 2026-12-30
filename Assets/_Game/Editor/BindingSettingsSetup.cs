using System;
using System.Linq;
using UnityARPG.Input;
using UnityARPG.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using static UnityARPG.Editor.MainMenuSetup;

namespace UnityARPG.Editor
{
    public static class BindingSettingsSetup
    {
        [MenuItem("UnityARPG/UI/Install Binding Settings G1b2")]
        public static void InstallAndValidate()
        {
            if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            Install(ScenePath);
            Install(CombatSandboxBuilder.ScenePath);
            Debug.Log("[Bindings-G1b2] PASS: both pages saved, reloaded and validated; repeated installation preserves existing pages.");
        }

        private static void Install(string path)
        {
            var scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Single);
            SettingsMenuSetup.Validate(scene);
            var settings = scene.GetRootGameObjects().SelectMany(o => o.GetComponentsInChildren<SettingsPanel>(true)).Single();
            var data = new SerializedObject(settings);
            if (settings.GetComponentInChildren<BindingSettingsPanel>(true) != null || settings.transform.Find("OpenBindings") != null)
            { Validate(scene); return; }
            var button = MenuButton(settings.transform, "OpenBindings", "按键设置  ›", 1250, 180);
            button.transform.SetSiblingIndex(settings.transform.Find("DisplayConfirmation").GetSiblingIndex());
            var root = FullPanel(settings.transform, "BindingSettingsPanel");
            var bg = root.AddComponent<Image>(); bg.color = Hex("101B24");
            var panel = root.AddComponent<BindingSettingsPanel>();
            var fields = new SerializedObject(panel);
            var source = AssetDatabase.LoadAssetAtPath<InputActionAsset>(PlayerLocomotionSetup.ActionsPath);
            var entries = new BindingSettingsDraft(source).Entries;
            Label(root.transform, "Eyebrow", "UNITYARPG  /  操作设置", 140, 90, 1200, 45, 23, Hex("C69751"));
            Label(root.transform, "Title", "按键设置", 140, 150, 1200, 90, 60, Hex("E5DFD0"));
            Label(root.transform, "Hint", "移动仅支持键盘。Esc 打开菜单，鼠标转向与点击捕获保持固定。", 140, 255, 1640, 45, 24, Hex("8FA6AA"));
            var buttons = fields.FindProperty("bindingButtons"); buttons.arraySize = entries.Count;
            var labels = fields.FindProperty("bindingLabels"); labels.arraySize = entries.Count;
            for (var i = 0; i < entries.Count; i++)
            {
                var x = i < 6 ? 140 : 1000;
                var y = 320 + (i < 6 ? i * 82 : (i - 6) * 70);
                var name = Label(root.transform, "Action" + i, entries[i].Label, x, y, 280, 64, 27, Hex("E5DFD0"));
                name.alignment = TextAnchor.MiddleLeft;
                var binding = MenuButton(root.transform, "Binding" + i, "", x + 300, y);
                ((RectTransform)binding.transform).sizeDelta = new Vector2(480, 64);
                ((RectTransform)binding.transform.Find("Accent")).sizeDelta = new Vector2(4, 64);
                var label = binding.GetComponentInChildren<Text>();
                label.rectTransform.sizeDelta = new Vector2(430, 64); label.fontSize = 26;
                buttons.GetArrayElementAtIndex(i).objectReferenceValue = binding;
                labels.GetArrayElementAtIndex(i).objectReferenceValue = label;
            }
            Set(fields, "status", Label(root.transform, "BindingStatus", "", 140, 815, 1640, 70, 24, Hex("C69751")));
            Set(fields, "defaults", MenuButton(root.transform, "BindingDefaults", "恢复默认", 140, 905));
            Set(fields, "apply", MenuButton(root.transform, "ApplyBindings", "应用", 695, 905, true));
            Set(fields, "back", MenuButton(root.transform, "BackFromBindings", "返回设置", 1250, 905));
            Set(fields, "gameplayActions", source);
            Set(fields, "menuActions", AssetDatabase.LoadAssetAtPath<InputActionAsset>(ActionsPath));
            Set(fields, "inputModule", scene.GetRootGameObjects().SelectMany(o => o.GetComponentsInChildren<InputSystemUIInputModule>(true)).Single());
            fields.ApplyModifiedPropertiesWithoutUndo();
            Set(data, "bindings", panel); Set(data, "bindingsButton", button); data.ApplyModifiedPropertiesWithoutUndo();
            root.SetActive(false);
            Validate(scene); EditorSceneManager.MarkSceneDirty(scene);
            if (!EditorSceneManager.SaveScene(scene)) throw new InvalidOperationException("改键页面保存失败：" + path);
            Validate(EditorSceneManager.OpenScene(path, OpenSceneMode.Single));
        }

        public static void Validate(Scene scene)
        {
            SettingsMenuSetup.Validate(scene);
            var components = scene.GetRootGameObjects().SelectMany(o => o.GetComponentsInChildren<Component>(true)).ToArray();
            var settings = components.OfType<SettingsPanel>().Single();
            var panel = components.OfType<BindingSettingsPanel>().Single();
            var owner = new SerializedObject(settings); var data = new SerializedObject(panel);
            if (panel.gameObject.activeSelf || !panel.transform.IsChildOf(settings.transform)
                || owner.FindProperty("bindings").objectReferenceValue != panel || owner.FindProperty("bindingsButton").objectReferenceValue == null)
                throw new InvalidOperationException("改键页面入口、层级或默认可见性不正确。");
            foreach (var field in new[] { "gameplayActions", "menuActions", "inputModule", "defaults", "apply", "back", "status" })
                if (data.FindProperty(field).objectReferenceValue == null) throw new InvalidOperationException("改键页面缺少引用：" + field);
            if (AssetDatabase.GetAssetPath(data.FindProperty("gameplayActions").objectReferenceValue) != PlayerLocomotionSetup.ActionsPath
                || AssetDatabase.GetAssetPath(data.FindProperty("menuActions").objectReferenceValue) != ActionsPath
                || data.FindProperty("inputModule").objectReferenceValue != components.OfType<InputSystemUIInputModule>().Single())
                throw new InvalidOperationException("改键输入资源或模块引用不匹配。");
            var buttons = data.FindProperty("bindingButtons"); var labels = data.FindProperty("bindingLabels");
            if (buttons.arraySize is not (12 or 13) || labels.arraySize != buttons.arraySize)
                throw new InvalidOperationException("改键操作数量不正确。");
            for (var i = 0; i < buttons.arraySize; i++)
            {
                var button = buttons.GetArrayElementAtIndex(i).objectReferenceValue as Button;
                var label = labels.GetArrayElementAtIndex(i).objectReferenceValue as Text;
                if (button == null || label == null || !button.transform.IsChildOf(panel.transform) || !label.transform.IsChildOf(button.transform))
                    throw new InvalidOperationException("改键行引用不完整：" + i);
            }
        }
    }
}
