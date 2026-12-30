using UnityARPG.Combat;
using UnityARPG.Enemy;
using UnityARPG.Core;
using UnityARPG.Input;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

namespace UnityARPG.UI
{
    [DefaultExecutionOrder(-110)]
    public sealed class MainMenuController : MonoBehaviour
    {
        public const string CombatScenePath = "Assets/_Game/Scenes/CombatSandbox.unity";
        [SerializeField] private InputActionAsset menuActions;
        [SerializeField] private InputActionAsset gameplayActions;
        [SerializeField] private InputSystemUIInputModule inputModule;
        [SerializeField] private EventSystem eventSystem;
        [SerializeField] private GameObject mainPanel, helpPanel;
        [SerializeField] private Button startButton, helpButton, quitButton, backButton;
        [SerializeField] private Text bindingsText, statusText;
        private Text chordHelp;
        [SerializeField] private Text[] displayLabels;
        [SerializeField] private Button settingsButton;
        [SerializeField] private SettingsPanel settings;
        private MenuResources resources;
        private ChallengeMenu challenge;
        private bool hasFocus;
        private bool bindingsDirty;
        private InputActionAsset bindingActions;
        private int savedBindingRevision;

        public bool IsLoading { get; private set; }
        public bool HelpVisible => helpPanel.activeSelf;
        public string BindingHelp => bindingsText.text;

        private void Awake()
        {
            GamePreferences.ApplySavedDisplayOnce();
            EncounterSelection.Reset();
            challenge = new ChallengeMenu(mainPanel, helpButton, eventSystem,
                () => hasFocus && !IsLoading && !SceneTransition.IsLoading, mode => StartEncounter(mode));
            if (settings != null) settings.PrepareDamageOptions();
            // UI1 的输入与字体初始化由两种菜单共用，仍在场景卸载时释放。
            resources = new MenuResources(inputModule, menuActions, transform, displayLabels,
                () => isActiveAndEnabled && hasFocus && !IsLoading);
            bindingActions = Instantiate(gameplayActions);
            OnSavedBindingsChanged();
            startButton.onClick.AddListener(StartPractice);
            helpButton.onClick.AddListener(ShowHelp);
            backButton.onClick.AddListener(ShowMain);
            quitButton.onClick.AddListener(QuitGame);
            if (settingsButton != null) settingsButton.onClick.AddListener(OpenSettings);
            chordHelp = CombatHelpLayout.Install(bindingsText);
            RefreshBindingHelp();
            statusText.text = "";
            helpPanel.SetActive(false);
            mainPanel.SetActive(true);
        }

        private void OnEnable()
        {
            InputSystem.onActionChange += OnActionChange;
            BindingPreferences.Changed += OnSavedBindingsChanged;
            if (savedBindingRevision != BindingPreferences.Revision) OnSavedBindingsChanged();
            bindingsDirty = true;
            OnApplicationFocus(Application.isFocused);
        }

        private void OnActionChange(object changed, InputActionChange change)
        {
            if (change == InputActionChange.BoundControlsChanged && InputBindingLabels.BelongsTo(bindingActions, changed))
                bindingsDirty = true;
        }

        private void OnSavedBindingsChanged()
        {
            if (bindingActions == null) return;
            BindingPreferences.ApplySaved(bindingActions);
            savedBindingRevision = BindingPreferences.Revision;
            bindingsDirty = true;
        }

        private void Start()
        {
            eventSystem.SetSelectedGameObject(startButton.gameObject);
        }

        private void Update()
        {
            if (bindingsDirty) { RefreshBindingHelp(); bindingsDirty = false; }
            if (settings != null && settings.IsOpen)
            {
                settings.Tick(hasFocus);
                resources.SetEnabled(hasFocus && !IsLoading && !settings.BlocksMenuInput);
                if (hasFocus && !settings.BlocksMenuInput && resources.CancelPressed)
                { resources.PlayBack(); settings.CancelOrBack(); }
                return;
            }
            resources.SetEnabled(hasFocus && !IsLoading);
            if (hasFocus && !IsLoading && challenge.Visible && resources.CancelPressed)
            { resources.PlayBack(); challenge.Show(false); return; }
            if (hasFocus && !IsLoading && HelpVisible && resources.CancelPressed)
            { resources.PlayBack(); ShowMain(); }
        }

        private void OnApplicationFocus(bool focused)
        {
            hasFocus = focused;
            if (!focused) resources?.StopAudio();
            if (inputModule != null)
                inputModule.enabled = focused && !IsLoading && isActiveAndEnabled && !(settings != null && settings.BlocksMenuInput);
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
        }

        private void ShowHelp()
        {
            if (!hasFocus || IsLoading) return;
            mainPanel.SetActive(false);
            helpPanel.SetActive(true);
            eventSystem.SetSelectedGameObject(backButton.gameObject);
        }

        private void OpenSettings()
        {
            if (!hasFocus || IsLoading) return;
            mainPanel.SetActive(false);
            settings.Open(() => { mainPanel.SetActive(true); eventSystem.SetSelectedGameObject(settingsButton.gameObject); });
        }

        private void ShowMain()
        {
            if (!hasFocus || IsLoading) return;
            helpPanel.SetActive(false);
            mainPanel.SetActive(true);
            eventSystem.SetSelectedGameObject(helpButton.gameObject);
        }

        private void StartPractice() => StartEncounter(null);

        private void StartEncounter(BossDifficulty? difficulty)
        {
            if (!hasFocus || IsLoading || SceneTransition.IsLoading) return;
            if (!SceneTransition.TryLoad(CombatScenePath, out var error))
            {
                statusText.text = error;
                return;
            }
            EncounterSelection.Choose(difficulty);
            challenge.Disable();
            IsLoading = true;
            startButton.interactable = helpButton.interactable = quitButton.interactable = false;
            if (settingsButton != null) settingsButton.interactable = false;
            inputModule.enabled = false;
            statusText.text = difficulty.HasValue ? "正在进入首领挑战…" : "正在进入练习场…";
        }

        private void QuitGame()
        {
            if (!hasFocus || IsLoading) return;
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }

        private void RefreshBindingHelp()
        {
            bindingsText.text = BuildBindingHelp();
            var light = Binding("Gameplay/LightAttack");
            var heavy = Binding("Gameplay/HeavyAttack");
            chordHelp.text = $"组合输入　{light} + {heavy}　　两键同时按下，松开后再出招。\n续势　轻击后及时闪避可保留下一段，在倒计时结束前再点轻击。";
        }

        private string BuildBindingHelp()
        {
            return string.Join("\n", new[] {
                Binding("Gameplay/Move"), Binding("Gameplay/Sprint"), Binding("Gameplay/Look"),
                Binding("Gameplay/LockTarget"), Binding("Gameplay/LightAttack"), Binding("Gameplay/HeavyAttack"),
                Binding("Gameplay/Dodge"), Binding("Gameplay/Heal"),
                Binding("Gameplay/Menu"), Binding("Gameplay/AbilityOne") + " / " + Binding("Gameplay/AbilityTwo"),
                Binding("Gameplay/Defense")
            });
        }

        private string Binding(string path)
        {
            return InputBindingLabels.Describe(bindingActions.FindAction(path));
        }

        private void OnDisable()
        {
            resources?.StopAudio();
            InputSystem.onActionChange -= OnActionChange;
            BindingPreferences.Changed -= OnSavedBindingsChanged;
            if (inputModule != null) inputModule.enabled = false;
        }

        private void OnDestroy()
        {
            resources?.Dispose();
            if (bindingActions != null) Destroy(bindingActions);
        }
    }
}
