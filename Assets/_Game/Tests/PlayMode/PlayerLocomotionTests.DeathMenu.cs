using System.Collections;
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
        private IEnumerator KillForDeathMenu()
        {
            Assert.That(player.GetComponent<DamageReceiver>().TryReceiveDamage(100), Is.True);
            yield return Frames(5);
            Assert.That(Pause.IsDeathVisible, Is.True);
        }

        private IEnumerator AwaitDeathMenuReload(Transform oldPlayer)
        {
            for (var i = 0; i < 180 && oldPlayer != null; i++) yield return null;
            Assert.That(oldPlayer == null, Is.True, "应卸载旧战斗场景。");
            player = GameObject.Find("Player").transform;
            reader = player.GetComponent<PlayerInputReader>(); motor = player.GetComponent<PlayerMotor>();
            controller = player.GetComponent<CharacterController>();
            Target("TargetCenter").GetComponent<EnemyAttackController>().enabled = false;
            yield return Frames(3);
            AssertRestoredEncounter();
            Assert.That(Pause.IsDeathVisible || Pause.IsPaused, Is.False);
            Assert.That(reader.IsDeathMenuOpen || reader.IsMenuPaused, Is.False);
            Assert.That(Object.FindObjectsByType<EventSystem>(FindObjectsSortMode.None).Length, Is.Zero);
            Assert.That(Object.FindObjectsByType<CombatHudController>(FindObjectsSortMode.None).Length, Is.EqualTo(1));
            reader.SendMessage("OnApplicationFocus", true); yield return Capture();
        }

        [UnityTest]
        public IEnumerator DeathMenuRealEnemyKillReleasesCursorAndEscCannotResume()
        {
            // 只准备剩余生命；最后一击由场景中的敌人实际前摇和伤害窗口完成。
            player.GetComponent<DamageReceiver>().TryReceiveDamage(90);
            Teleport(new Vector3(0, 0, 3.6f));
            Target("TargetCenter").GetComponent<EnemyAttackController>().enabled = true;
            for (var i = 0; i < 240 && player.GetComponent<ActorHealth>().IsAlive; i++) yield return null;
            yield return Frames(5);
            Assert.That(player.GetComponent<ActorHealth>().IsAlive, Is.False);
            Assert.That(Pause.IsDeathVisible && reader.IsDeathMenuOpen, Is.True);
            Assert.That(Pause.IsPaused, Is.False); Assert.That(Time.timeScale, Is.EqualTo(1));
            Assert.That(Cursor.lockState, Is.EqualTo(CursorLockMode.None)); Assert.That(Cursor.visible, Is.True);
            Assert.That(Hud.GetComponent<CanvasGroup>().alpha, Is.Zero);
            var stopped = player.position;
            SetKeys(Key.Escape, Key.W, Key.LeftShift);
            InputSystem.QueueStateEvent(mouse, new MouseState().WithButton(MouseButton.Right)); yield return Frames(3);
            SetKeys(); InputSystem.QueueStateEvent(mouse, new MouseState()); yield return Frames(3);
            Assert.That(Pause.IsDeathVisible, Is.True); Assert.That(reader.IsGameplayActive, Is.False);
            Assert.That(Attack.IsAttacking, Is.False); Assert.That(Attack.Combo.NextIndex, Is.Zero);
            Assert.That(Vector3.Distance(stopped, player.position), Is.LessThan(0.001f));
            UiEvidenceCapture.Save("DeathMenu-UI5-Editor-2026-11-17/DeathMenu.png"); yield return Frames(2);
        }

        [UnityTest]
        public IEnumerator DeathMenuMouseRestartWorksAfterConsecutiveDeaths()
        {
            for (var cycle = 0; cycle < 2; cycle++)
            {
                yield return KillForDeathMenu(); var oldPlayer = player;
                yield return UiClick(Pause.transform, "DeathRestart"); yield return AwaitDeathMenuReload(oldPlayer);
                Assert.That(reader.IsGameplayActive, Is.True);
                Assert.That(Attack.IsAttacking, Is.False);
                Assert.That(Object.FindObjectsByType<PauseMenuController>(FindObjectsSortMode.None).Length, Is.EqualTo(1));
            }
        }

        [UnityTest]
        public IEnumerator DeathMenuHealAndSubmitSameFrameReloadOnlyOnce()
        {
            yield return KillForDeathMenu(); var oldPlayer = player;
            SetKeys(Key.R, Key.Enter); yield return AwaitDeathMenuReload(oldPlayer);
            var restored = player; yield return Frames(30);
            Assert.That(restored != null && player == restored, Is.True);
            Assert.That(Attack.IsAttacking, Is.False);
            SetKeys();
        }

        [UnityTest]
        public IEnumerator DeathMenuReturnMainAndStartRestoresCombat()
        {
            yield return KillForDeathMenu();
            yield return UiClick(Pause.transform, "DeathReturnMain");
            for (var i = 0; i < 180 && SceneManager.GetActiveScene().path != PauseMenuController.MainScenePath; i++) yield return null;
            Assert.That(SceneManager.GetActiveScene().path, Is.EqualTo(PauseMenuController.MainScenePath));
            Assert.That(Time.timeScale, Is.EqualTo(1));
            Assert.That(Object.FindObjectsByType<PauseMenuController>(FindObjectsSortMode.None).Length, Is.Zero);
            var main = Object.FindFirstObjectByType<MainMenuController>();
            main.SendMessage("OnApplicationFocus", true); yield return Frames(3);
            yield return UiClick(main.transform, "StartPractice");
            for (var i = 0; i < 180 && SceneManager.GetActiveScene().path != MainMenuController.CombatScenePath; i++) yield return null;
            Assert.That(SceneManager.GetActiveScene().path, Is.EqualTo(MainMenuController.CombatScenePath));
            var restored = GameObject.Find("Player"); yield return Frames(3);
            Assert.That(restored.GetComponent<ActorHealth>().Current, Is.EqualTo(100));
            Assert.That(restored.GetComponent<PlayerAttackController>().IsAttacking, Is.False);
            Assert.That(Pause.IsDeathVisible || Pause.IsPaused, Is.False);
        }

        [UnityTest]
        public IEnumerator DeathMenuFocusLossBlocksInputAndReturnKeepsPage()
        {
            yield return KillForDeathMenu(); var oldPlayer = player;
            reader.SendMessage("OnApplicationFocus", false); yield return Frames(2);
            SetKeys(Key.R); yield return UiClick(Pause.transform, "DeathRestart"); yield return Frames(3);
            Assert.That(oldPlayer != null, Is.True); Assert.That(Pause.IsDeathVisible, Is.True);
            SetKeys(); reader.SendMessage("OnApplicationFocus", true); yield return Frames(5);
            Assert.That(Pause.IsDeathVisible, Is.True); Assert.That(reader.IsGameplayActive, Is.False);
            Assert.That(Cursor.lockState, Is.EqualTo(CursorLockMode.None));
            yield return UiClick(Pause.transform, "DeathRestart"); yield return AwaitDeathMenuReload(oldPlayer);
        }

        [UnityTest]
        public IEnumerator DeathMenuSupersedesPausedDisplayPreviewAndRestoresClock()
        {
            using var prefs = new PreferenceScope();
            var original = GamePreferences.Current;
            Time.timeScale = 0.5f; yield return OpenPauseSettings();
            yield return UiClick(Settings.transform, "DisplayMode"); yield return UiClick(Settings.transform, "ApplySettings");
            Assert.That(Settings.AwaitingConfirmation, Is.True);
            yield return KillForDeathMenu();
            Assert.That(Pause.IsPaused || reader.IsMenuPaused, Is.False);
            Assert.That(Settings.IsOpen || Settings.AwaitingConfirmation, Is.False);
            Assert.That(GamePreferences.Current, Is.EqualTo(original));
            Assert.That(Time.timeScale, Is.EqualTo(0.5f));
            Assert.That(Object.FindObjectsByType<EventSystem>(FindObjectsSortMode.None).Length, Is.EqualTo(1));
        }

        [UnityTest]
        public IEnumerator DeathMenuConsumesHeldClickAndSubmitBeforeNewActivation()
        {
            var button = Pause.GetComponentsInChildren<Button>(true).Single(b => b.name == "DeathRestart");
            Canvas.ForceUpdateCanvases();
            var rect = button.GetComponent<RectTransform>();
            var position = RectTransformUtility.WorldToScreenPoint(button.GetComponentInParent<Canvas>().worldCamera, rect.TransformPoint(rect.rect.center));
            SetKeys(Key.Enter);
            InputSystem.QueueStateEvent(mouse, new MouseState { position = position }.WithButton(MouseButton.Left)); yield return Frames(2);
            var oldPlayer = player; yield return KillForDeathMenu();
            Assert.That(oldPlayer != null, Is.True);
            SetKeys(); InputSystem.QueueStateEvent(mouse, new MouseState { position = position }); yield return Frames(5);
            Assert.That(oldPlayer != null && Pause.IsDeathVisible, Is.True, "释放死亡前的旧输入不能触发重开。");
            SetKeys(Key.Enter); yield return AwaitDeathMenuReload(oldPlayer); SetKeys();
        }

        [UnityTest]
        public IEnumerator DeathMenuHealthResetRestoresControlWithoutReplayingCharge()
        {
            yield return HoldHeavy(); yield return KillForDeathMenu();
            player.GetComponent<ActorHealth>().ResetForEncounter(); yield return Frames(3);
            Assert.That(Pause.IsDeathVisible || reader.IsDeathMenuOpen, Is.False);
            Assert.That(reader.IsGameplayActive, Is.True);
            Assert.That(Attack.IsAttacking, Is.False);
            yield return ReleaseHeavy(); yield return Frames(3);
            Assert.That(Attack.IsAttacking, Is.False);
            Assert.That(Hud.GetComponent<CanvasGroup>().alpha, Is.EqualTo(1));
            Assert.That(Object.FindObjectsByType<EventSystem>(FindObjectsSortMode.None).Length, Is.Zero);
        }

        [UnityTest]
        public IEnumerator DeathMenuOwnerDisableAndEnableRestoresOnePage()
        {
            yield return KillForDeathMenu(); var menu = Pause;
            menu.enabled = false; yield return Frames(2);
            Assert.That(reader.IsDeathMenuOpen || reader.IsMenuPaused, Is.False);
            Assert.That(Time.timeScale, Is.EqualTo(1));
            Assert.That(Object.FindObjectsByType<EventSystem>(FindObjectsSortMode.None).Length, Is.Zero);
            menu.enabled = true; yield return Frames(5);
            Assert.That(menu.IsDeathVisible, Is.True);
            Assert.That(Object.FindObjectsByType<EventSystem>(FindObjectsSortMode.None).Length, Is.EqualTo(1));
            var oldPlayer = player;
            yield return UiClick(menu.transform, "DeathRestart"); yield return AwaitDeathMenuReload(oldPlayer);
        }
    }
}
