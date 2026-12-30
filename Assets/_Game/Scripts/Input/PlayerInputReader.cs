using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;

namespace UnityARPG.Input
{
    [DefaultExecutionOrder(-100)]
    [DisallowMultipleComponent]
    public sealed class PlayerInputReader : MonoBehaviour
    {
        [SerializeField] private InputActionAsset actions;

        private InputActionAsset runtimeActions;
        private InputActionMap gameplay;
        private InputAction capture, move, look, sprint, lockTarget, menu, dodge, defense, lightAttack, heavyAttack, abilityOne, abilityTwo;
        private bool hasFocus;
        private bool captured;
        private readonly HashSet<InputAction> waitingForRelease = new();
        private bool ignoreFirstLook;
        private bool consumeLight, consumeHeavy;
        private bool gameplayBlocked;
        private InputAction heal;
        private int savedBindingRevision;

        public Vector2 Move { get; private set; }
        public Vector2 LookDelta { get; private set; }
        public bool SprintHeld { get; private set; }
        public bool LockPressed { get; private set; }
        public bool MenuPressed { get; private set; }
        public bool DodgePressed { get; private set; }
        public bool DefensePressed { get; private set; }
        public bool DefenseHeld { get; private set; }
        public bool LightAttackPressed { get; private set; }
        public bool LightAttackHeld { get; private set; }
        public bool LightAttackReleased { get; private set; }
        public double LightPressedAt { get; private set; }
        public double LightReleasedAt { get; private set; }
        public double HeavyPressedAt { get; private set; }
        public double HeavyReleasedAt { get; private set; }
        public bool HeavyAttackPressed { get; private set; }
        public bool HeavyAttackHeld { get; private set; }
        public bool HeavyAttackReleased { get; private set; }
        public bool AbilityOnePressed { get; private set; }
        public bool AbilityTwoPressed { get; private set; }
        public bool HealPressed { get; private set; }
        public int BindingRevision { get; private set; }
        public string GetBindingLabel(string path, bool compactMouse = false) =>
            InputBindingLabels.Describe((runtimeActions != null ? runtimeActions : actions)?.FindAction(path), compactMouse);
        public bool HasFocus => hasFocus;
        public bool IsMenuPaused { get; private set; }
        public bool IsDeathMenuOpen { get; private set; }
        public bool IsGameplayActive => isActiveAndEnabled && hasFocus && captured && !gameplayBlocked && !IsMenuPaused && !IsDeathMenuOpen;
        public event Action FocusLost;
        public event Action GameplayDeactivated;

        private void Awake()
        {
            if (actions == null)
            {
                Debug.LogError("PlayerInputReader 缺少 Input Actions 资源。", this);
                enabled = false;
                return;
            }

            // 每个角色独立控制输入启停，不修改共享的 Input Actions 资产。
            runtimeActions = Instantiate(actions);
            BindingPreferences.ApplySaved(runtimeActions);
            savedBindingRevision = BindingPreferences.Revision;
            gameplay = runtimeActions.FindActionMap("Gameplay", true);
            capture = runtimeActions.FindAction("Control/Capture", true);
            heal = gameplay.FindAction("Heal", true);
            move = gameplay.FindAction("Move", true);
            look = gameplay.FindAction("Look", true);
            sprint = gameplay.FindAction("Sprint", true);
            lockTarget = gameplay.FindAction("LockTarget", true);
            menu = gameplay.FindAction("Menu", true);
            dodge = gameplay.FindAction("Dodge", true);
            defense = gameplay.FindAction("Defense", true);
            lightAttack = gameplay.FindAction("LightAttack", true);
            heavyAttack = gameplay.FindAction("HeavyAttack", true);
            // 使用动作事件的原始时刻，同一渲染帧内的两次按下也能区分先后。
            lightAttack.performed += RecordAttackPress;
            heavyAttack.performed += RecordAttackPress;
            lightAttack.canceled += RecordAttackRelease;
            heavyAttack.canceled += RecordAttackRelease;
            abilityOne = gameplay.FindAction("AbilityOne", true);
            abilityTwo = gameplay.FindAction("AbilityTwo", true);
        }

