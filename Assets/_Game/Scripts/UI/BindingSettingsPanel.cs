using System;
using UnityARPG.Input;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

namespace UnityARPG.UI
{
    public sealed class BindingSettingsPanel : MonoBehaviour
    {
        [SerializeField] private InputActionAsset gameplayActions, menuActions;
        [SerializeField] private InputSystemUIInputModule inputModule;
        [SerializeField] private Button[] bindingButtons;
        [SerializeField] private Text[] bindingLabels;
        [SerializeField] private Button defaults, apply, back;
        [SerializeField] private Text status;
        [SerializeField, Min(1)] private float captureSeconds = 10;
        private BindingSettingsDraft draft;
        private InputAction cancel;
        private InputActionRebindingExtensions.RebindingOperation capture;
        private Action onClosed;
        private bool initialized;
        private int captureIndex, changedFrame;
        private double deadline;
        private enum CaptureState { Idle, WaitingForRelease, Listening, Finishing }
        private CaptureState state;

        public bool IsOpen => gameObject.activeInHierarchy;
        public bool BlocksMenuInput => IsOpen && state != CaptureState.Idle;
        public bool IsListening => state == CaptureState.Listening;
        public BindingSettingsDraft Draft => draft;
        public string Status => status.text;

        public void Open(Action closed)
        {
            draft = new BindingSettingsDraft(gameplayActions);
            if (!initialized)
            {
                ExtendBindingRows();
                for (var i = 0; i < bindingButtons.Length; i++)
                {
                    var index = i;
                    bindingButtons[i].onClick.AddListener(() => BeginCapture(index));
                }
                defaults.onClick.AddListener(() => { draft.RestoreDefaults(); Refresh(); status.text = "默认按键尚未保存，请点击应用。"; });
                apply.onClick.AddListener(Apply);
                back.onClick.AddListener(CancelOrBack);
                initialized = true;
            }
            onClosed = closed;
            state = CaptureState.Idle;
            gameObject.SetActive(true);
            SetControls(true); Refresh();
            status.text = draft.LoadError ?? "选择一项操作，再按下新按键。修改后点击应用。";
            EventSystem.current.SetSelectedGameObject(bindingButtons[0].gameObject);
        }

        // 两个已保存场景共用原有十二行，按草稿补上新增操作，无需覆盖用户的菜单场景。
        private void ExtendBindingRows()
        {
            var previous = bindingButtons.Length;
            transform.Find("Hint").GetComponent<Text>().text = "移动仅支持键盘。Esc 打开菜单，鼠标转向与点击捕获保持固定。";
            for (var i = 0; i < Math.Min(previous, draft.Entries.Count); i++)
                transform.Find("Action" + i).GetComponent<Text>().text = draft.Entries[i].Label;
            if (previous == draft.Entries.Count) return;
            Array.Resize(ref bindingButtons, draft.Entries.Count);
            Array.Resize(ref bindingLabels, draft.Entries.Count);
            for (var i = previous; i < bindingButtons.Length; i++)
            {
                var name = Instantiate(transform.Find("Action0").GetComponent<Text>(), transform);
                name.name = "Action" + i;
                name.text = draft.Entries[i].Label;
                bindingButtons[i] = Instantiate(bindingButtons[0], transform);
                bindingButtons[i].name = "Binding" + i;
                bindingLabels[i] = bindingButtons[i].GetComponentInChildren<Text>(true);
            }
            for (var i = 6; i < bindingButtons.Length; i++)
            {
                var y = -320 - (i - 6) * 70;
                ((RectTransform)transform.Find("Action" + i)).anchoredPosition = new Vector2(1000, y);
                ((RectTransform)bindingButtons[i].transform).anchoredPosition = new Vector2(1300, y);
            }
        }

        private void BeginCapture(int index)
        {
            if (!IsOpen || state != CaptureState.Idle) return;
            captureIndex = index;
            changedFrame = Time.frameCount;
            deadline = Time.realtimeSinceStartupAsDouble + captureSeconds;
            state = CaptureState.WaitingForRelease;
            cancel = menuActions.FindAction("UI/Cancel", true).Clone();
            cancel.Enable();
            // 点击/Enter 只能打开捕获；菜单输入停用到新键松开，避免同一次输入确认其他按钮。
            inputModule.enabled = false;
            SetControls(false);
            status.text = "请先松开按键，再为“" + draft.Entries[index].Label + "”按下新键。Esc 取消。";
        }

