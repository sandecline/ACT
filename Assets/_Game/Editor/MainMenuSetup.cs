using System;
using System.IO;
using System.Linq;
using System.Text;
using UnityARPG.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace UnityARPG.Editor
{
    public static class MainMenuSetup
    {
        public const string ScenePath = "Assets/_Game/Scenes/MainMenu.unity";
        public const string ActionsPath = "Assets/_Game/Input/MenuControls.inputactions";
        private static readonly Color Background = Hex("101B24"), Panel = Hex("20343F"), Ink = Hex("E5DFD0"),
            Muted = Hex("8FA6AA"), Accent = Hex("C69751"), Steel = Hex("42616D");

        [MenuItem("UnityARPG/UI/Install Main Menu UI1")]
        public static void InstallAndValidate()
        {
            if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            var exists = File.Exists(ScenePath);
            if (exists)
            {
                Validate(EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single));
                ValidateBuildScenes();
                Debug.Log("[MainMenu-UI1] PASS: existing menu preserved without saving.");
                return;
            }
            if (File.Exists(ScenePath + ".meta") || File.Exists(ActionsPath) || File.Exists(ActionsPath + ".meta"))
                throw new InvalidOperationException("菜单资源已有部分配置，停止以免覆盖用户数据。");
            DodgeContinuationSetup.Validate(EditorSceneManager.OpenScene(CombatSandboxBuilder.ScenePath, OpenSceneMode.Single));
            CreateActions();
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            // 切换场景会卸载未被场景引用的资源，必须在新场景创建后重新取得资产对象。
            var source = AssetDatabase.LoadAssetAtPath<InputActionAsset>(PlayerLocomotionSetup.ActionsPath);
            var actions = AssetDatabase.LoadAssetAtPath<InputActionAsset>(ActionsPath);
            if (source == null || actions == null) throw new InvalidOperationException("缺少菜单或玩家输入资源。");
            var camera = new GameObject("Menu Camera", typeof(Camera), typeof(AudioListener)).GetComponent<Camera>();
            camera.transform.position = new Vector3(0, 0, -10);
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = Background;
            camera.orthographic = true;
            camera.orthographicSize = 5;
            var canvas = new GameObject("MainMenu", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler),
                typeof(GraphicRaycaster), typeof(MainMenuController));
            var surface = canvas.GetComponent<Canvas>();
            surface.renderMode = RenderMode.ScreenSpaceCamera;
            surface.worldCamera = camera;
            surface.planeDistance = 1;
            var scaler = canvas.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);
            scaler.matchWidthOrHeight = 0.5f;
            var events = new GameObject("Menu EventSystem", typeof(EventSystem), typeof(InputSystemUIInputModule));
            var module = events.GetComponent<InputSystemUIInputModule>();
            module.enabled = false;
            module.UnassignActions();
            module.actionsAsset = actions;
            var refs = AssetDatabase.LoadAllAssetsAtPath(ActionsPath).OfType<InputActionReference>()
                .Where(item => !item.hideFlags.HasFlag(HideFlags.HideInHierarchy)).ToArray();
            InputActionReference Ref(string name) => refs.Single(item => item.action.name == name);
            module.point = Ref("Point"); module.leftClick = Ref("Click"); module.move = Ref("Navigate");
            module.submit = Ref("Submit"); module.cancel = Ref("Cancel");
            module.deselectOnBackgroundClick = false;

            var root = canvas.transform;
            var backdrop = FullPanel(root, "Backdrop");
            Box(backdrop.transform, "Background", 0, 0, 1920, 1080, Background);
            Box(backdrop.transform, "BladeField", 1000, 0, 920, 1080, Hex("162934"));
            var blade = Box(backdrop.transform, "Blade", 1435, 190, 18, 620, Steel);
            blade.localEulerAngles = new Vector3(0, 0, -28);
            var edge = Box(backdrop.transform, "BladeEdge", 1452, 190, 3, 620, Muted);
            edge.localEulerAngles = blade.localEulerAngles;
            var guard = Box(backdrop.transform, "Guard", 1098, 720, 110, 12, Accent);
            guard.localEulerAngles = blade.localEulerAngles;
            var grip = Box(backdrop.transform, "Grip", 1137, 752, 20, 115, Panel);
            grip.localEulerAngles = blade.localEulerAngles;
            Label(backdrop.transform, "Brand", "UNITYARPG   /   近战演练", 112, 65, 800, 42, 22, Muted);
            Label(backdrop.transform, "Footer", "把握出招、闪避与续接的时机。", 112, 993, 850, 42, 23, Muted);
            var main = FullPanel(root, "MainPanel");
            var title = Label(main.transform, "Title", "近战演练", 106, 225, 850, 120, 78, Ink);
            Label(main.transform, "Subtitle", "以进攻起势，以闪避延续。", 112, 355, 800, 55, 28, Muted);
            var start = MenuButton(main.transform, "StartPractice", "开始练习", 112, 523, true);
            var help = MenuButton(main.transform, "OpenHelp", "操作说明", 112, 627);
            var quit = MenuButton(main.transform, "QuitGame", "退出游戏", 112, 731);
            Label(main.transform, "CombatRhythm", "出招  /  闪避  /  续接", 1120, 900, 690, 50, 28, Muted);
            var instructions = FullPanel(root, "HelpPanel");
            Box(instructions.transform, "HelpBackground", 72, 148, 1776, 800, Background);
            var helpTitle = Label(instructions.transform, "HelpTitle", "操作说明", 112, 180, 700, 90, 52, Ink);
            var keys = Label(instructions.transform, "Bindings", "", 112, 315, 530, 505, 25, Accent);
            keys.lineSpacing = 1.38f;
            var descriptions = Label(instructions.transform, "Descriptions",
                "移动\n按住奔跑\n旋转镜头；锁定时左右拨动切换目标\n锁定 / 解锁\n三段轻击，按节奏点击\n松开普通突刺；蓄满自动强化突刺\n方向闪避；无方向输入时后撤\n重新开始练习\n战斗菜单（尚未开放）\n法术（尚未开放）", 710, 315, 1070, 505, 25, Ink);
            descriptions.lineSpacing = keys.lineSpacing;
            Label(instructions.transform, "ContinuationHelp", "轻击后及时闪避可保留下一段；期限内重新点击，接续进攻。", 710, 840, 1060, 72, 23, Muted);
            var back = MenuButton(instructions.transform, "BackToMain", "返回主菜单", 112, 840);
            instructions.SetActive(false);
            var status = Label(root, "Status", "", 112, 920, 850, 50, 24, Accent);
            var data = new SerializedObject(canvas.GetComponent<MainMenuController>());
            Set(data, "menuActions", actions); Set(data, "gameplayActions", source);
            Set(data, "inputModule", module); Set(data, "eventSystem", events.GetComponent<EventSystem>());
            Set(data, "mainPanel", main); Set(data, "helpPanel", instructions);
            Set(data, "startButton", start); Set(data, "helpButton", help); Set(data, "quitButton", quit); Set(data, "backButton", back);
            Set(data, "bindingsText", keys); Set(data, "statusText", status);
            var displays = data.FindProperty("displayLabels"); displays.arraySize = 2;
            displays.GetArrayElementAtIndex(0).objectReferenceValue = title;
            displays.GetArrayElementAtIndex(1).objectReferenceValue = helpTitle;
            data.ApplyModifiedPropertiesWithoutUndo();
            events.GetComponent<EventSystem>().firstSelectedGameObject = start.gameObject;
            if (!EditorSceneManager.SaveScene(scene, ScenePath)) throw new IOException("主菜单保存失败。");
            // 新菜单放在启动位置，保留其他场景条目与开关，只确保练习场可加载。
            var builds = EditorBuildSettings.scenes.Where(item => item.path != ScenePath && item.path != CombatSandboxBuilder.ScenePath).ToList();
            builds.Insert(0, new EditorBuildSettingsScene(CombatSandboxBuilder.ScenePath, true));
            builds.Insert(0, new EditorBuildSettingsScene(ScenePath, true));
            EditorBuildSettings.scenes = builds.ToArray();
            Validate(EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single));
            ValidateBuildScenes();
            Debug.Log("[MainMenu-UI1] PASS: scene saved, reloaded and validated; MainMenu is startup scene.");
        }

        public static void ValidateBuildScenes()
        {
            var enabled = EditorBuildSettings.scenes.Where(s => s.enabled).Select(s => s.path).ToArray();
            if (enabled.Length < 2 || enabled[0] != ScenePath || !enabled.Contains(CombatSandboxBuilder.ScenePath))
                throw new InvalidOperationException("启动场景必须是 MainMenu，且 CombatSandbox 必须启用。");
        }

        public static void UpdateInitialBladeLayout()
        {
            if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            Validate(scene);
            var root = scene.GetRootGameObjects().Single(r => r.name == "MainMenu").transform;
            var guard = (RectTransform)root.Find("Backdrop/Guard");
            var grip = (RectTransform)root.Find("Backdrop/Grip");
            if (guard.anchoredPosition == new Vector2(1098, -720) && grip.anchoredPosition == new Vector2(1137, -752)) return;
            if (guard.anchoredPosition != new Vector2(1722, -722) || grip.anchoredPosition != new Vector2(1742, -748))
                throw new InvalidOperationException("刀柄已有自定义布局，停止更新。");
            guard.anchoredPosition = new Vector2(1098, -720);
            grip.anchoredPosition = new Vector2(1137, -752);
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            Validate(EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single));
            Debug.Log("[MainMenu-UI1] PASS: initial blade layout aligned through Editor API.");
        }

        // 仅供显式修复首次安装中断留下的空引用；普通重复安装仍只校验，不自动修复。
        public static void RepairMissingInputReferences()
        {
            if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            var menu = scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<MainMenuController>(true)).Single();
            var data = new SerializedObject(menu);
            foreach (var pair in new[] { ("menuActions", ActionsPath), ("gameplayActions", PlayerLocomotionSetup.ActionsPath) })
            {
                var field = data.FindProperty(pair.Item1);
                var asset = AssetDatabase.LoadAssetAtPath<InputActionAsset>(pair.Item2);
                if (asset == null || (field.objectReferenceValue != null && field.objectReferenceValue != asset))
                    throw new InvalidOperationException("输入资源不存在或已有自定义引用，停止修复。");
                field.objectReferenceValue = asset;
            }
            data.ApplyModifiedPropertiesWithoutUndo();
            var module = (InputSystemUIInputModule)data.FindProperty("inputModule").objectReferenceValue;
            if (module.actionsAsset != null && AssetDatabase.GetAssetPath(module.actionsAsset) != ActionsPath)
                throw new InvalidOperationException("UI 模块已有自定义资源，停止修复。");
            module.actionsAsset = AssetDatabase.LoadAssetAtPath<InputActionAsset>(ActionsPath);
            Validate(scene);
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            var builds = EditorBuildSettings.scenes.Where(s => s.path != ScenePath && s.path != CombatSandboxBuilder.ScenePath).ToList();
            builds.Insert(0, new EditorBuildSettingsScene(CombatSandboxBuilder.ScenePath, true));
            builds.Insert(0, new EditorBuildSettingsScene(ScenePath, true));
            EditorBuildSettings.scenes = builds.ToArray();
            Validate(EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single));
            ValidateBuildScenes();
            Debug.Log("[MainMenu-UI1] PASS: missing input references repaired; existing assets and IDs preserved.");
        }

        public static void Validate(Scene scene)
        {
            var components = scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<Component>(true)).ToArray();
            if (components.Any(c => c == null) || components.OfType<MainMenuController>().Count() != 1
                || components.OfType<EventSystem>().Count() != 1 || components.OfType<AudioListener>().Count() != 1
                || components.OfType<StandaloneInputModule>().Any())
                throw new InvalidOperationException("菜单组件结构或脚本引用不完整。");
            var data = new SerializedObject(components.OfType<MainMenuController>().Single());
            foreach (var field in new[] { "menuActions", "gameplayActions", "inputModule", "eventSystem", "mainPanel", "helpPanel",
                         "startButton", "helpButton", "quitButton", "backButton", "bindingsText", "statusText" })
                if (data.FindProperty(field).objectReferenceValue == null) throw new InvalidOperationException("菜单缺少引用：" + field);
            if (AssetDatabase.GetAssetPath(data.FindProperty("gameplayActions").objectReferenceValue) != PlayerLocomotionSetup.ActionsPath
                || AssetDatabase.GetAssetPath(data.FindProperty("menuActions").objectReferenceValue) != ActionsPath)
                throw new InvalidOperationException("菜单输入资源引用与约定不符，未覆盖。");
            var canvas = components.OfType<Canvas>().Single();
            if (canvas.worldCamera == null || canvas.renderMode != RenderMode.ScreenSpaceCamera)
                throw new InvalidOperationException("菜单 Canvas 相机引用无效。");
        }

        private static InputActionAsset CreateActions()
        {
            var asset = ScriptableObject.CreateInstance<InputActionAsset>();
            try
            {
                asset.name = "MenuControls";
                var ui = asset.AddActionMap("UI");
                ui.AddAction("Point", InputActionType.PassThrough, "<Mouse>/position", expectedControlLayout: "Vector2");
                ui.AddAction("Click", InputActionType.PassThrough, "<Mouse>/leftButton", expectedControlLayout: "Button");
                ui.AddAction("Navigate", InputActionType.Value, expectedControlLayout: "Vector2").AddCompositeBinding("2DVector")
                    .With("Up", "<Keyboard>/upArrow").With("Down", "<Keyboard>/downArrow")
                    .With("Left", "<Keyboard>/leftArrow").With("Right", "<Keyboard>/rightArrow");
                ui.AddAction("Submit", InputActionType.Button, "<Keyboard>/enter").AddBinding("<Keyboard>/numpadEnter");
                ui.AddAction("Cancel", InputActionType.Button, "<Keyboard>/escape");
                File.WriteAllText(ActionsPath, asset.ToJson(), new UTF8Encoding(false));
            }
            finally { UnityEngine.Object.DestroyImmediate(asset); }
            AssetDatabase.ImportAsset(ActionsPath, ImportAssetOptions.ForceSynchronousImport);
            return AssetDatabase.LoadAssetAtPath<InputActionAsset>(ActionsPath);
        }

        internal static Color Hex(string value) { ColorUtility.TryParseHtmlString("#" + value, out var color); return color; }
        internal static void Set(SerializedObject data, string name, UnityEngine.Object value) => data.FindProperty(name).objectReferenceValue = value;
        internal static GameObject FullPanel(Transform parent, string name)
        {
            var rect = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
            rect.SetParent(parent, false); rect.anchorMin = Vector2.zero; rect.anchorMax = Vector2.one;
            rect.offsetMin = rect.offsetMax = Vector2.zero;
            return rect.gameObject;
        }
        private static RectTransform Rect(Transform parent, string name, float x, float y, float w, float h)
        {
            var rect = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
            rect.SetParent(parent, false); rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0, 1);
            rect.anchoredPosition = new Vector2(x, -y); rect.sizeDelta = new Vector2(w, h);
            return rect;
        }
        internal static RectTransform Box(Transform parent, string name, float x, float y, float w, float h, Color color)
        {
            var rect = Rect(parent, name, x, y, w, h); var image = rect.gameObject.AddComponent<Image>();
            image.color = color; image.raycastTarget = false; return rect;
        }
        internal static Text Label(Transform parent, string name, string text, float x, float y, float w, float h, int size, Color color)
        {
            var label = Rect(parent, name, x, y, w, h).gameObject.AddComponent<Text>();
            label.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            label.text = text; label.fontSize = size; label.color = color; label.raycastTarget = false;
            label.supportRichText = false; label.horizontalOverflow = HorizontalWrapMode.Wrap;
            label.verticalOverflow = VerticalWrapMode.Truncate; return label;
        }
        internal static Button MenuButton(Transform parent, string name, string title, float x, float y, bool primary = false, float width = 530)
        {
            var rect = Box(parent, name, x, y, width, 80, primary ? Steel : Panel);
            var image = rect.GetComponent<Image>(); image.raycastTarget = true;
            var button = rect.gameObject.AddComponent<Button>(); button.targetGraphic = image;
            var colors = button.colors; colors.normalColor = Color.white;
            colors.highlightedColor = new Color(1.25f, 1.25f, 1.25f); colors.selectedColor = colors.highlightedColor;
            colors.pressedColor = new Color(0.75f, 0.75f, 0.75f); colors.fadeDuration = 0.08f; button.colors = colors;
            Box(rect, "Accent", 0, 0, 4, 80, primary ? Accent : Steel);
            var label = Label(rect, "Label", title, 30, 0, width - 60, 80, 29, Ink); label.alignment = TextAnchor.MiddleLeft;
            return button;
        }
    }
}
