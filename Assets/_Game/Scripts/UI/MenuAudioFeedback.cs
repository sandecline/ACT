using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

namespace UnityARPG.UI
{
    // 音源留在菜单根对象，切换子页面不会截断提示；卸载场景时随菜单销毁。
    public sealed class MenuAudioFeedback : MonoBehaviour
    {
        [SerializeField] private AudioSource source;
        [SerializeField] private AudioClip confirmClip, backClip;
        [SerializeField] private Button[] backButtons;
        private InputSystemUIInputModule module;
        private Func<bool> canUseMenu;
        private readonly List<(Button button, UnityAction callback)> subscriptions = new();

        internal void Bind(InputSystemUIInputModule inputModule, Func<bool> allowed)
        {
            Unbind();
            module = inputModule; canUseMenu = allowed;
            source.ignoreListenerPause = true;
            foreach (var button in GetComponentsInChildren<Button>(true))
            {
                var back = Array.IndexOf(backButtons, button) >= 0;
                UnityAction callback = () => {
                    if (button.IsActive() && button.IsInteractable()) Play(back);
                };
                button.onClick.AddListener(callback);
                subscriptions.Add((button, callback));
            }
        }

        internal void Play(bool back)
        {
            if (!isActiveAndEnabled || module == null || !module.isActiveAndEnabled || canUseMenu == null || !canUseMenu()) return;
            var clip = back ? backClip : confirmClip;
            if (source == null || !source.isActiveAndEnabled || clip == null) return;
            // 一个 UI 声道，快速重复操作只重启短提示，避免音量叠加。
            source.clip = clip;
            source.Play();
        }

        internal void Stop() { if (source != null) source.Stop(); }

        internal void Unbind()
        {
            Stop();
            foreach (var pair in subscriptions)
                if (pair.button != null) pair.button.onClick.RemoveListener(pair.callback);
            subscriptions.Clear(); module = null; canUseMenu = null;
        }

        private void OnDisable() => Stop();
        private void OnDestroy() => Unbind();
    }
}