        private void OnEnable()
        {
            InputSystem.onActionChange += OnActionChange;
            BindingPreferences.Changed += OnSavedBindingsChanged;
            if (savedBindingRevision != BindingPreferences.Revision) OnSavedBindingsChanged();
            BindingRevision++;
            if (runtimeActions != null)
            {
                hasFocus = Application.isFocused;
                if (hasFocus) capture.Enable();
            }
        }

        private void OnSavedBindingsChanged()
        {
            if (runtimeActions == null) return;
            BindingPreferences.ApplySaved(runtimeActions);
            savedBindingRevision = BindingPreferences.Revision;
            BindingRevision++;
            ClearSnapshot();
            if (captured) RememberHeldControls();
        }

        private void OnActionChange(object changed, InputActionChange change)
        {
            if (change == InputActionChange.BoundControlsChanged && InputBindingLabels.BelongsTo(runtimeActions, changed))
                BindingRevision++;
        }

        private void Start()
        {
            if (hasFocus && runtimeActions != null && !IsMenuPaused && !IsDeathMenuOpen)
                CaptureControl();
        }

        private void Update()
        {
            ClearSnapshot();
            if (!hasFocus || runtimeActions == null || IsMenuPaused)
                return;
            if (IsDeathMenuOpen)
                return;

            if (!captured)
            {
                if (capture.WasPressedThisFrame()) CaptureControl();
                return;
            }

            MenuPressed = Ready(menu) && menu.WasPressedThisFrame();
            if (gameplayBlocked) return;

            if (Ready(move)) Move = Vector2.ClampMagnitude(move.ReadValue<Vector2>(), 1);
            if (!ignoreFirstLook) LookDelta = look.ReadValue<Vector2>();
            ignoreFirstLook = false;
            SprintHeld = Ready(sprint) && sprint.IsPressed();
            LockPressed = Ready(lockTarget) && lockTarget.WasPressedThisFrame();
            DodgePressed = Ready(dodge) && dodge.WasPressedThisFrame();
            if (Ready(defense))
            {
                DefensePressed = defense.WasPressedThisFrame();
                DefenseHeld = defense.IsPressed();
            }
            ReadAttackButtons();
            AbilityOnePressed = Ready(abilityOne) && abilityOne.WasPressedThisFrame();
            AbilityTwoPressed = Ready(abilityTwo) && abilityTwo.WasPressedThisFrame();
            HealPressed = Ready(heal) && heal.WasPressedThisFrame();
        }

        private void RecordAttackPress(InputAction.CallbackContext context)
        {
            if (context.action == lightAttack) LightPressedAt = context.time;
            else HeavyPressedAt = context.time;
        }

        private void RecordAttackRelease(InputAction.CallbackContext context)
        {
            if (context.action == lightAttack) LightReleasedAt = context.time;
            else HeavyReleasedAt = context.time;
        }

        private void ReadAttackButtons()
        {
            var lightDown = lightAttack.WasPressedThisFrame();
            var heavyDown = heavyAttack.WasPressedThisFrame();
            // 同帧先松开旧组合再按下时，保留新请求，旧松开不能释放新蓄力。
            if (Ready(lightAttack) && (!consumeLight || lightDown))
            {
                LightAttackPressed = lightDown;
                LightAttackHeld = lightAttack.IsPressed();
                LightAttackReleased = lightAttack.WasReleasedThisFrame() && !(consumeLight && LightAttackHeld);
            }
            if (Ready(heavyAttack) && (!consumeHeavy || heavyDown))
            {
                HeavyAttackPressed = heavyDown;
                HeavyAttackHeld = heavyAttack.IsPressed();
                HeavyAttackReleased = heavyAttack.WasReleasedThisFrame() && !(consumeHeavy && HeavyAttackHeld);
            }
            if (consumeLight && (lightDown || !lightAttack.IsPressed())) consumeLight = false;
            if (consumeHeavy && (heavyDown || !heavyAttack.IsPressed())) consumeHeavy = false;
        }

        internal void ConsumeAttackChord()
        {
            consumeLight = LightAttackHeld;
            consumeHeavy = HeavyAttackHeld;
            ClearAttackButtons();
        }

