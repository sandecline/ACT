using System;
using System.Linq;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

namespace UnityARPG.UI
{
    // 两种菜单共享输入副本和系统字体的生命周期，不持有跨场景静态对象。
    internal sealed class MenuResources : IDisposable
    {
        private readonly InputSystemUIInputModule module;
        private readonly InputActionAsset actions;
        private readonly InputActionReference[] references;
        private readonly Font body, display;
        private readonly MenuAudioFeedback audio;
        public bool CancelPressed => references[4].action.WasPressedThisFrame();
        public bool ActivationHeld => references[1].action.IsPressed() || references[3].action.IsPressed();

        // 回焦时 UI 动作图尚未启用，直接检查点击、确认和取消绑定的控件。
        public bool ConfirmationHeld => UnityARPG.Input.PlayerInputReader.Held(references[1].action)
            || UnityARPG.Input.PlayerInputReader.Held(references[3].action)
            || UnityARPG.Input.PlayerInputReader.Held(references[4].action);

        public MenuResources(InputSystemUIInputModule module, InputActionAsset source, Transform root, Text[] titles, Func<bool> canUseMenu)
        {
            this.module = module;
            body = LoadFont("Microsoft YaHei", "Microsoft YaHei UI", "SimHei");
            display = LoadFont("SimSun", "Microsoft YaHei");
            foreach (var label in root.GetComponentsInChildren<Text>(true)) label.font = body;
            foreach (var label in titles) label.font = display;
            MenuTheme.Install(root, display);
            module.enabled = false;
            module.UnassignActions();
            actions = UnityEngine.Object.Instantiate(source);
            references = new[] { "Point", "Click", "Navigate", "Submit", "Cancel" }
                .Select(name => InputActionReference.Create(actions.FindAction("UI/" + name, true))).ToArray();
            // PassThrough 默认不读初始值；重载或重新启用 UI 时，静止鼠标也必须提供当前位置。
            references[0].action.wantsInitialStateCheck = true;
            module.actionsAsset = actions;
            module.point = references[0]; module.leftClick = references[1]; module.move = references[2];
            module.submit = references[3]; module.cancel = references[4];
            // 先于行为监听接入，按钮关闭页面或停用输入前播放本次有效操作。
            audio = root.GetComponent<MenuAudioFeedback>();
            if (audio != null) audio.Bind(module, canUseMenu);
        }

        public void PlayBack() { if (audio != null) audio.Play(true); }
        public void StopAudio() { if (audio != null) audio.Stop(); }
        public void SetEnabled(bool enabled) { if (module != null) module.enabled = enabled; }
        internal static Font LoadFont(params string[] names)
        {
            var installed = Font.GetOSInstalledFontNames();
            var name = names.FirstOrDefault(installed.Contains);
            if (name == null) throw new InvalidOperationException("未找到可用中文系统字体，请安装中文字体后重试。");
            return Font.CreateDynamicFontFromOSFont(name, 48);
        }
        public void Dispose()
        {
            if (audio != null) audio.Unbind();
            if (module != null) { module.enabled = false; module.UnassignActions(); }
            foreach (var reference in references) UnityEngine.Object.Destroy(reference);
            UnityEngine.Object.Destroy(actions);
            UnityEngine.Object.Destroy(body);
            UnityEngine.Object.Destroy(display);
        }
    }
}
