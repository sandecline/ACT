using System.Collections;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using UnityARPG.Input;
using UnityARPG.UI;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.InputSystem.UI;
using UnityEngine.TestTools;

namespace UnityARPG.Tests
{
    public sealed partial class MainMenuTests
    {
        private BindingSettingsPanel BindingPage => menu.GetComponentInChildren<BindingSettingsPanel>(true);
        private SettingsPanel SettingsPage => menu.GetComponentInChildren<SettingsPanel>(true);

        private IEnumerator OpenBindings()
        {
            yield return Click("OpenSettings"); yield return Click("OpenBindings");
            Assert.That(BindingPage.IsOpen, Is.True);
            Assert.That(EventSystem.current.currentSelectedGameObject.name, Is.EqualTo("Binding0"));
        }

        private IEnumerator CaptureKey(int row, Key key)
        {
            yield return Click("Binding" + row);
            yield return Frames(3);
            Assert.That(BindingPage.IsListening, Is.True);
            yield return KeyPress(key); yield return Frames(3);
            Assert.That(BindingPage.BlocksMenuInput, Is.False);
        }

        [UnityTest]
        public IEnumerator DefenseBindingRowUpdatesMainMenuHelp()
        {
            yield return OpenBindings();
            Assert.That(BindingPage.Draft.Entries[12].Label, Is.EqualTo("防御"));
            yield return CaptureKey(12, Key.K);
            yield return Click("ApplyBindings");
            yield return Frames(2);
            Assert.That(menu.BindingHelp.Split('\n')[10], Is.EqualTo("K"));
        }

        [UnityTest]
        public IEnumerator BindingPageDraftCancelApplyAndHelpStayConsistent()
        {
            yield return OpenBindings();
            yield return CaptureKey(6, Key.J);
            Assert.That(BindingPage.Draft.Entries[6].Path, Is.EqualTo("<Keyboard>/j"));
            Assert.That(PlayerPrefs.HasKey(BindingPreferences.StorageKey), Is.False);
            yield return Click("BackFromBindings");
            Assert.That(SettingsPage.IsOpen, Is.True);
            yield return Click("OpenBindings");
            Assert.That(BindingPage.Draft.Entries[6].Path, Is.EqualTo("<Keyboard>/leftShift"));
            yield return CaptureKey(6, Key.J); yield return Click("ApplyBindings");
            Assert.That(BindingPage.Status, Does.Contain("已保存"));
            Assert.That(PlayerPrefs.HasKey(BindingPreferences.StorageKey), Is.True);
            UiEvidenceCapture.Save("Bindings/PageSaved.png"); yield return Frames(2);
            yield return KeyPress(Key.Escape);
            Assert.That(BindingPage.IsOpen, Is.False); Assert.That(SettingsPage.IsOpen, Is.True);
            yield return KeyPress(Key.Escape); yield return Click("OpenHelp");
            Assert.That(menu.HelpVisible, Is.True);
            Assert.That(menu.BindingHelp.Split('\n')[6], Is.EqualTo("J"));
        }

        [UnityTest]
        public IEnumerator BindingCaptureConflictsCancelAndDefaultsPreserveSavedState()
        {
            yield return OpenBindings(); yield return CaptureKey(6, Key.W);
            Assert.That(BindingPage.Status, Does.Contain("相同按键"));
            Assert.That(BindingPage.Draft.Entries[6].Path, Is.EqualTo("<Keyboard>/leftShift"));
            UiEvidenceCapture.Save("Bindings/Conflict.png"); yield return Frames(2);
            yield return Click("Binding6"); yield return Frames(3); yield return KeyPress(Key.Escape); yield return Frames(2);
            Assert.That(BindingPage.IsOpen, Is.True, "捕获中的 Esc 不能同时离开页面。");
            Assert.That(BindingPage.Status, Does.Contain("取消"));
            yield return CaptureKey(6, Key.J); yield return Click("ApplyBindings");
            var saved = PlayerPrefs.GetString(BindingPreferences.StorageKey);
            yield return Click("BindingDefaults");
            Assert.That(BindingPage.Draft.Entries[6].Path, Is.EqualTo("<Keyboard>/leftShift"));
            Assert.That(PlayerPrefs.GetString(BindingPreferences.StorageKey), Is.EqualTo(saved));
            yield return Click("BackFromBindings"); yield return Click("OpenBindings");
            Assert.That(BindingPage.Draft.Entries[6].Path, Is.EqualTo("<Keyboard>/j"));
            yield return Click("BindingDefaults"); yield return Click("ApplyBindings");
            Assert.That(PlayerPrefs.HasKey(BindingPreferences.StorageKey), Is.False);
        }

