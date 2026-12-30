using System;
using System.Linq;
using UnityARPG.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using static UnityARPG.Editor.MainMenuSetup;

namespace UnityARPG.Editor
{
    public static class SettingsMenuSetup
    {
        [MenuItem("UnityARPG/UI/Install Settings UI3")]
        public static void InstallAndValidate()
        {
            if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            ValidateBuildScenes();
            Install(ScenePath, false);
            Install(CombatSandboxBuilder.ScenePath, true);
            Debug.Log("[Settings-UI3] PASS: both menus saved, reloaded and validated; existing settings preserved.");
        }

        private static void Install(string path, bool pause)
        {
            var scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Single);
            if (pause) PauseMenuSetup.Validate(scene); else MainMenuSetup.Validate(scene);
            var host = scene.GetRootGameObjects().SelectMany(o => o.GetComponentsInChildren<MonoBehaviour>(true))
                .Single(c => pause ? c is PauseMenuController : c is MainMenuController);
            var data = new SerializedObject(host);
            if (host.GetComponentsInChildren<SettingsPanel>(true).Length > 0)
            { Validate(scene); return; }
            var panel = ((GameObject)data.FindProperty(pause ? "panel" : "mainPanel").objectReferenceValue).transform;
            Button settingsButton;
            if (pause)
            {
                Position(panel.Find("ResumePractice"), 370);
                Position(panel.Find("RestartPractice"), 470);
                settingsButton = MenuButton(panel, "OpenSettings", "设置", 140, 570);
                Position(panel.Find("ReturnMainMenu"), 670);
                Position(panel.Find("QuitGame"), 770);
                Position(panel.Find("Status"), 880);
                var events = (EventSystem)data.FindProperty("eventSystem").objectReferenceValue;
                // 设置与暂停页面是同级对象，共用的输入不能随页面隐藏。
                events.transform.SetParent(host.transform, false);
                events.gameObject.SetActive(false);
            }
            else
            {
                Position(panel.Find("QuitGame"), 835);
                settingsButton = MenuButton(panel, "OpenSettings", "设置", 112, 731);
            }
            var settings = CreatePanel(host.transform);
            Set(data, "settingsButton", settingsButton); Set(data, "settings", settings);
            data.ApplyModifiedPropertiesWithoutUndo();
            Validate(scene);
            EditorSceneManager.MarkSceneDirty(scene); EditorSceneManager.SaveScene(scene);
            Validate(EditorSceneManager.OpenScene(path, OpenSceneMode.Single));
        }

        private static void Position(Transform child, float y)
        {
            var rect = (RectTransform)child;
            rect.anchoredPosition = new Vector2(rect.anchoredPosition.x, -y);
        }

