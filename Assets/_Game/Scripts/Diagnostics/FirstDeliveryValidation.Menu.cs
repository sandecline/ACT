#if UNITY_EDITOR || DEVELOPMENT_BUILD
using System;
using System.Collections;
using System.IO;
using System.Linq;
using System.Text;
using UnityARPG.Combat;
using UnityARPG.UI;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace UnityARPG.Diagnostics
{
    public sealed partial class FirstDeliveryValidation
    {
        [Serializable]
        private sealed class PreferencesBackup
        {
            public bool existed;
            public string value;
            public float expectedSensitivity;
        }

        private bool validateMenu, restartProbe;
        private PreferencesBackup preferencesBackup;
        private string backupPath;
        private PlayerAttackController Attacks => player.GetComponent<PlayerAttackController>();
        private PauseMenuController Pause => FindFirstObjectByType<PauseMenuController>();
        private SettingsPanel Settings => FindFirstObjectByType<SettingsPanel>();

        private IEnumerator UiFrames(int count = 3)
        {
            for (var i = 0; i < count; i++) yield return null;
        }

        private IEnumerator ResumeAfterFocus()
        {
            input.SendMessage("OnApplicationFocus", true);
            InputSystem.QueueStateEvent(mouse, new MouseState());
            SetKeys();
            yield return UiFrames(4);
            Check(Pause.IsPaused && Time.timeScale == 0 && !input.IsGameplayActive, "回焦后等待手动继续");
            yield return KeyTap(Key.Escape);
            Check(!Pause.IsPaused && input.IsGameplayActive, "通过 Esc 继续战斗");
        }

        private IEnumerator KeyTap(Key key)
        {
            SetKeys(key); yield return UiFrames(2); SetKeys(); yield return UiFrames();
        }

        // 通过真实 UI 输入模块命中按钮，避免直接调用 onClick 绕过输入隔离。
        private IEnumerator UiClick(string name)
        {
            var button = FindObjectsByType<Button>(FindObjectsSortMode.None).Single(b => b.name == name);
            Check(button.interactable, name + " 可操作");
            Canvas.ForceUpdateCanvases();
            var rect = (RectTransform)button.transform;
            var point = RectTransformUtility.WorldToScreenPoint(button.GetComponentInParent<Canvas>().worldCamera,
                rect.TransformPoint(rect.rect.center));
            InputSystem.QueueStateEvent(mouse, new MouseState { position = point }); yield return UiFrames();
            InputSystem.QueueStateEvent(mouse, new MouseState { position = point }.WithButton(MouseButton.Left)); yield return UiFrames(2);
            InputSystem.QueueStateEvent(mouse, new MouseState { position = point }); yield return UiFrames();
        }

        private IEnumerator WaitScene(string name)
        {
            yield return CombatWait(() => SceneManager.GetActiveScene().name == name, "菜单切场至 " + name);
            yield return UiFrames(5);
            Check(FindObjectsByType<EventSystem>(FindObjectsInactive.Include, FindObjectsSortMode.None).Length == 1,
                "切场后只有一个 EventSystem（含战斗中暂时停用的菜单事件系统）");
        }

        private IEnumerator FocusMain()
        {
            FindFirstObjectByType<MainMenuController>().SendMessage("OnApplicationFocus", true);
            yield return UiFrames(5);
        }

        private IEnumerator ValidateMenuStartup()
        {
            evidence.menuRequested = true;
            Check(evidence.scene == "MainMenu", "独立程序从主菜单启动");
            var args = Environment.GetCommandLineArgs();
            var index = Array.IndexOf(args, "-preferencesBackup");
            restartProbe = index >= 0 && index + 1 < args.Length;
            backupPath = restartProbe ? args[index + 1] : Path.Combine(outputDirectory, "PreferencesBackup.json");
            preferencesBackup = restartProbe ? JsonUtility.FromJson<PreferencesBackup>(File.ReadAllText(backupPath, Encoding.UTF8))
                : new PreferencesBackup { existed = PlayerPrefs.HasKey(GamePreferences.StorageKey),
                    value = PlayerPrefs.GetString(GamePreferences.StorageKey, "") };
            if (!restartProbe) SavePreferencesBackup();
            yield return FocusMain();
            if (restartProbe)
            {
                Check(Mathf.Abs(GamePreferences.Current.sensitivity - preferencesBackup.expectedSensitivity) < 0.001f,
                    "第二个独立进程加载上次通过设置菜单保存的灵敏度");
                evidence.settingsRestartValidated = true;
                CaptureImage("RestartedMainMenu.png");
                yield return QuitFromMenu();
                yield break;
            }
            CaptureImage("MainMenu.png");
            yield return UiClick("OpenHelp");
            Check(FindFirstObjectByType<MainMenuController>().HelpVisible, "操作说明显示");
            CaptureImage("Controls.png");
            yield return KeyTap(Key.Escape);
            Check(!FindFirstObjectByType<MainMenuController>().HelpVisible, "Esc 返回主菜单");

            // 临时采用统一窗口作为测量基准，原始持久化值备份至证据目录，第二次运行后恢复。
            var baseline = GamePreferences.Current;
            baseline.sensitivity = 1; baseline.width = 1920; baseline.height = 1080; baseline.fullscreen = false;
            GamePreferences.Preview(baseline);
            yield return new WaitForSecondsRealtime(1);
            yield return UiClick("OpenSettings");
            yield return UiClick("DisplayMode"); yield return UiClick("ApplySettings");
            Check(Settings.AwaitingConfirmation, "全屏预览需要确认");
            yield return new WaitForSecondsRealtime(1);
            Check(Screen.fullScreenMode == FullScreenMode.FullScreenWindow, "Player 实际切换无边框全屏模式");
            CaptureImage("DisplayPreview.png");
            yield return new WaitForSecondsRealtime(15);
            Check(!Settings.AwaitingConfirmation && !GamePreferences.Current.fullscreen, "15 秒未确认恢复窗口设置");
            yield return CombatWait(() => Screen.fullScreenMode == FullScreenMode.Windowed, "Player 实际恢复窗口模式");
            yield return UiClick("Resolution");
            var size = Settings.Draft;
            yield return UiClick("ApplySettings"); yield return UiFrames(10);
            Check(Settings.AwaitingConfirmation && Screen.width == size.width && Screen.height == size.height,
                "窗口分辨率预览实际改变 Player 尺寸");
            yield return UiClick("RevertDisplay");
            yield return KeyTap(Key.Escape);
            yield return CombatWait(() => Screen.width == 1920 && Screen.height == 1080, "测量前恢复 1920×1080 窗口");
            yield return UiClick("StartPractice"); yield return WaitScene("CombatSandbox");
        }

        private IEnumerator ValidateContinuation()
        {
            foreach (var rate in new[] { 30, 60, 120 })
            {
                yield return ReloadEncounter();
                Application.targetFrameRate = rate;
                Enemy.enabled = false;
                Teleport(new Vector3(0, 0, 3.6f));
                yield return new WaitForSecondsRealtime(0.6f);
                yield return MiddleClick();
                yield return AttackClick(MouseButton.Left);
                yield return CombatWait(() => Attacks.CanCancelIntoDodge, "轻击进入合法后摇取消窗口");
                SetKeys(Key.LeftShift); yield return UiFrames(2); SetKeys();
                Check(Dodge.IsDodging && !Attacks.IsAttacking && Attacks.Combo.NextIndex == 1
                    && Attacks.Combo.DodgePreservationUsed, rate + " FPS 后摇取消保留第二轻击");
                var deadline = Attacks.Combo.ExpiresAt;
                // 只在 60 FPS 段记录画面和暂停，不把截图编码时间计为性能样本。
                if (rate == 60)
                {
                    CaptureImage("Continuation.png");
                    yield return KeyTap(Key.Escape);
                    Check(Pause.IsPaused && Time.timeScale == 0, "续势中 Esc 暂停");
                    CaptureImage("Pause.png");
                    yield return UiClick("OpenSettings");
                    CaptureImage("PauseSettings.png");
                    var samePlayer = player;
                    yield return KeyTap(Key.R);
                    Check(samePlayer != null && player == samePlayer && Attacks.Combo.ExpiresAt == deadline,
                        "暂停设置中 R 不重开且续势期限未改变");
                    yield return KeyTap(Key.Escape); yield return UiClick("ResumePractice");
                }
                yield return CombatWait(() => !Dodge.IsDodging, "取消后闪避完成");
                Check(Attacks.Combo.ExpiresAt == deadline && Attacks.Combo.Remaining > 0, "闪避和菜单未延长续势期限");
                // 后撤后重新靠近，单独确认续接招式与实际伤害；位移一致性由原测量覆盖。
                Teleport(new Vector3(0, 0, 3.6f));
                yield return AttackClick(MouseButton.Left);
                Check(Attacks.CurrentAttackIndex == 1 && !Attacks.Combo.DodgePreservationUsed, "重新点击续接第二击并获得下一次保留机会");
                yield return CombatWait(() => !Attacks.IsAttacking, "第二击结束");
                var receiver = Enemy.GetComponent<DamageReceiver>();
                Check(receiver.HitCount == 2 && receiver.TotalDamage == 22, "取消前伤害保留，续接实际伤害为 10+12");
                yield return new WaitForSecondsRealtime(0.5f);
                yield return AttackClick(MouseButton.Left);
                Check(Attacks.CurrentAttackIndex == 0, "过期后回到第一轻击");
                yield return CombatWait(() => Attacks.CanCancelIntoDodge && Dodge.CooldownRemaining <= 0, "再次进入取消窗口");
                SetKeys(Key.LeftShift); yield return UiFrames(2); SetKeys();
                var fixedDeadline = Attacks.Combo.ExpiresAt;
                yield return CombatWait(() => !Dodge.IsDodging && Dodge.CooldownRemaining <= 0, "等待第二次闪避冷却结束");
                SetKeys(Key.LeftShift); yield return UiFrames(2); SetKeys();
                Check(Dodge.IsDodging && Attacks.Combo.ExpiresAt == fixedDeadline, "连续闪避不刷新固定续势期限");
                yield return CombatWait(() => !Dodge.IsDodging, "连续闪避结束");
                Check(Attacks.Combo.NextIndex == 0 && Attacks.Combo.Remaining == 0, "连续闪避期间续势正常到期");
            }
            Application.targetFrameRate = 60;
            yield return ReloadEncounter();
            Enemy.enabled = false;
            yield return AttackClick(MouseButton.Left);
            yield return CombatWait(() => Attacks.CanCancelIntoDodge, "失焦联测取消窗口");
            SetKeys(Key.LeftShift); yield return UiFrames(2); SetKeys();
            Check(Attacks.Combo.DodgePreservationUsed, "失焦前已有续势");
            input.SendMessage("OnApplicationFocus", false);
            Check(Attacks.Combo.DodgePreservationUsed && Dodge.IsDodging, "失焦保留续势与闪避");
            yield return ResumeAfterFocus();
            yield return CombatWait(() => !Dodge.IsDodging, "继续后完成闪避");
            yield return AttackClick(MouseButton.Left);
            Check(Attacks.CurrentAttackIndex == 1, "恢复后新攻击接第二段");
            yield return CombatWait(() => !Attacks.IsAttacking, "恢复第二段结束");
            yield return ReloadEncounter();
            Enemy.enabled = false;
            Teleport(new Vector3(0, 0, 3.6f)); yield return UiFrames();
            yield return MiddleClick();
            Enemy.enabled = true;
            yield return CombatWait(() => Enemy.Phase == AttackPhase.Windup, "续势受击联测敌人前摇");
            yield return AttackClick(MouseButton.Left);
            yield return CombatWait(() => Attacks.CanCancelIntoDodge
                && Enemy.Elapsed >= Enemy.Timing.Windup - 0.2f, "对齐取消与敌人攻击窗口");
            SetKeys(Key.W, Key.LeftShift); yield return UiFrames(2); SetKeys();
            Check(Attacks.Combo.DodgePreservationUsed, "真实受击前成功保留续势");
            yield return CombatWait(() => Enemy.Phase == AttackPhase.Active, "敌人进入生效窗口");
            Check(Dodge.IsInvulnerable && PlayerReceiver.Health.Current == 100, "取消后的无敌窗口实际免伤");
            yield return CombatWait(() => PlayerReceiver.HitCount == 1, "窗口结束后真实敌人命中");
            Check(PlayerReceiver.Health.Current == 90 && HitReaction.IsStunned && !Dodge.IsDodging
                && Attacks.Combo.NextIndex == 0 && Attacks.Combo.Remaining == 0, "真实受击打断闪避并清除续势");
            yield return CombatWait(() => !HitReaction.IsStunned, "受击硬直结束");
            yield return AttackClick(MouseButton.Left);
            Check(Attacks.CurrentAttackIndex == 0, "受击恢复后从首段反击");
            yield return CombatWait(() => !Attacks.IsAttacking, "受击后的反击结束");
            evidence.continuationValidated = true;
        }

        private IEnumerator ValidateMenuFinish()
        {
            yield return ReloadEncounter();
            yield return MiddleClick();
            InputSystem.QueueStateEvent(mouse, new MouseState().WithButton(MouseButton.Right));
            yield return CombatWait(() => Attacks.IsCharging, "HUD 截图前蓄力");
            yield return UiFrames(8); CaptureImage("LockAndCharge.png");
            yield return KeyTap(Key.Escape);
            Check(Pause.IsPaused && !Attacks.IsCharging, "暂停取消蓄力");
            InputSystem.QueueStateEvent(mouse, new MouseState());
            yield return UiClick("ReturnMainMenu"); yield return WaitScene("MainMenu"); yield return FocusMain();
            yield return UiClick("StartPractice"); yield return WaitScene("CombatSandbox");
            BindPlayer(); input.SendMessage("OnApplicationFocus", true); yield return Capture();
            Teleport(new Vector3(0, 0, 3.6f));
            // 使用真实敌人攻击形成死亡页，避免诊断直接扣血代替战斗流程。
            var deadline = Time.realtimeSinceStartupAsDouble + 35;
            while (PlayerReceiver.Health.IsAlive && Time.realtimeSinceStartupAsDouble < deadline) yield return null;
            Check(!PlayerReceiver.Health.IsAlive && Pause.IsDeathVisible && !input.IsGameplayActive, "真实敌人致死显示死亡页");
            CaptureImage("DeathMenu.png");
            yield return KeyTap(Key.Escape);
            Check(Pause.IsDeathVisible, "死亡页 Esc 不恢复战斗");
            input.SendMessage("OnApplicationFocus", false); yield return UiFrames();
            input.SendMessage("OnApplicationFocus", true); yield return UiFrames(5);
            Check(Pause.IsDeathVisible, "死亡页回焦保持页面");
            var old = player;
            yield return UiClick("DeathRestart");
            yield return CombatWait(() => old == null && GameObject.Find("Player") != null, "死亡按钮重新创建玩家");
            BindPlayer(); input.SendMessage("OnApplicationFocus", true); yield return Capture();
            Check(PlayerReceiver.Health.Current == 100 && !Pause.IsDeathVisible, "死亡按钮重开恢复满血");
            yield return KeyTap(Key.Escape); yield return UiClick("ReturnMainMenu");
            yield return WaitScene("MainMenu"); yield return FocusMain();
            yield return UiClick("OpenSettings");
            var slider = FindFirstObjectByType<Slider>();
            var rect = (RectTransform)slider.handleRect.parent;
            var cam = slider.GetComponentInParent<Canvas>().worldCamera;
            var from = RectTransformUtility.WorldToScreenPoint(cam, slider.handleRect.position);
            var to = RectTransformUtility.WorldToScreenPoint(cam, rect.TransformPoint(new Vector3(Mathf.Lerp(rect.rect.xMin, rect.rect.xMax, 0.8f), rect.rect.center.y)));
            InputSystem.QueueStateEvent(mouse, new MouseState { position = from }.WithButton(MouseButton.Left)); yield return UiFrames();
            InputSystem.QueueStateEvent(mouse, new MouseState { position = to }.WithButton(MouseButton.Left)); yield return UiFrames();
            InputSystem.QueueStateEvent(mouse, new MouseState { position = to }); yield return UiFrames();
            Check(Settings.Draft.sensitivity > 2, "Player 滑条拖动改变灵敏度草稿");
            preferencesBackup.expectedSensitivity = Settings.Draft.sensitivity; SavePreferencesBackup();
            yield return UiClick("ApplySettings");
            Check(PlayerPrefs.HasKey(GamePreferences.StorageKey) && Mathf.Abs(GamePreferences.Current.sensitivity - preferencesBackup.expectedSensitivity) < 0.001f,
                "通过菜单保存灵敏度以供下一独立进程验证");
            CaptureImage("SavedSettings.png"); yield return KeyTap(Key.Escape);
            evidence.menuValidated = true;
            yield return QuitFromMenu();
        }

        private IEnumerator QuitFromMenu()
        {
            // 由菜单按钮真正请求退出；退出回调负责保存结论，外层检查进程退出码。
            Application.quitting += MenuQuitCompleted;
            evidence.quitRequested = true;
            yield return UiClick("QuitGame");
            yield return new WaitForSecondsRealtime(3);
            Check(false, "菜单退出请求后进程仍未结束");
        }

        private void MenuQuitCompleted()
        {
            Application.quitting -= MenuQuitCompleted;
            evidence.checks.Add("菜单退出按钮触发 Application.quitting");
            Finish(true, false);
        }

        private void SavePreferencesBackup() => File.WriteAllText(backupPath,
            JsonUtility.ToJson(preferencesBackup, true), new UTF8Encoding(false));

        private void RestoreValidationPreferences(bool restore)
        {
            if (!restore || preferencesBackup == null) return;
            if (preferencesBackup.existed) PlayerPrefs.SetString(GamePreferences.StorageKey, preferencesBackup.value);
            else PlayerPrefs.DeleteKey(GamePreferences.StorageKey);
            PlayerPrefs.Save();
            evidence.checks.Add("恢复诊断前 UnityARPG 设置键，保留其他偏好");
        }
    }
}
#endif