        // 动作图刚启用时 IsPressed 不一定反映物理键。按实际绑定检查，包括改键与组合轴的方向键。
        internal static bool Held(InputAction action)
        {
            foreach (var control in action.controls)
                if (control is ButtonControl button && button.isPressed) return true;
            return false;
        }

        private void RememberHeldControls()
        {
            waitingForRelease.Clear();
            foreach (var action in gameplay.actions)
                if (action != look && Held(action)) waitingForRelease.Add(action);
            consumeLight = consumeHeavy = false;
            ignoreFirstLook = true;
        }

        private bool Ready(InputAction action)
        {
            if (waitingForRelease.Count == 0 || !waitingForRelease.Contains(action)) return true;
            // 释放所在帧也消费掉，防止旧右键松开发动突刺。
            if (!Held(action)) waitingForRelease.Remove(action);
            return false;
        }

        private void CaptureControl()
        {
            captured = true;
            ClearSnapshot();
            gameplay.Enable();
            RememberHeldControls();
            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;
        }

        public void SetGameplayBlocked(bool blocked)
        {
            if (gameplayBlocked == blocked)
                return;
            gameplayBlocked = blocked;
            ClearSnapshot();
            if (blocked) GameplayDeactivated?.Invoke();
            else if (captured) RememberHeldControls();
        }

        // 暂停只清理输入，不向动作层发布死亡或禁用时的强制中断。
        public void SetMenuPaused(bool paused, bool captureOnResume = true)
        {
            IsMenuPaused = paused;
            SetOverlayCapture(!paused && captureOnResume);
        }

        // 死亡页只响应菜单输入，禁止重新捕获战斗。
        public void SetDeathMenuOpen(bool open, bool captureOnClose = true)
        {
            IsDeathMenuOpen = open;
            SetOverlayCapture(!open && captureOnClose);
        }

        private void SetOverlayCapture(bool captureControl)
        {
            ReleaseControl();
            if (captureControl && hasFocus && isActiveAndEnabled && !IsMenuPaused && !IsDeathMenuOpen)
                CaptureControl();
        }

        private void OnApplicationFocus(bool focused)
        {
            if (!isActiveAndEnabled || runtimeActions == null || hasFocus == focused) return;
            hasFocus = focused;
            if (focused)
            {
                capture.Enable();
                return;
            }

            capture.Disable();
            // 暂停页同步接管本次失焦。没有菜单的独立测试场景仍沿用中断和点击捕获。
            FocusLost?.Invoke();
            if (!IsMenuPaused && !IsDeathMenuOpen)
            {
                ReleaseControl();
                GameplayDeactivated?.Invoke();
            }
        }

        private void ReleaseControl()
        {
            captured = false;
            gameplay?.Disable();
            ClearSnapshot();
            consumeLight = consumeHeavy = false;
            LightPressedAt = LightReleasedAt = HeavyPressedAt = HeavyReleasedAt = 0;
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
        }

        private void ClearSnapshot()
        {
            Move = Vector2.zero;
            LookDelta = Vector2.zero;
            SprintHeld = LockPressed = MenuPressed = DodgePressed = false;
            DefensePressed = DefenseHeld = false;
            ClearAttackButtons();
            AbilityOnePressed = AbilityTwoPressed = false;
            HealPressed = false;
        }

        private void ClearAttackButtons()
        {
            LightAttackPressed = LightAttackHeld = LightAttackReleased = false;
            HeavyAttackPressed = HeavyAttackHeld = HeavyAttackReleased = false;
        }

        private void OnDisable()
        {
            InputSystem.onActionChange -= OnActionChange;
            BindingPreferences.Changed -= OnSavedBindingsChanged;
            ReleaseControl();
            GameplayDeactivated?.Invoke();
            runtimeActions?.Disable();
        }

        private void OnDestroy()
        {
            if (lightAttack != null)
            {
                lightAttack.performed -= RecordAttackPress;
                lightAttack.canceled -= RecordAttackRelease;
            }
            if (heavyAttack != null)
            {
                heavyAttack.performed -= RecordAttackPress;
                heavyAttack.canceled -= RecordAttackRelease;
            }
            if (runtimeActions != null)
                Destroy(runtimeActions);
        }
    }
}
