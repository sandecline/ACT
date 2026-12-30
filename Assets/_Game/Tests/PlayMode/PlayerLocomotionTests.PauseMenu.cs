using System.Collections;
using System.Linq;
using NUnit.Framework;
using UnityARPG.Combat;
using UnityARPG.Enemy;
using UnityARPG.Input;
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
        private PauseMenuController Pause => Object.FindFirstObjectByType<PauseMenuController>();

        [TearDown]
        public void RestorePauseClock()
        {
            if (Pause != null) Pause.enabled = false;
            Time.timeScale = 1;
        }

        [UnityTest]
        public IEnumerator PauseFreezesAttackAndDiscardsBufferedRequest()
        {
            Teleport(new Vector3(-4, 0, -4));
            yield return ClickLight(); yield return ClickLight();
            Assert.That(Attack.HasBufferedLight, Is.True);
            yield return TogglePause();
            Assert.That(Attack.HasBufferedLight, Is.False);
            var elapsed = Attack.Elapsed;
            var position = player.position;
            var clock = Time.timeAsDouble;
            SetKeys(Key.W, Key.R);
            yield return new WaitForSecondsRealtime(0.1f);
            Assert.That(Attack.Elapsed, Is.EqualTo(elapsed));
            Assert.That(Time.timeAsDouble, Is.EqualTo(clock));
            Assert.That(player.position, Is.EqualTo(position));
            Assert.That(Cursor.visible, Is.True);
            SetKeys();
            yield return UiClick(Pause.transform, "ResumePractice");
            Assert.That(Pause.IsPaused, Is.False);
            Assert.That(Attack.HasBufferedLight, Is.False);
            Time.captureDeltaTime = 1f / 60;
            yield return WaitForAttackEnd();
            Assert.That(Attack.IsAttacking, Is.False);
        }

        [UnityTest]
        public IEnumerator PauseCancelsChargeAndResumeDoesNotReleaseAttack()
        {
            InputSystem.QueueStateEvent(mouse, new MouseState().WithButton(MouseButton.Right));
            yield return Frames(5);
            Assert.That(Attack.IsCharging, Is.True);
            yield return TogglePause();
            Assert.That(Attack.IsCharging, Is.False);
            InputSystem.QueueStateEvent(mouse, new MouseState());
            yield return Frames(3);
            yield return TogglePause();
            yield return Frames(60);
            Assert.That(Attack.IsAttacking, Is.False);
            yield return ClickLight();
            Assert.That(Attack.IsAttacking, Is.True);
        }

        [UnityTest]
        public IEnumerator PausePreservesDodgeAndFixedContinuationDeadline()
        {
            Teleport(new Vector3(-4, 0, -4));
            yield return Frames(2); yield return ClickLight();
            yield return WaitForCancelElapsed(Attack.Definition.DodgeCancelStartTime);
            yield return PressContinuationDodge(Key.D);
            yield return TogglePause();
            var elapsed = Dodge.Elapsed;
            var deadline = Attack.Combo.ExpiresAt;
            var remaining = deadline - Time.timeAsDouble;
            yield return new WaitForSecondsRealtime(0.12f);
            Assert.That(Dodge.IsDodging, Is.True);
            Assert.That(Dodge.Elapsed, Is.EqualTo(elapsed));
            Assert.That(Attack.Combo.ExpiresAt, Is.EqualTo(deadline));
            Assert.That(deadline - Time.timeAsDouble, Is.EqualTo(remaining));
            yield return TogglePause(); yield return WaitForDodgeEnd(); yield return ClickLight();
            Assert.That(Attack.CurrentAttackIndex, Is.EqualTo(1));
        }

        [UnityTest]
        public IEnumerator PauseFreezesLiveEnemyCameraAndLock()
        {
            var enemy = GameObject.Find("TargetCenter").GetComponent<EnemyAttackController>();
            enemy.enabled = true; Teleport(new Vector3(0, 0, 3.6f));
            yield return PressLock();
            for (var i = 0; i < 120 && !enemy.IsAttacking; i++) yield return null;
            Assert.That(enemy.IsAttacking, Is.True);
            yield return TogglePause();
            var phase = enemy.Phase;
            var progress = enemy.PhaseProgress;
            var health = player.GetComponent<ActorHealth>().Current;
            var angle = Camera.main.transform.rotation;
            var target = Lock.CurrentTarget;
            InputSystem.QueueStateEvent(mouse, new MouseState { delta = new Vector2(500, 500) });
            yield return new WaitForSecondsRealtime(0.1f);
            Assert.That(enemy.Phase, Is.EqualTo(phase));
            Assert.That(enemy.PhaseProgress, Is.EqualTo(progress));
            Assert.That(player.GetComponent<ActorHealth>().Current, Is.EqualTo(health));
            Assert.That(Camera.main.transform.rotation, Is.EqualTo(angle));
            Assert.That(Lock.CurrentTarget, Is.EqualTo(target));
            UiEvidenceCapture.Save("Settings-UI3-Editor-2026-11-17/PauseMenu.png");
            yield return TogglePause();
        }

        [UnityTest]
        public IEnumerator PauseFocusLossKeepsComboButDoesNotAutoResume()
        {
            Time.timeScale = 0.5f;
            yield return ClickLight(); yield return TogglePause();
            reader.SendMessage("OnApplicationFocus", false);
            Assert.That(Attack.Combo.NextIndex, Is.EqualTo(1));
            yield return Frames(2);
            reader.SendMessage("OnApplicationFocus", true);
            yield return Frames(2);
            Assert.That(Pause.IsPaused, Is.True);
            Assert.That(reader.IsGameplayActive, Is.False);
            yield return UiClick(Pause.transform, "ResumePractice");
            Assert.That(Time.timeScale, Is.EqualTo(0.5f));
            Assert.That(reader.IsGameplayActive, Is.True);
            Assert.That(Attack.IsAttacking, Is.True);
        }

        [UnityTest]
        public IEnumerator PauseWinsSimultaneousResetAndRestartRestoresScene()
        {
            var oldPlayer = player;
            Time.captureDeltaTime = 0;
            SetKeys(Key.Escape, Key.R); yield return Frames(3); SetKeys(); yield return Frames(2);
            Assert.That(Pause.IsPaused, Is.True);
            Assert.That(player, Is.EqualTo(oldPlayer));
            yield return UiClick(Pause.transform, "RestartPractice");
            for (var i = 0; i < 180 && oldPlayer != null; i++) yield return null;
            Assert.That(oldPlayer == null, Is.True);
            Assert.That(Time.timeScale, Is.EqualTo(1));
            Assert.That(Object.FindObjectsByType<PlayerInputReader>(FindObjectsSortMode.None).Length, Is.EqualTo(1));
            Assert.That(Pause.IsPaused, Is.False);
        }

        [UnityTest]
        public IEnumerator PauseReturnMainThenStartHasNoDuplicateMenus()
        {
            yield return TogglePause(); yield return UiClick(Pause.transform, "ReturnMainMenu");
            for (var i = 0; i < 180 && SceneManager.GetActiveScene().path != PauseMenuController.MainScenePath; i++) yield return null;
            Assert.That(SceneManager.GetActiveScene().path, Is.EqualTo(PauseMenuController.MainScenePath));
            Assert.That(Time.timeScale, Is.EqualTo(1));
            var main = Object.FindFirstObjectByType<MainMenuController>();
            main.SendMessage("OnApplicationFocus", true); yield return Frames(2);
            yield return UiClick(main.transform, "StartPractice");
            for (var i = 0; i < 180 && SceneManager.GetActiveScene().path != MainMenuController.CombatScenePath; i++) yield return null;
            Assert.That(SceneManager.GetActiveScene().path, Is.EqualTo(MainMenuController.CombatScenePath));
            Assert.That(Object.FindObjectsByType<PauseMenuController>(FindObjectsSortMode.None).Length, Is.EqualTo(1));
            Assert.That(Object.FindObjectsByType<EventSystem>(FindObjectsSortMode.None), Is.Empty);
            Assert.That(Time.timeScale, Is.EqualTo(1));
        }

        [UnityTest]
        public IEnumerator DisablingPausedOwnerRestoresClockAndCapture()
        {
            yield return TogglePause(); Pause.enabled = false; yield return Frames(2);
            Assert.That(Time.timeScale, Is.EqualTo(1));
            Assert.That(reader.IsMenuPaused, Is.False);
            Assert.That(reader.IsGameplayActive, Is.False);
            yield return Capture();
            Assert.That(reader.IsGameplayActive, Is.True);
        }

        private IEnumerator TogglePause()
        {
            Time.captureDeltaTime = 0;
            SetKeys(Key.Escape); yield return Frames(2); SetKeys(); yield return Frames(2);
            if (!Pause.IsPaused) Time.captureDeltaTime = 1f / 60;
        }

        private IEnumerator UiClick(Transform root, string name)
        {
            Canvas.ForceUpdateCanvases();
            var button = root.GetComponentsInChildren<Button>(true).Single(b => b.name == name);
            var rect = button.GetComponent<RectTransform>();
            var camera = button.GetComponentInParent<Canvas>().worldCamera;
            var position = RectTransformUtility.WorldToScreenPoint(camera, rect.TransformPoint(rect.rect.center));
            var hits = new System.Collections.Generic.List<RaycastResult>();
            EventSystem.current.RaycastAll(new PointerEventData(EventSystem.current) { position = position }, hits);
            Assert.That(hits.FirstOrDefault().gameObject, Is.EqualTo(button.gameObject));
            InputSystem.QueueStateEvent(mouse, new MouseState { position = position }); yield return Frames(2);
            InputSystem.QueueStateEvent(mouse, new MouseState { position = position }.WithButton(MouseButton.Left)); yield return Frames(2);
            InputSystem.QueueStateEvent(mouse, new MouseState { position = position }); yield return Frames(2);
        }
    }
}
