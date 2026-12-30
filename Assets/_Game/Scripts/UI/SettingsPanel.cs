using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace UnityARPG.UI
{
    public sealed class SettingsPanel : MonoBehaviour
    {
        [SerializeField] private Slider sensitivity;
        [SerializeField] private Slider volume;
        [SerializeField] private Button mute, audition;
        [SerializeField] private Text volumeValue, muteValue;
        [SerializeField] private Button displayMode, resolution, defaults, apply, back, confirm, revert;
        [SerializeField] private Text sensitivityValue, modeValue, resolutionValue, status, confirmation;
        [SerializeField] private GameObject confirmationPanel;
        [SerializeField] private Button bindingsButton;
        private Button trainingNumbers, challengeNumbers;
        [SerializeField] private BindingSettingsPanel bindings;
        [SerializeField, Min(1)] private float confirmationSeconds = 15;
        private Action onClosed;
        private GameSettingsData draft, previous;
        private Vector2Int[] sizes;
        private double confirmUntil;
        private bool initialized;
        public bool IsOpen => gameObject.activeSelf;
        public bool AwaitingConfirmation { get; private set; }
        public GameSettingsData Draft => draft;
        public bool BlocksMenuInput => bindings != null && bindings.BlocksMenuInput;

        internal void PrepareDamageOptions()
        {
            if (trainingNumbers != null) return;
            Button Add(string name, float x, UnityEngine.Events.UnityAction change)
            {
                var button = EncounterMenuWidgets.Action(displayMode, transform, name, "", x, 180, change);
                ((RectTransform)button.transform).sizeDelta = new Vector2(350, 80);
                EncounterMenuWidgets.Caption(button).rectTransform.sizeDelta = new Vector2(300, 80);
                button.transform.SetSiblingIndex(confirmationPanel.transform.GetSiblingIndex());
                return button;
            }
            trainingNumbers = Add("TrainingNumbers", 470, () =>
            {
                draft.trainingDamageNumbers = !draft.trainingDamageNumbers;
                RefreshText();
            });
            challengeNumbers = Add("ChallengeNumbers", 860, () =>
            {
                draft.challengeDamageNumbers = !draft.challengeDamageNumbers;
                RefreshText();
            });
        }

        private void Initialize()
        {
            if (initialized) return;
            initialized = true;
            sensitivity.onValueChanged.AddListener(value => { draft.sensitivity = value; RefreshText(); });
            if (volume != null)
            {
                volume.onValueChanged.AddListener(value => { draft.volumePercent = Mathf.RoundToInt(value); PreviewAudio(); });
                mute.onClick.AddListener(() => { draft.muted = !draft.muted; PreviewAudio(); });
                // 试听按钮直接复用 MenuAudioFeedback 的确认音及失焦保护。
            }
            displayMode.onClick.AddListener(() => { draft.fullscreen = !draft.fullscreen; RefreshText(); });
            resolution.onClick.AddListener(() => {
                var index = Array.IndexOf(sizes, new Vector2Int(draft.width, draft.height));
                var size = sizes[(index + 1) % sizes.Length]; draft.width = size.x; draft.height = size.y; RefreshText();
            });
            defaults.onClick.AddListener(() => { draft = GamePreferences.Defaults; GamePreferences.PreviewAudio(draft); Refresh(); status.text = "默认值尚未保存，请点击应用。"; });
            apply.onClick.AddListener(Apply);
            back.onClick.AddListener(CancelOrBack);
            confirm.onClick.AddListener(Confirm);
            revert.onClick.AddListener(Revert);
            if (bindingsButton != null) bindingsButton.onClick.AddListener(OpenBindings);
        }

        public void Open(Action closed)
        {
            Initialize(); onClosed = closed; sizes = GamePreferences.DisplaySizes();
            draft = GamePreferences.Current;
            if (bindings != null) bindings.gameObject.SetActive(false);
            confirmationPanel.SetActive(false); AwaitingConfirmation = false; SetControls(true);
            gameObject.SetActive(true); status.text = ""; Refresh();
            EventSystem.current.SetSelectedGameObject(sensitivity.gameObject);
        }

        public void Tick(bool hasFocus)
        {
            if (bindings != null && bindings.IsOpen) { bindings.Tick(hasFocus); return; }
            if (!IsOpen || !AwaitingConfirmation) return;
            if (!hasFocus || Time.realtimeSinceStartupAsDouble >= confirmUntil) { Revert(); return; }
            confirmation.text = $"保留显示设置？\n{Mathf.CeilToInt((float)(confirmUntil - Time.realtimeSinceStartupAsDouble))} 秒后恢复原设置";
        }

        private void Apply()
        {
            previous = GamePreferences.Current;
            draft = GamePreferences.Normalize(draft);
            if (draft.width == previous.width && draft.height == previous.height && draft.fullscreen == previous.fullscreen)
            { GamePreferences.Commit(draft); status.text = "设置已保存。"; return; }
            GamePreferences.Preview(draft);
            AwaitingConfirmation = true; confirmUntil = Time.realtimeSinceStartupAsDouble + confirmationSeconds;
            SetControls(false); confirmationPanel.SetActive(true);
            Tick(true); EventSystem.current.SetSelectedGameObject(confirm.gameObject);
        }

        private void Confirm()
        {
            if (!AwaitingConfirmation) return;
            GamePreferences.Commit(draft); FinishConfirmation(); status.text = "设置已保存。";
        }

        private void Revert()
        {
            if (!AwaitingConfirmation) return;
            GamePreferences.Preview(previous); draft = previous; FinishConfirmation(); Refresh();
            status.text = "已恢复原设置。";
        }

        private void FinishConfirmation()
        {
            AwaitingConfirmation = false; confirmationPanel.SetActive(false); SetControls(true);
            if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(apply.gameObject);
        }

        public void CancelOrBack()
        {
            if (bindings != null && bindings.IsOpen) { bindings.CancelOrBack(); return; }
            if (AwaitingConfirmation) { Revert(); return; }
            gameObject.SetActive(false); var closed = onClosed; onClosed = null; closed?.Invoke();
        }

        private void OpenBindings()
        {
            if (AwaitingConfirmation || bindings == null) return;
            SetControls(false);
            bindings.Open(() => { SetControls(true); EventSystem.current.SetSelectedGameObject(bindingsButton.gameObject); });
        }

        private void PreviewAudio()
        {
            GamePreferences.PreviewAudio(draft);
            RefreshText();
        }

        private void Refresh()
        {
            sensitivity.SetValueWithoutNotify(draft.sensitivity);
            if (volume != null) volume.SetValueWithoutNotify(draft.volumePercent);
            RefreshText();
        }
        private void RefreshText()
        {
            if (trainingNumbers != null)
            {
                EncounterMenuWidgets.Caption(trainingNumbers).text = draft.trainingDamageNumbers ? "训练伤害数字    开" : "训练伤害数字    关";
                EncounterMenuWidgets.Caption(challengeNumbers).text = draft.challengeDamageNumbers ? "挑战伤害数字    开" : "挑战伤害数字    关";
            }
            sensitivityValue.text = $"{draft.sensitivity:0.00} 倍";
            if (volume != null)
            {
                volumeValue.text = $"{draft.volumePercent}%";
                muteValue.text = draft.muted ? "静音：开" : "静音：关";
            }
            modeValue.text = draft.fullscreen ? "无边框全屏" : "窗口模式";
            resolutionValue.text = $"{draft.width} × {draft.height}   ›";
        }
        private void SetControls(bool active)
        {
            sensitivity.interactable = active;
            if (volume != null) volume.interactable = mute.interactable = audition.interactable = active;
            if (bindingsButton != null) bindingsButton.interactable = active;
            if (trainingNumbers != null) trainingNumbers.interactable = challengeNumbers.interactable = active;
            foreach (var button in new[] { displayMode, resolution, defaults, apply, back }) button.interactable = active;
        }
        private void OnDisable()
        {
            // 场景卸载也必须回滚未确认的显示预览，不写入本机偏好。
            if (AwaitingConfirmation) { GamePreferences.Preview(previous); AwaitingConfirmation = false; }
            else if (initialized) GamePreferences.PreviewAudio(GamePreferences.Current);
            if (bindings != null) bindings.gameObject.SetActive(false);
        }
    }
}
