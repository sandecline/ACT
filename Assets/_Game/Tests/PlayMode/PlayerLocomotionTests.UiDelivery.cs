using System.Collections;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityARPG.Combat;
using UnityARPG.Enemy;
using UnityARPG.Input;
using UnityARPG.Player;
using UnityARPG.UI;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace UnityARPG.Tests
{
    public partial class PlayerLocomotionTests
    {
        [UnityTest] public IEnumerator UiDeliveryLayoutsAt720p() => CheckUiDelivery(1280, 720);
        [UnityTest] public IEnumerator UiDeliveryLayoutsAt1080p() => CheckUiDelivery(1920, 1080);
        [UnityTest] public IEnumerator UiDeliveryLayoutsAt1440p() => CheckUiDelivery(2560, 1440);

        private IEnumerator CheckUiDelivery(int width, int height)
        {
            using var prefs = new PreferenceScope();
            var original = GamePreferences.Current;
            var folder = $"Layout/{width}x{height}/";
            yield return TogglePause(); yield return UiClick(Pause.transform, "ReturnMainMenu");
            yield return WaitForUiScene(PauseMenuController.MainScenePath);
            var main = Object.FindFirstObjectByType<MainMenuController>();
            main.SendMessage("OnApplicationFocus", true); yield return Frames(3);
            using (var view = new UiEvidenceCapture.View(width, height))
            {
                yield return Frames(2); CheckLayoutAndCapture(view, folder + "MainMenu.png");
                yield return UiClick(main.transform, "OpenHelp");
                CheckLayoutAndCapture(view, folder + "Controls.png");
                yield return SettingsEscape();
                Assert.That(main.HelpVisible, Is.False);
                yield return UiClick(main.transform, "OpenSettings");
                yield return DragUiSensitivity();
                CheckLayoutAndCapture(view, folder + "MainSettings.png");
                yield return UiClick(Settings.transform, "DisplayMode");
                yield return UiClick(Settings.transform, "ApplySettings");
                Assert.That(Settings.AwaitingConfirmation, Is.True);
                CheckLayoutAndCapture(view, folder + "DisplayConfirmation.png");
                yield return UiClick(Settings.transform, "RevertDisplay");
                Assert.That(GamePreferences.Current, Is.EqualTo(original));
                yield return SettingsEscape();
                // 开始按钮也在该离屏尺寸下接受实际 UI 模块的鼠标点击。
                yield return UiClick(main.transform, "StartPractice");
            }
            yield return WaitForUiScene(MainMenuController.CombatScenePath);
            player = GameObject.Find("Player").transform;
            reader = player.GetComponent<PlayerInputReader>(); motor = player.GetComponent<PlayerMotor>();
            controller = player.GetComponent<CharacterController>();
            Target("TargetCenter").GetComponent<EnemyAttackController>().enabled = false;
            reader.SendMessage("OnApplicationFocus", true); yield return Capture();
            Time.captureDeltaTime = 1f / 60;
            using (var view = new UiEvidenceCapture.View(width, height))
            {
                yield return PressLock(); yield return HoldHeavy(); yield return Frames(8);
                CheckLayoutAndCapture(view, folder + "LockAndCharge.png");
                yield return ReleaseHeavy(); yield return WaitForAttackEnd();
                yield return ClickLight(); yield return WaitForCancelElapsed(Attack.Definition.DodgeCancelStartTime);
                yield return PressContinuationDodge(Key.D); yield return Frames(2);
                var deadline = Attack.Combo.ExpiresAt;
                CheckLayoutAndCapture(view, folder + "Continuation.png");
                Assert.That(Attack.Combo.ExpiresAt, Is.EqualTo(deadline));
                yield return TogglePause(); CheckLayoutAndCapture(view, folder + "Pause.png");
                yield return UiClick(Pause.transform, "OpenSettings");
                CheckLayoutAndCapture(view, folder + "PauseSettings.png");
                var samePlayer = player;
                SetKeys(Key.R); yield return Frames(3); SetKeys();
                Assert.That(samePlayer != null && player == samePlayer, Is.True);
                Assert.That(Attack.Combo.ExpiresAt, Is.EqualTo(deadline));
                yield return SettingsEscape(); yield return UiClick(Pause.transform, "ResumePractice");
                Time.captureDeltaTime = 1f / 60;
                yield return WaitForDodgeEnd(); yield return KillForDeathMenu();
                CheckLayoutAndCapture(view, folder + "Death.png");
                var oldPlayer = player;
                yield return UiClick(Pause.transform, "DeathRestart");
                yield return AwaitDeathMenuReload(oldPlayer);
            }
            Assert.That(GamePreferences.Current, Is.EqualTo(original));
            Assert.That(Time.timeScale, Is.EqualTo(1));
            yield return TogglePause(); yield return UiClick(Pause.transform, "ReturnMainMenu");
            yield return WaitForUiScene(PauseMenuController.MainScenePath);
            Assert.That(Object.FindObjectsByType<EventSystem>(FindObjectsSortMode.None).Length, Is.EqualTo(1));
            TestContext.WriteLine($"UI delivery {width}x{height}: 9 pages, text/glyph/bounds/raycast checks, slider drag and round-trip flow passed; offscreen Editor validation.");
        }

        private IEnumerator WaitForUiScene(string path)
        {
            for (var i = 0; i < 180 && SceneManager.GetActiveScene().path != path; i++) yield return null;
            Assert.That(SceneManager.GetActiveScene().path, Is.EqualTo(path));
            yield return Frames(2);
        }

        private IEnumerator DragUiSensitivity()
        {
            var slider = Sensitivity; var before = Settings.Draft.sensitivity;
            var handle = slider.handleRect;
            var area = (RectTransform)handle.parent;
            var camera = slider.GetComponentInParent<Canvas>().worldCamera;
            Canvas.ForceUpdateCanvases();
            var from = RectTransformUtility.WorldToScreenPoint(camera, handle.TransformPoint(handle.rect.center));
            var ratio = before < 1.5f ? 0.8f : 0.2f;
            var local = new Vector3(Mathf.Lerp(area.rect.xMin, area.rect.xMax, ratio), area.rect.center.y);
            var to = RectTransformUtility.WorldToScreenPoint(camera, area.TransformPoint(local));
            InputSystem.QueueStateEvent(mouse, new MouseState { position = from }); yield return Frames(2);
            InputSystem.QueueStateEvent(mouse, new MouseState { position = from }.WithButton(MouseButton.Left)); yield return Frames(2);
            InputSystem.QueueStateEvent(mouse, new MouseState { position = to }.WithButton(MouseButton.Left)); yield return Frames(2);
            InputSystem.QueueStateEvent(mouse, new MouseState { position = to }); yield return Frames(2);
            Assert.That(Mathf.Abs(Settings.Draft.sensitivity - before), Is.GreaterThan(0.2f), "滑条拖动必须经过 UI 输入而实际改变草稿。");
        }

        private static void CheckLayoutAndCapture(UiEvidenceCapture.View view, string path)
        {
            view.Refresh();
            Assert.That(view.Camera.pixelWidth, Is.EqualTo(view.Width));
            Assert.That(view.Camera.pixelHeight, Is.EqualTo(view.Height));
            var canvases = Object.FindObjectsByType<Canvas>(FindObjectsSortMode.None)
                .Where(c => c.worldCamera == view.Camera && (c.GetComponent<CanvasGroup>() == null || c.GetComponent<CanvasGroup>().alpha > 0)).ToArray();
            var textCount = 0;
            foreach (var canvas in canvases)
            {
                foreach (var label in canvas.GetComponentsInChildren<Text>())
                {
                    if (string.IsNullOrEmpty(label.text)) continue;
                    textCount++;
                    AssertInsideViewport(view, label.rectTransform);
                    Assert.That(label.preferredHeight, Is.LessThanOrEqualTo(label.rectTransform.rect.height + 2), path + "/" + label.name + " 文字高度溢出");
                    foreach (var character in label.text.Where(c => !char.IsWhiteSpace(c)).Distinct())
                        Assert.That(label.font.HasCharacter(character), Is.True, path + "/" + label.name + " 缺字：" + character);
                }
                foreach (var control in canvas.GetComponentsInChildren<Selectable>().Where(s => s.IsInteractable()))
                {
                    var rect = control.GetComponent<RectTransform>(); AssertInsideViewport(view, rect);
                    var point = RectTransformUtility.WorldToScreenPoint(view.Camera, rect.TransformPoint(rect.rect.center));
                    var hits = new List<RaycastResult>();
                    Assert.That(EventSystem.current, Is.Not.Null);
                    EventSystem.current.RaycastAll(new PointerEventData(EventSystem.current) { position = point }, hits);
                    var hit = hits.FirstOrDefault().gameObject;
                    Assert.That(hit != null ? hit.GetComponentInParent<Selectable>() : null, Is.EqualTo(control), path + "/" + control.name + " 被遮挡或无法命中，首个射线目标为 " + (hit ? hit.name : "无") + "，位置 " + point);
                }
            }
            Assert.That(textCount, Is.GreaterThan(0));
            view.Save(path);
            TestContext.WriteLine($"{path}: {textCount} visible text elements, {view.Width}x{view.Height}");
        }

        private static void AssertInsideViewport(UiEvidenceCapture.View view, RectTransform rect)
        {
            var corners = new Vector3[4]; rect.GetWorldCorners(corners);
            foreach (var corner in corners)
            {
                var screen = view.Camera.WorldToScreenPoint(corner);
                Assert.That(screen.x, Is.InRange(-2f, view.Width + 2f), rect.name + " 超出水平边界");
                Assert.That(screen.y, Is.InRange(-2f, view.Height + 2f), rect.name + " 超出垂直边界");
            }
        }
    }
}
