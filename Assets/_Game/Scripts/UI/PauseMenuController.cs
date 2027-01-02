using UnityARPG.Core;
using UnityARPG.Combat;
using UnityARPG.Enemy;
using UnityARPG.Input;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

namespace UnityARPG.UI
{
    [DefaultExecutionOrder(-95)]
    public sealed class PauseMenuController : MonoBehaviour
    {
        public const string MainScenePath = "Assets/_Game/Scenes/MainMenu.unity";
        [SerializeField] private PlayerInputReader input;
        [SerializeField] private PlayerAttackController attacks;
        [SerializeField] private CombatSandboxReset reset;
        [SerializeField] private InputActionAsset menuActions;
        [SerializeField] private InputSystemUIInputModule inputModule;
        [SerializeField] private EventSystem eventSystem;
        [SerializeField] private GameObject panel;
        [SerializeField] private Button resumeButton, restartButton, mainButton, quitButton;
        [SerializeField] private Text title, status;
        [SerializeField] private Button settingsButton;
        [SerializeField] private SettingsPanel settings;
        [SerializeField] private ActorHealth health;
        [SerializeField] private GameObject deathPanel;
        [SerializeField] private Button deathRestartButton, deathMainButton, deathQuitButton;
        [SerializeField] private Text deathTitle, deathStatus, deathHint;
        private MenuResources resources;
        private TrainingPanel training;
        private ChallengeResults results;
        private ActorHealth opponent;
        private float previousScale;
        private int openedFrame;
        private bool waitingForFocusRelease;
        private int deathOpenedFrame, deathReadyFrame;
        private bool deathInputReady;
        private CanvasGroup resultFade;
        private double resultAt;
        public bool ResultsRevealed => IsDeathVisible && (!resultFade || resultFade.alpha >= 1);
        public bool IsPaused { get; private set; }
        public bool IsDeathVisible { get; private set; }
        public bool IsTransitioning { get; private set; }
        private Text ActiveStatus => IsDeathVisible ? deathStatus : status;
        private bool CanUseMenu => (IsPaused || IsDeathVisible) && !IsTransitioning && input != null
            && input.isActiveAndEnabled && input.HasFocus && !waitingForFocusRelease && !reset.IsReloading
            && (!IsDeathVisible || (deathInputReady && Time.frameCount >= deathReadyFrame));

        private void Awake()
        {
            if (EncounterSelection.IsChallenge)
            {
                resultFade = deathPanel.AddComponent<CanvasGroup>();
                title.text = "挑战暂停";
                EncounterMenuWidgets.Caption(resumeButton).text = "继续挑战";
                EncounterMenuWidgets.Caption(deathRestartButton).text = "再次挑战";
                results = new ChallengeResults(deathPanel.transform, deathMainButton, deathTitle, deathHint, Retry,
                    () => IsDeathVisible && CanUseMenu);
            }
            else if (!EncounterSelection.Preview)
            {
                training = new TrainingPanel(panel.transform, restartButton, attacks, health,
                    () => IsPaused && CanUseMenu && panel.activeInHierarchy, move => reset.RestartEncounter(move));
            }
            if (settings != null) settings.PrepareDamageOptions();
            resources = new MenuResources(inputModule, menuActions, transform, deathTitle != null ? new[] { title, deathTitle } : new[] { title },
                () => isActiveAndEnabled && CanUseMenu);
            resumeButton.onClick.AddListener(Resume);
            restartButton.onClick.AddListener(() => ChangeScene(MainMenuController.CombatScenePath, true));
            mainButton.onClick.AddListener(() => ChangeScene(MainScenePath, false));
            quitButton.onClick.AddListener(Quit);
            if (settingsButton != null) settingsButton.onClick.AddListener(OpenSettings);
            if (deathPanel != null)
            {
                deathRestartButton.onClick.AddListener(() => ChangeScene(MainMenuController.CombatScenePath, true));
                deathMainButton.onClick.AddListener(() => ChangeScene(MainScenePath, false));
                deathQuitButton.onClick.AddListener(Quit);
                deathHint.text = "选择菜单项后确认";
                if (!resultFade && deathPanel.TryGetComponent<Image>(out var shade))
                {
                    var color = shade.color;
                    color.a = 0.48f;
                    shade.color = color;
                }
                deathPanel.SetActive(false);
            }
            panel.SetActive(false);
            eventSystem.gameObject.SetActive(false);
        }

