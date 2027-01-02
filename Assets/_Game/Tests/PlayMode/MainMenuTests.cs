using System.Collections;
using System.IO;
using System.Linq;
using NUnit.Framework;
using UnityARPG.Combat;
using UnityARPG.Input;
using UnityARPG.UI;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;
#if UNITY_EDITOR
using UnityEditor.SceneManagement;
#endif

namespace UnityARPG.Tests
{
    public sealed partial class MainMenuTests
    {
        private const string MenuPath = "Assets/_Game/Scenes/MainMenu.unity";
        private Keyboard keyboard;
        private Mouse mouse;
        private MainMenuController menu;
        private InputSettings originalSettings, settings;
        private HideFlags originalFlags;
        private bool originalBackground;
        private float originalCaptureDelta;
        private BindingPreferenceScope bindingPreferences;

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            bindingPreferences = new BindingPreferenceScope();
            originalSettings = InputSystem.settings;
            originalFlags = originalSettings.hideFlags;
            originalSettings.hideFlags = HideFlags.DontUnloadUnusedAsset;
            settings = Object.Instantiate(originalSettings);
            settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
            settings.updateMode = InputSettings.UpdateMode.ProcessEventsInDynamicUpdate;
#if UNITY_EDITOR
            settings.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
#endif
            InputSystem.settings = settings;
            originalBackground = Application.runInBackground;
            Application.runInBackground = true;
            originalCaptureDelta = Time.captureDeltaTime;
            Time.captureDeltaTime = 1f / 60;
            keyboard = InputSystem.AddDevice<Keyboard>();
            mouse = InputSystem.AddDevice<Mouse>();
            yield return LoadMenu();
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            if (menu != null) menu.enabled = false;
            var reader = Object.FindFirstObjectByType<PlayerInputReader>();
            if (reader != null) reader.enabled = false;
            InputSystem.RemoveDevice(keyboard);
            InputSystem.RemoveDevice(mouse);
            InputSystem.settings = originalSettings;
            originalSettings.hideFlags = originalFlags;
            Object.Destroy(settings);
            Application.runInBackground = originalBackground;
            Time.captureDeltaTime = originalCaptureDelta;
            bindingPreferences.Dispose();
            yield return null;
        }

        private IEnumerator LoadMenu()
        {
#if UNITY_EDITOR
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode(MenuPath, new LoadSceneParameters(LoadSceneMode.Single));
#else
            Assert.Ignore("UI1 测试在 Editor Play Mode 中运行。");
#endif
            yield return null;
            menu = Object.FindFirstObjectByType<MainMenuController>();
            Assert.That(menu, Is.Not.Null);
            menu.SendMessage("OnApplicationFocus", true);
            yield return Frames(2);
        }

        [UnityTest]
        public IEnumerator MenuHasReadableChineseAndBindingsWithoutGameplay()
        {
            Assert.That(Cursor.lockState, Is.EqualTo(CursorLockMode.None));
            Assert.That(Cursor.visible, Is.True);
            Assert.That(Object.FindObjectsByType<PlayerInputReader>(FindObjectsSortMode.None), Is.Empty);
            Assert.That(Object.FindObjectsByType<EventSystem>(FindObjectsSortMode.None).Length, Is.EqualTo(1));
            Assert.That(menu.HelpVisible, Is.False);
            foreach (var label in menu.GetComponentsInChildren<Text>(true))
            {
                Assert.That(label.font, Is.Not.Null);
                foreach (var character in label.text.Where(c => c > 127).Distinct())
                    Assert.That(label.font.HasCharacter(character), Is.True, label.name + " 缺字：" + character);
            }
            Assert.That(menu.BindingHelp.Split('\n').Length, Is.EqualTo(11));
            Assert.That(menu.BindingHelp, Does.Contain("W").And.Contain("Ctrl").And.Contain("R"));
            Assert.That(Time.timeScale, Is.EqualTo(1));
            yield return null;
        }

        [UnityTest]
        public IEnumerator HelpRefreshesBindingsOnRuntimeCopy()
        {
            const System.Reflection.BindingFlags flags = System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance;
            var source = (InputActionAsset)typeof(MainMenuController).GetField("gameplayActions", flags).GetValue(menu);
            var copy = (InputActionAsset)typeof(MainMenuController).GetField("bindingActions", flags).GetValue(menu);
            Assert.That(copy, Is.Not.SameAs(source));
            try
            {
                menu.SendMessage("OnApplicationFocus", true); yield return Frames(2);
                yield return Click("OpenHelp");
                copy.FindAction("Gameplay/LockTarget").ApplyBindingOverride("<Keyboard>/j");
                yield return Frames(2);
                Assert.That(menu.BindingHelp.Split('\n')[3], Is.EqualTo("J"));
                Assert.That(source.FindAction("Gameplay/LockTarget").bindings[0].effectivePath,
                    Is.EqualTo("<Mouse>/middleButton"));
                copy.FindAction("Gameplay/LockTarget").RemoveAllBindingOverrides(); yield return Frames(2);
                Assert.That(menu.BindingHelp.Split('\n')[3], Is.EqualTo("鼠标中键"));
            }
            finally
            {
                copy.RemoveAllBindingOverrides();
            }
        }

