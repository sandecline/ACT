using System;
using System.Collections.Generic;
using UnityEngine.InputSystem;

namespace UnityARPG.Input
{
    public sealed class BindingSetting
    {
        public string Id { get; }
        public string ActionPath { get; }
        public string Label { get; }
        public int BindingIndex { get; }
        public bool KeyboardOnly { get; }
        public string DefaultPath { get; }
        public string Path { get; internal set; }

        internal BindingSetting(InputAction action, int index, string label, bool keyboardOnly)
        {
            Id = action.bindings[index].id.ToString();
            ActionPath = action.actionMap.name + "/" + action.name;
            Label = label;
            BindingIndex = index;
            KeyboardOnly = keyboardOnly;
            DefaultPath = Path = action.bindings[index].path;
        }
    }

    // 草稿只保存路径，不修改传入资产；取消页面时丢弃草稿即可。
    public sealed class BindingSettingsDraft
    {
        private readonly List<BindingSetting> entries = new();
        internal int Revision { get; set; }
        public IReadOnlyList<BindingSetting> Entries { get; }
        public string LoadError { get; }

        public BindingSettingsDraft(InputActionAsset template)
        {
            if (template == null) throw new ArgumentNullException(nameof(template));
            Add(template, "Gameplay/Move", "向前", true, "Up");
            Add(template, "Gameplay/Move", "向后", true, "Down");
            Add(template, "Gameplay/Move", "向左", true, "Left");
            Add(template, "Gameplay/Move", "向右", true, "Right");
            Add(template, "Gameplay/Sprint", "奔跑");
            Add(template, "Gameplay/LockTarget", "锁定 / 解锁");
            Add(template, "Gameplay/Dodge", "闪避");
            Add(template, "Gameplay/LightAttack", "轻击");
            Add(template, "Gameplay/HeavyAttack", "重击");
            Add(template, "Gameplay/AbilityOne", "法术一（预留）");
            Add(template, "Gameplay/AbilityTwo", "法术二（预留）");
            Add(template, "Gameplay/Heal", "喝药");
            Add(template, "Gameplay/Defense", "防御");
            Entries = entries.AsReadOnly();
            Revision = BindingPreferences.Revision;
            LoadError = BindingPreferences.Read(this);
        }

        private void Add(InputActionAsset template, string path, string label, bool keyboardOnly = false, string part = null)
        {
            var action = template.FindAction(path, true);
            for (var i = 0; i < action.bindings.Count; i++)
            {
                var binding = action.bindings[i];
                if (binding.isComposite || (part == null ? binding.isPartOfComposite :
                    !binding.isPartOfComposite || !string.Equals(binding.name, part, StringComparison.OrdinalIgnoreCase))) continue;
                entries.Add(new BindingSetting(action, i, label, keyboardOnly));
                return;
            }
            throw new InvalidOperationException("找不到可配置绑定：" + path + "/" + part);
        }

        public bool TrySetBinding(int index, string path, out string error)
        {
            if (index < 0 || index >= entries.Count) { error = "找不到该操作。"; return false; }
            var paths = GetPaths();
            paths[index] = path;
            if (!Validate(paths, out error, allowMissing: true)) return false;
            SetPaths(paths);
            return true;
        }

        public void RestoreDefaults()
        {
            foreach (var entry in entries) entry.Path = entry.DefaultPath;
        }

        public bool TrySave(out string error) => BindingPreferences.Save(this, out error);

        internal string[] GetPaths()
        {
            var paths = new string[entries.Count];
            for (var i = 0; i < paths.Length; i++) paths[i] = entries[i].Path;
            return paths;
        }

        internal void SetPaths(string[] paths)
        {
            for (var i = 0; i < paths.Length; i++) entries[i].Path = paths[i];
        }

        // 先核对整个候选集合，再一次写入，拒绝冲突时保留原草稿。
        internal bool Validate(string[] paths, out string error, bool allowMissing = false)
        {
            for (var i = 0; i < paths.Length; i++)
            {
                if (paths[i] == "" && entries[i].ActionPath is "Gameplay/Defense" or "Gameplay/Heal")
                {
                    if (allowMissing) continue;
                    error = "请先为" + entries[i].Label + "设置未占用的按键。";
                    return false;
                }
                if (!BindingPreferences.TryNormalizePath(paths[i], entries[i].KeyboardOnly, out paths[i]))
                { error = entries[i].Label + "请选择有效的单个按键。Esc 保留给菜单，移动仅支持键盘。"; return false; }
                for (var j = 0; j < i; j++)
                    if (string.Equals(paths[i], paths[j], StringComparison.OrdinalIgnoreCase))
                    {
                        error = entries[i].Label + "与“" + entries[j].Label + "”使用了相同按键。";
                        return false;
                    }
            }
            error = null;
            return true;
        }
    }
}