        private void Start()
        {
            if (results == null) return;
            opponent = attacks.Exchange.Opponent;
            if (opponent != null) opponent.Died += ShowDeath;
        }

        private void LateUpdate()
        {
            if (!IsPaused && !IsDeathVisible && !IsTransitioning) training?.Refill();
        }

        private void Retry(BossDifficulty difficulty)
        {
            if (!IsDeathVisible || !CanUseMenu || SceneTransition.IsLoading) return;
            if (!SceneTransition.TryLoad(MainMenuController.CombatScenePath, out var error))
            {
                ShowLoadFailure(error);
                return;
            }
            EncounterSelection.Choose(difficulty);
            ShowLoading("正在进入首领挑战…");
        }

        private void OnFocusLost()
        {
            if (IsTransitioning || SceneTransition.IsLoading || reset.IsReloading) return;
            if (!IsPaused && !IsDeathVisible)
            {
                Open();
                if (IsPaused) status.text = "窗口已失去焦点，选择继续后恢复战斗。";
            }
            waitingForFocusRelease = true;
            resources.SetEnabled(false);
            resources.StopAudio();
            if (settings != null && settings.IsOpen) settings.Tick(false);
            if (IsDeathVisible) deathInputReady = false;
        }

        private void Update()
        {
            if (IsTransitioning) return;
            if (IsPaused || IsDeathVisible)
            {
                if (input == null || !input.isActiveAndEnabled) { ReleasePause(false); HideDeath(false); return; }
                if (waitingForFocusRelease)
                {
                    if (!input.HasFocus || resources.ConfirmationHeld) return;
                    // 保持菜单输入关闭到释放帧结束，下一帧才接收新的确认。
                    waitingForFocusRelease = false;
                    openedFrame = Time.frameCount;
                    return;
                }
                resources.SetEnabled(input.HasFocus && !(settings != null && settings.BlocksMenuInput));
                if (IsDeathVisible)
                {
                if (!ResultsRevealed)
                {
                    var t = (float)(Time.timeAsDouble - resultAt);
                    resultFade.alpha = Mathf.SmoothStep(0, 1, t / 0.22f);
                    resultFade.blocksRaycasts = ResultsRevealed;
                    // 过场中按住的确认键必须先释放，防止直接重开。
                    deathInputReady = false;
                    deathOpenedFrame = Time.frameCount;
                    return;
                }
                    if (!input.HasFocus) { deathInputReady = false; deathOpenedFrame = Time.frameCount; }
                    // 先消费打开死亡页前按住的确认/鼠标，释放所在帧也不执行按钮。
                    else if (!deathInputReady && Time.frameCount > deathOpenedFrame + 1 && !resources.ActivationHeld)
                    { deathInputReady = true; deathReadyFrame = Time.frameCount + 1; }
                    return;
                }
                if (settings != null && settings.IsOpen)
                {
                    settings.Tick(input.HasFocus);
                    resources.SetEnabled(input.HasFocus && !settings.BlocksMenuInput);
                    if (input.HasFocus && !settings.BlocksMenuInput && resources.CancelPressed)
                    { resources.PlayBack(); settings.CancelOrBack(); }
                    return;
                }
                if (input.HasFocus && Time.frameCount > openedFrame && resources.CancelPressed)
                { resources.PlayBack(); Resume(); }
            }
            else if (input != null && input.MenuPressed) Open();
        }

        private void Open()
        {
            if (health != null && !health.IsAlive) { ShowDeath(); return; }
            previousScale = Time.timeScale;
            openedFrame = Time.frameCount;
            attacks.PrepareForMenuPause();
            input.SetMenuPaused(true);
            IsPaused = true;
            Time.timeScale = 0;
            status.text = "";
            panel.SetActive(true);
            eventSystem.gameObject.SetActive(true);
            resources.SetEnabled(input.HasFocus);
            eventSystem.SetSelectedGameObject(resumeButton.gameObject);
        }

        private void Resume()
        {
            if (!IsPaused || !CanUseMenu) return;
            ReleasePause(true);
        }

        private void ReleasePause(bool capture)
        {
            if (!IsPaused) return;
            resources?.SetEnabled(false);
            panel.SetActive(false);
            eventSystem.gameObject.SetActive(false);
            if (settings != null) settings.gameObject.SetActive(false);
            IsPaused = false;
            waitingForFocusRelease = false;
            Time.timeScale = previousScale;
            if (input != null) input.SetMenuPaused(false, capture);
        }