        [UnityTest]
        public IEnumerator SavedBindingsRefreshMenuAndLoadIntoNewScene()
        {
            const System.Reflection.BindingFlags flags = System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance;
            var source = (InputActionAsset)typeof(MainMenuController).GetField("gameplayActions", flags).GetValue(menu);
            var draft = new BindingSettingsDraft(source);
            Assert.That(draft.TrySetBinding(BindingPreferencesTests.Index(draft, "锁定 / 解锁"), "<Keyboard>/j", out var error), Is.True, error);
            Assert.That(draft.TrySave(out error), Is.True, error);
            yield return Click("OpenHelp"); yield return Frames(2);
            Assert.That(menu.HelpVisible, Is.True);
            Assert.That(menu.BindingHelp.Split('\n')[3], Is.EqualTo("J"));
            menu.enabled = false;
            Assert.That(draft.TrySetBinding(BindingPreferencesTests.Index(draft, "重击"), "<Keyboard>/g", out error), Is.True, error);
            Assert.That(draft.TrySave(out error), Is.True, error);
            menu.enabled = true; menu.SendMessage("OnApplicationFocus", true); yield return Frames(2);
            Assert.That(menu.BindingHelp.Split('\n')[5], Is.EqualTo("G"));
            Assert.That(source.FindAction("Gameplay/LockTarget").bindings[0].effectivePath, Is.EqualTo("<Mouse>/middleButton"));
            yield return LoadMenu();
            // 重载后鼠标停在同一位置仍须能点击；由独立回归覆盖 Point 初始状态读取。
            yield return Click("OpenHelp"); yield return Frames(2);
            Assert.That(menu.HelpVisible, Is.True);
            Assert.That(menu.BindingHelp.Split('\n')[3], Is.EqualTo("J"));
            Assert.That(menu.BindingHelp.Split('\n')[5], Is.EqualTo("G"));
            UiEvidenceCapture.Save("Bindings/SavedControls.png");
            yield return Click("BackToMain"); yield return Click("StartPractice");
            var deadline = Time.realtimeSinceStartup + 10;
            while (SceneManager.GetActiveScene().path != MainMenuController.CombatScenePath && Time.realtimeSinceStartup < deadline)
                yield return null;
            Assert.That(SceneManager.GetActiveScene().path, Is.EqualTo(MainMenuController.CombatScenePath));
            yield return Frames(2);
            var reader = Object.FindFirstObjectByType<PlayerInputReader>();
            Assert.That(reader.GetBindingLabel("Gameplay/LockTarget"), Is.EqualTo("J"));
            Assert.That(reader.GetBindingLabel("Gameplay/HeavyAttack"), Is.EqualTo("G"));
        }

        [UnityTest]
        public IEnumerator MouseHelpBackAndEscapeDoNotEnterCombat()
        {
            yield return Click("OpenHelp");
            Assert.That(menu.HelpVisible, Is.True);
            yield return Click("BackToMain");
            Assert.That(menu.HelpVisible, Is.False);
            yield return Click("OpenHelp");
            yield return KeyPress(Key.Escape);
            Assert.That(menu.HelpVisible, Is.False);
            yield return KeyPress(Key.Escape);
            Assert.That(SceneManager.GetActiveScene().path, Is.EqualTo(MenuPath));
            Assert.That(menu.IsLoading, Is.False);
        }

        [UnityTest]
        public IEnumerator KeyboardNavigationAndSubmitOpenHelp()
        {
            Assert.That(EventSystem.current.currentSelectedGameObject.name, Is.EqualTo("StartPractice"));
            yield return KeyPress(Key.DownArrow);
            Assert.That(EventSystem.current.currentSelectedGameObject.name, Is.EqualTo("OpenHelp"));
            yield return KeyPress(Key.Enter);
            Assert.That(menu.HelpVisible, Is.True);
            yield return KeyPress(Key.Enter);
            Assert.That(menu.HelpVisible, Is.False);
        }

        [UnityTest]
        public IEnumerator LostFocusDiscardsMenuClickAndRequiresFreshPress()
        {
            menu.SendMessage("OnApplicationFocus", false);
            yield return Click("StartPractice");
            Assert.That(menu.IsLoading, Is.False);
            Assert.That(SceneManager.GetActiveScene().path, Is.EqualTo(MenuPath));
            menu.SendMessage("OnApplicationFocus", true);
            yield return Frames(3);
            Assert.That(menu.IsLoading, Is.False);
            yield return Click("OpenHelp");
            Assert.That(menu.HelpVisible, Is.True);
        }