        [UnityTest]
        public IEnumerator CaptureWaitsForOpeningEnterAndAcceptsMouseButton()
        {
            yield return OpenBindings();
            InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.Enter)); yield return Frames(3);
            Assert.That(BindingPage.BlocksMenuInput, Is.True);
            Assert.That(BindingPage.IsListening, Is.False, "打开捕获的 Enter 尚未释放。");
            Assert.That(BindingPage.Draft.Entries[0].Path, Is.EqualTo("<Keyboard>/w"));
            InputSystem.QueueStateEvent(keyboard, new KeyboardState()); yield return Frames(4);
            Assert.That(BindingPage.IsListening, Is.True);
            yield return KeyPress(Key.I); yield return Frames(2);
            Assert.That(BindingPage.Draft.Entries[0].Path, Is.EqualTo("<Keyboard>/i"));
            yield return Click("Binding6"); yield return Frames(3);
            InputSystem.QueueDeltaStateEvent(mouse.delta, new Vector2(200, 300)); yield return Frames(2);
            Assert.That(BindingPage.IsListening, Is.True, "鼠标移动不能成为按钮绑定。");
            InputSystem.QueueStateEvent(mouse, new MouseState().WithButton(MouseButton.Back)); yield return Frames(3);
            Assert.That(BindingPage.BlocksMenuInput, Is.True, "新鼠标键未松开，菜单继续屏蔽。");
            InputSystem.QueueStateEvent(mouse, new MouseState()); yield return Frames(4);
            Assert.That(BindingPage.Draft.Entries[6].Path, Is.EqualTo("<Mouse>/backButton"));
            Assert.That(BindingPage.BlocksMenuInput, Is.False);
        }

        [UnityTest]
        public IEnumerator CaptureFocusLossTimeoutAndDisableReleaseInput()
        {
            yield return OpenBindings(); yield return Click("Binding6"); yield return Frames(3);
            menu.SendMessage("OnApplicationFocus", false); yield return Frames(3);
            Assert.That(BindingPage.Status, Does.Contain("失去焦点"));
            InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.J)); yield return Frames(2);
            menu.SendMessage("OnApplicationFocus", true); yield return Frames(3);
            Assert.That(BindingPage.BlocksMenuInput, Is.True);
            InputSystem.QueueStateEvent(keyboard, new KeyboardState()); yield return Frames(4);
            Assert.That(BindingPage.BlocksMenuInput, Is.False);
            Assert.That(BindingPage.Draft.Entries[6].Path, Is.EqualTo("<Keyboard>/leftShift"));
            typeof(BindingSettingsPanel).GetField("captureSeconds", BindingFlags.NonPublic | BindingFlags.Instance).SetValue(BindingPage, 0.15f);
            yield return Click("Binding6"); yield return new WaitForSecondsRealtime(0.25f); yield return Frames(3);
            Assert.That(BindingPage.Status, Does.Contain("超时"));
            Assert.That(BindingPage.BlocksMenuInput, Is.False);
            yield return Click("Binding6"); yield return Frames(2);
            SettingsPage.gameObject.SetActive(false); yield return Frames(3);
            Assert.That(BindingPage.BlocksMenuInput, Is.False);
            Assert.That(Object.FindFirstObjectByType<InputSystemUIInputModule>().enabled, Is.True);
            Assert.That(PlayerPrefs.HasKey(BindingPreferences.StorageKey), Is.False);
        }

        [UnityTest]
        public IEnumerator SamePointerHelpWorksAfterRepeatedMenuReload()
        {
            for (var i = 0; i < 3; i++)
            {
                if (i > 0) yield return LoadMenu();
                yield return Click("OpenHelp");
                var module = Object.FindFirstObjectByType<InputSystemUIInputModule>();
                Assert.That(menu.HelpVisible, Is.True, $"reload={i}, module={module.enabled}, point={module.point.action.ReadValue<Vector2>()}, mouse={mouse.position.ReadValue()}");
            }
        }
    }
}