        private void ChangeScene(string path, bool restart)
        {
            if (!CanUseMenu || SceneTransition.IsLoading) return;
            if (restart)
            {
                if (!reset.isActiveAndEnabled) { ActiveStatus.text = "重新开始暂不可用，请返回主菜单。"; return; }
                reset.RestartEncounter();
                return;
            }
            if (!SceneTransition.TryLoad(path, out var error)) { ShowLoadFailure(error); return; }
            ShowLoading("正在返回主菜单…");
        }

        private void OnReloadStarted() => ShowLoading(EncounterSelection.IsChallenge ? "正在重新挑战…" : "正在重新开始练习…");

        private void ShowLoading(string message)
        {
            attacks?.Exchange?.Statistics?.Finish(aborted: true);
            IsTransitioning = true;
            ReleasePause(false);
            HideDeath(false);
            input.enabled = false;
            resources.SetEnabled(false);
            if (settings != null) settings.gameObject.SetActive(false);
            title.text = "正在加载";
            training?.Hide();
            status.text = message;
            panel.SetActive(true);
            foreach (var button in new[] { resumeButton, restartButton, mainButton, quitButton, settingsButton,
                         deathRestartButton, deathMainButton, deathQuitButton })
                if (button != null) button.interactable = false;
        }

        private void ShowLoadFailure(string message)
        {
            if (!IsPaused && !IsDeathVisible) Open();
            ActiveStatus.text = message;
        }

        private void OpenSettings()
        {
            if (!IsPaused || !CanUseMenu) return;
            panel.SetActive(false);
            settings.Open(() => { panel.SetActive(true); eventSystem.SetSelectedGameObject(settingsButton.gameObject); });
        }

        private void Quit()
        {
            if (!CanUseMenu) return;
            attacks?.Exchange?.Statistics?.Finish(aborted: true);
            ReleasePause(false);
            HideDeath(false);
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }

        private void ShowDeath()
        {
            if (IsDeathVisible || IsTransitioning || deathPanel == null || input == null || !input.isActiveAndEnabled) return;
            ReleasePause(false);
            IsDeathVisible = true;
            attacks?.Exchange?.Statistics?.Finish();
            if (results != null && opponent != null) results.Show(attacks, opponent, health.IsAlive);
            else deathTitle.text = attacks != null && attacks.Exchange != null
                && attacks.Exchange.Outcome == DuelOutcome.MutualDefeat ? "同归于尽" : "你已倒下";
            deathTitle.color = health.IsAlive ? MenuTheme.Gold : new Color32(255, 157, 129, 255);
            deathInputReady = false; deathOpenedFrame = Time.frameCount;
            if (resultFade)
            {
                resultFade.alpha = 0;
                resultFade.blocksRaycasts = false;
                resultAt = Time.timeAsDouble + DefeatMotion.Duration;
            }
            input.SetDeathMenuOpen(true);
            deathStatus.text = "";
            deathPanel.SetActive(true); eventSystem.gameObject.SetActive(true);
            resources.SetEnabled(input.HasFocus);
            eventSystem.SetSelectedGameObject(deathRestartButton.gameObject);
        }

        private void HideDeath(bool capture)
        {
            if (!IsDeathVisible) return;
            resources.SetEnabled(false);
            deathPanel.SetActive(false); eventSystem.gameObject.SetActive(false);
            IsDeathVisible = false; deathInputReady = false;
            waitingForFocusRelease = false;
            if (input != null) input.SetDeathMenuOpen(false, capture);
        }

        private void OnHealthReset() => HideDeath(true);
        private void OnEnable()
        {
            if (input != null) input.FocusLost += OnFocusLost;
            if (reset != null) { reset.ReloadStarted += OnReloadStarted; reset.ReloadFailed += ShowLoadFailure; }
            if (opponent != null) opponent.Died += ShowDeath;
            if (health == null) return;
            health.Died += ShowDeath; health.Reset += OnHealthReset;
            if (!health.IsAlive) ShowDeath();
        }
        private void OnDisable()
        {
            resources?.StopAudio();
            if (input != null) input.FocusLost -= OnFocusLost;
            if (reset != null) { reset.ReloadStarted -= OnReloadStarted; reset.ReloadFailed -= ShowLoadFailure; }
            if (opponent != null) opponent.Died -= ShowDeath;
            if (health != null) { health.Died -= ShowDeath; health.Reset -= OnHealthReset; }
            ReleasePause(false); HideDeath(false);
        }
        private void OnDestroy() => resources?.Dispose();
    }
}