        [UnityTest]
        public IEnumerator StartPracticeSuppressesHeldMouseAndRepeatedLoadsCleanInput()
        {
            for (var cycle = 0; cycle < 2; cycle++)
            {
                yield return Click("StartPractice", true);
                var deadline = Time.realtimeSinceStartup + 10;
                while (SceneManager.GetActiveScene().path != MainMenuController.CombatScenePath && Time.realtimeSinceStartup < deadline)
                    yield return null;
                Assert.That(SceneManager.GetActiveScene().path, Is.EqualTo(MainMenuController.CombatScenePath));
                yield return Frames(2);
                Assert.That(Object.FindObjectsByType<MainMenuController>(FindObjectsSortMode.None), Is.Empty);
                Assert.That(Object.FindObjectsByType<EventSystem>(FindObjectsSortMode.None), Is.Empty);
                Assert.That(Object.FindObjectsByType<AudioListener>(FindObjectsSortMode.None).Length, Is.EqualTo(1));
                var reader = Object.FindFirstObjectByType<PlayerInputReader>();
                Assert.That(Object.FindObjectsByType<PlayerInputReader>(FindObjectsSortMode.None).Length, Is.EqualTo(1));
                // 批处理没有真实窗口焦点；显式执行正常启动捕获，覆盖鼠标仍按住的切场边界。
                reader.SendMessage("OnApplicationFocus", true);
                reader.SendMessage("Start");
                var attack = reader.GetComponent<PlayerAttackController>();
                yield return Frames(60);
                Assert.That(attack.IsAttacking, Is.False);
                Assert.That(attack.IsCharging, Is.False);
                InputSystem.QueueStateEvent(mouse, new MouseState());
                yield return Frames(2);
                InputSystem.QueueStateEvent(mouse, new MouseState().WithButton(MouseButton.Left));
                yield return Frames(2);
                Assert.That(attack.IsAttacking, Is.True);
                InputSystem.QueueStateEvent(mouse, new MouseState());
                yield return Frames(2);
                yield return LoadMenu();
                Assert.That(Object.FindObjectsByType<EventSystem>(FindObjectsSortMode.None).Length, Is.EqualTo(1));
                Assert.That(Object.FindObjectsByType<MainMenuController>(FindObjectsSortMode.None).Length, Is.EqualTo(1));
            }
        }

        [UnityTest]
        public IEnumerator MenuAndHelpRenderWithUnclippedText()
        {
            if (SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null)
                Assert.Ignore("截图需要实际图形设备，不能把无图形模式记为渲染通过。");
            yield return Frames(3);
            Capture("MainMenu.png");
            var landscape = menu.transform.Find("Backdrop/MoonlitPass").GetComponent<Graphic>();
            Assert.That(landscape.depth, Is.GreaterThanOrEqualTo(0), "主菜单远景未进入绘制队列");
            Assert.That(landscape.canvasRenderer.GetMesh()?.vertexCount, Is.GreaterThan(0), "主菜单远景没有绘制几何体");
            yield return Frames(2);
            yield return Click("OpenHelp");
            Canvas.ForceUpdateCanvases();
            foreach (var label in menu.GetComponentsInChildren<Text>())
                Assert.That(label.preferredHeight, Is.LessThanOrEqualTo(label.rectTransform.rect.height + 2), label.name + " 文字高度溢出");
            var instructions = menu.transform.Find("HelpPanel/IaiInstructions").GetComponent<Text>();
            Assert.That(instructions.text, Does.Contain("已收刀").And.Contain("战意"));
            Assert.That(menu.transform.Find("HelpPanel/ContinuationHelp").GetComponent<Text>().text,
                Does.Contain(menu.BindingHelp.Split('\n')[4]).And.Contain(menu.BindingHelp.Split('\n')[5]));
            Capture("Controls.png");
        }

        private static void Capture(string name)
        {
            UiEvidenceCapture.Save("MainMenu-UI1-Editor-2026-11-16/" + name);
        }

        private IEnumerator Click(string name, bool holdRight = false)
        {
            var button = menu.GetComponentsInChildren<Button>(true).Single(b => b.name == name);
            var rect = button.GetComponent<RectTransform>();
            var camera = menu.GetComponent<Canvas>().worldCamera;
            Canvas.ForceUpdateCanvases();
            var point = RectTransformUtility.WorldToScreenPoint(camera, rect.TransformPoint(rect.rect.center));
            var hits = new System.Collections.Generic.List<RaycastResult>();
            EventSystem.current.RaycastAll(new PointerEventData(EventSystem.current) { position = point }, hits);
            Assert.That(hits.FirstOrDefault().gameObject, Is.EqualTo(button.gameObject), "目标按钮必须位于当前可点击位置：" + name);
            InputSystem.QueueStateEvent(mouse, new MouseState { position = point });
            yield return Frames(2);
            InputSystem.QueueStateEvent(mouse, new MouseState { position = point }.WithButton(MouseButton.Left).WithButton(MouseButton.Right, holdRight));
            yield return Frames(2);
            InputSystem.QueueStateEvent(mouse, new MouseState { position = point }.WithButton(MouseButton.Right, holdRight));
            yield return Frames(2);
        }

        private IEnumerator KeyPress(Key key)
        {
            InputSystem.QueueStateEvent(keyboard, new KeyboardState(key));
            yield return Frames(2);
            InputSystem.QueueStateEvent(keyboard, new KeyboardState());
            yield return Frames(2);
        }

        private static IEnumerator Frames(int count)
        {
            for (var i = 0; i < count; i++) yield return null;
        }
    }
}