        public void Tick(bool hasFocus)
        {
            if (!IsOpen || state == CaptureState.Idle) return;
            if (state != CaptureState.Finishing)
            {
                if (!hasFocus) { FinishCapture("窗口失去焦点，本次改键已取消。"); return; }
                if (cancel.WasPressedThisFrame()) { FinishCapture("已取消本次改键。"); return; }
                if (Time.realtimeSinceStartupAsDouble >= deadline) { FinishCapture("等待按键超时，本次改键已取消。"); return; }
            }
            if (!hasFocus || Time.frameCount <= changedFrame || AnyButtonHeld()) return;
            if (state == CaptureState.WaitingForRelease) StartListening();
            else if (state == CaptureState.Finishing)
            {
                state = CaptureState.Idle;
                SetControls(true);
                EventSystem.current.SetSelectedGameObject(bindingButtons[captureIndex].gameObject);
            }
        }

        private void StartListening()
        {
            state = CaptureState.Listening;
            status.text = "正在等待“" + draft.Entries[captureIndex].Label + "”的新按键… Esc 取消。";
            capture = new InputActionRebindingExtensions.RebindingOperation()
                .WithExpectedControlType<ButtonControl>()
                .WithControlsHavingToMatchPath("<Keyboard>").WithControlsHavingToMatchPath("<Mouse>")
                .WithControlsExcluding("<Keyboard>/anyKey").WithControlsExcluding("<Keyboard>/shift")
                .WithControlsExcluding("<Keyboard>/ctrl").WithControlsExcluding("<Keyboard>/alt")
                .WithCancelingThrough(cancel.bindings[0].effectivePath)
                .WithMatchingEventsBeingSuppressed(false)
                .OnGeneratePath(control => (control.device is Keyboard ? "<Keyboard>/" : "<Mouse>/") + control.name)
                .OnApplyBinding((operation, path) => {
                    status.text = draft.TrySetBinding(captureIndex, path, out var error)
                        ? "已修改草稿，点击应用后生效。" : error;
                    Refresh();
                })
                .OnComplete(operation => FinishCapture(status.text))
                .OnCancel(operation => FinishCapture("已取消本次改键。"));
            capture.Start();
        }

        private void FinishCapture(string message)
        {
            capture?.Dispose(); capture = null;
            cancel?.Dispose(); cancel = null;
            state = CaptureState.Finishing;
            changedFrame = Time.frameCount;
            status.text = message;
        }

        // 同时查看所有键鼠，避免真实设备或模拟设备上仍按住的确认键穿透页面。
        private static bool AnyButtonHeld()
        {
            foreach (var device in InputSystem.devices)
            {
                if (device is Keyboard keyboard)
                {
                    foreach (var key in keyboard.allKeys) if (key.isPressed) return true;
                }
                else if (device is Mouse mouse)
                    foreach (var control in mouse.allControls)
                        if (control is ButtonControl button && button.isPressed) return true;
            }
            return false;
        }

        private void Apply()
        {
            if (BlocksMenuInput) return;
            status.text = draft.TrySave(out var error) ? "按键设置已保存。" : error;
        }

        public void CancelOrBack()
        {
            if (BlocksMenuInput) { FinishCapture("已取消本次改键。"); return; }
            gameObject.SetActive(false);
            var closed = onClosed; onClosed = null; closed?.Invoke();
        }

        private void Refresh()
        {
            for (var i = 0; i < bindingLabels.Length; i++)
                bindingLabels[i].text = InputBindingLabels.DescribePath(draft.Entries[i].Path);
        }

        private void SetControls(bool enabled)
        {
            foreach (var button in bindingButtons) button.interactable = enabled;
            defaults.interactable = apply.interactable = back.interactable = enabled;
        }

        private void OnDisable()
        {
            capture?.Dispose(); capture = null;
            cancel?.Dispose(); cancel = null;
            state = CaptureState.Idle;
            draft = null;
        }
    }
}