        private static SettingsPanel CreatePanel(Transform parent)
        {
            var root = FullPanel(parent, "SettingsPanel");
            var bg = root.AddComponent<Image>(); bg.color = Hex("101B24"); bg.raycastTarget = true;
            var settings = root.AddComponent<SettingsPanel>(); var data = new SerializedObject(settings);
            Label(root.transform, "Eyebrow", "UNITYARPG  /  偏好设置", 140, 100, 900, 45, 23, Hex("C69751"));
            Label(root.transform, "Title", "设置", 140, 160, 900, 100, 64, Hex("E5DFD0"));
            Label(root.transform, "Hint", "调整后点击应用。返回会放弃尚未应用的修改。", 140, 275, 1500, 50, 25, Hex("8FA6AA"));
            Box(root.transform, "Rule", 140, 355, 1640, 2, Hex("2A414C"));
            Label(root.transform, "SensitivityLabel", "鼠标灵敏度", 140, 409, 400, 60, 32, Hex("E5DFD0"));
            Label(root.transform, "SensitivityHint", "自由视角的水平与垂直转速", 140, 468, 620, 50, 23, Hex("8FA6AA"));
            Set(data, "sensitivityValue", Label(root.transform, "SensitivityValue", "", 1510, 420, 270, 65, 30, Hex("C69751")));
            Set(data, "sensitivity", CreateSlider(root.transform, "Sensitivity", 850, 422, 610, 0.25f, 3, 1));
            Label(root.transform, "DisplayLabel", "显示模式", 140, 560, 550, 80, 32, Hex("E5DFD0"));
            var mode = MenuButton(root.transform, "DisplayMode", "", 1080, 550);
            Set(data, "displayMode", mode); Set(data, "modeValue", mode.GetComponentInChildren<Text>());
            Label(root.transform, "ResolutionLabel", "分辨率", 140, 675, 550, 80, 32, Hex("E5DFD0"));
            var resolution = MenuButton(root.transform, "Resolution", "", 1080, 665);
            Set(data, "resolution", resolution); Set(data, "resolutionValue", resolution.GetComponentInChildren<Text>());
            Label(root.transform, "ResolutionHint", "点击切换；无边框全屏使用桌面尺寸。", 140, 738, 1500, 45, 23, Hex("8FA6AA"));
            Set(data, "status", Label(root.transform, "SettingsStatus", "", 140, 810, 1640, 50, 24, Hex("C69751")));
            Set(data, "defaults", MenuButton(root.transform, "RestoreDefaults", "恢复默认", 140, 905));
            Set(data, "apply", MenuButton(root.transform, "ApplySettings", "应用", 695, 905, true));
            Set(data, "back", MenuButton(root.transform, "BackFromSettings", "返回", 1250, 905));
            var confirmation = FullPanel(root.transform, "DisplayConfirmation");
            var shade = confirmation.AddComponent<Image>(); shade.color = new Color(0.02f, 0.04f, 0.06f, 0.94f);
            Set(data, "confirmationPanel", confirmation);
            var message = Label(confirmation.transform, "ConfirmationMessage", "", 405, 335, 1110, 200, 40, Hex("E5DFD0"));
            message.alignment = TextAnchor.MiddleCenter; Set(data, "confirmation", message);
            Set(data, "confirm", MenuButton(confirmation.transform, "ConfirmDisplay", "保留设置", 405, 630, true));
            Set(data, "revert", MenuButton(confirmation.transform, "RevertDisplay", "恢复原设置", 985, 630));
            data.ApplyModifiedPropertiesWithoutUndo();
            confirmation.SetActive(false); root.SetActive(false); return settings;
        }

        internal static Slider CreateSlider(Transform parent, string name, float x, float y, float width, float min, float max, float value)
        {
            var root = Box(parent, name, x, y, width, 60, Hex("203540"));
            root.GetComponent<Image>().raycastTarget = true;
            var track = FullPanel(root, "Track").GetComponent<RectTransform>();
            track.offsetMin = new Vector2(16, 23); track.offsetMax = new Vector2(-16, -23);
            var fill = FullPanel(track, "Fill").GetComponent<RectTransform>();
            fill.gameObject.AddComponent<Image>().color = Hex("567987");
            var handleArea = FullPanel(root, "HandleArea").GetComponent<RectTransform>();
            handleArea.offsetMin = new Vector2(16, 8); handleArea.offsetMax = new Vector2(-16, -8);
            var handle = FullPanel(handleArea, "Handle").GetComponent<RectTransform>();
            handle.sizeDelta = new Vector2(16, 0);
            var image = handle.gameObject.AddComponent<Image>(); image.color = Hex("C69751");
            var slider = root.gameObject.AddComponent<Slider>(); slider.fillRect = fill; slider.handleRect = handle;
            slider.targetGraphic = image; slider.minValue = min; slider.maxValue = max; slider.value = value;
            return slider;
        }

        public static void Validate(Scene scene)
        {
            var components = scene.GetRootGameObjects().SelectMany(o => o.GetComponentsInChildren<Component>(true)).ToArray();
            var panel = components.OfType<SettingsPanel>().Single();
            if (components.Any(c => c == null)) throw new InvalidOperationException("设置界面存在缺失脚本。");
            var data = new SerializedObject(panel);
            foreach (var field in new[] { "sensitivity", "displayMode", "resolution", "defaults", "apply", "back", "confirm", "revert",
                "sensitivityValue", "modeValue", "resolutionValue", "status", "confirmation", "confirmationPanel" })
                if (data.FindProperty(field).objectReferenceValue == null) throw new InvalidOperationException("设置缺少引用：" + field);
            var host = components.OfType<MonoBehaviour>().Single(c => c is MainMenuController || c is PauseMenuController);
            var hostData = new SerializedObject(host);
            if (hostData.FindProperty("settings").objectReferenceValue != panel || hostData.FindProperty("settingsButton").objectReferenceValue == null
                || panel.gameObject.activeSelf || components.OfType<EventSystem>().Single().transform.IsChildOf(panel.transform))
                throw new InvalidOperationException("设置入口、默认可见性或输入层级不正确。");
        }
    }
}
