using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

namespace UnityARPG.Input
{
    public static class BindingPreferences
    {
        private const string DefaultKey = "UnityARPG.Bindings.v1";
        public static string StorageKey { get; private set; } = DefaultKey;
        // 旧 ID 已退役，绝不把玩家自定义的重开键当成治疗。
        private const string LegacyRestartId = "0e2e3b0d-9b78-4d74-be04-d873f514804b";
        public static int Revision { get; private set; }
        public static event Action Changed;

        [Serializable]
        private sealed class SavedBindings
        {
            public int version;
            public SavedBinding[] bindings;
        }

        [Serializable]
        private sealed class SavedBinding
        {
            public string id;
            public string path;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetRuntime()
        {
            Revision = 0;
            Changed = null;
            StorageKey = DefaultKey;
#if DEVELOPMENT_BUILD && !UNITY_EDITOR
            // 两个验证进程共用独立副本的路径。即使中途异常退出也不会改写正式玩家的改键。
            if (Array.IndexOf(Environment.GetCommandLineArgs(), "-unityarpg-validate-config") >= 0)
                StorageKey += ".Probe." + Hash128.Compute(Application.dataPath);
#endif
        }

        // 不缓存磁盘内容，重新创建角色或菜单时同样走完整校验。
        public static void Reload()
        {
            Revision++;
            Changed?.Invoke();
        }

        internal static string Read(BindingSettingsDraft draft)
        {
            if (!PlayerPrefs.HasKey(StorageKey)) return null;
            var json = PlayerPrefs.GetString(StorageKey);
            if (json.Length > 16384) return "按键设置过大，已使用默认值。";
            SavedBindings saved;
            try { saved = JsonUtility.FromJson<SavedBindings>(json); }
            catch (ArgumentException) { return "按键设置无法读取，已使用默认值。"; }
            if (saved == null || saved.version != 1 || saved.bindings == null || saved.bindings.Length > draft.Entries.Count + 1)
                return "按键设置版本或格式不兼容，已使用默认值。";

            var paths = draft.GetPaths();
            var used = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var binding in saved.bindings)
            {
                if (binding == null || !Guid.TryParse(binding.id, out var id) || !used.Add(id.ToString()))
                    return "按键设置存在重复或无效标识，已使用默认值。";
                if (id.ToString() == LegacyRestartId) continue;
                var index = -1;
                for (var i = 0; i < draft.Entries.Count; i++)
                    if (draft.Entries[i].Id == id.ToString()) { index = i; break; }
                if (index < 0) return "按键设置与当前操作不匹配，已使用默认值。";
                if (!TryNormalizePath(binding.path, draft.Entries[index].KeyboardOnly, out paths[index]))
                    return "按键设置包含无效按键，已使用默认值。";
            }

            // 先装入全部旧改键再分配新增动作，兼容防御已改到 R 和两个默认键都被占用的存档。
            var missing = new List<string>();
            for (var i = 0; i < paths.Length; i++)
            {
                var entry = draft.Entries[i];
                if (entry.ActionPath is not ("Gameplay/Defense" or "Gameplay/Heal") || used.Contains(entry.Id)) continue;
                for (var j = 0; j < paths.Length; j++)
                {
                    if (i == j || !string.Equals(paths[i], paths[j], StringComparison.OrdinalIgnoreCase)) continue;
                    paths[i] = "";
                    missing.Add(entry.Label);
                    break;
                }
            }
            if (!draft.Validate(paths, out var error, allowMissing: true))
                return error + " 已使用默认值。";
            draft.SetPaths(paths);
            return missing.Count == 0 ? null : "已保留原操作，请为" + string.Join("和", missing) + "设置新键后应用。";
        }

        internal static bool Save(BindingSettingsDraft draft, out string error)
        {
            if (draft.Revision != Revision) { error = "按键设置已改变，请重新打开设置后再修改。"; return false; }
            var paths = draft.GetPaths();
            if (!draft.Validate(paths, out error)) return false;
            var overrides = new List<SavedBinding>();
            for (var i = 0; i < paths.Length; i++)
                if (!string.Equals(paths[i], draft.Entries[i].DefaultPath, StringComparison.OrdinalIgnoreCase))
                    overrides.Add(new SavedBinding { id = draft.Entries[i].Id, path = paths[i] });

            var existed = PlayerPrefs.HasKey(StorageKey);
            var previous = PlayerPrefs.GetString(StorageKey);
            try
            {
                if (overrides.Count == 0) PlayerPrefs.DeleteKey(StorageKey);
                else PlayerPrefs.SetString(StorageKey, JsonUtility.ToJson(new SavedBindings { version = 1, bindings = overrides.ToArray() }));
                PlayerPrefs.Save();
            }
            catch (PlayerPrefsException)
            {
                if (existed) PlayerPrefs.SetString(StorageKey, previous);
                else PlayerPrefs.DeleteKey(StorageKey);
                error = "按键设置保存失败，请稍后重试。";
                return false;
            }
            draft.SetPaths(paths);
            draft.Revision = ++Revision;
            Changed?.Invoke();
            return true;
        }

        // 调用方必须传入自己持有的运行时副本，保留每个动作原有的启停状态。
        public static string ApplySaved(InputActionAsset runtimeActions)
        {
            var draft = new BindingSettingsDraft(runtimeActions);
            var enabled = new List<InputAction>();
            foreach (var action in runtimeActions) if (action.enabled) enabled.Add(action);
            runtimeActions.Disable();
            try
            {
                foreach (var entry in draft.Entries)
                {
                    var action = runtimeActions.FindAction(entry.ActionPath, true);
                    if (string.Equals(entry.Path, entry.DefaultPath, StringComparison.OrdinalIgnoreCase))
                        action.RemoveBindingOverride(entry.BindingIndex);
                    else action.ApplyBindingOverride(entry.BindingIndex, entry.Path);
                }
            }
            finally { foreach (var action in enabled) action.Enable(); }
            return draft.LoadError;
        }

        internal static bool TryNormalizePath(string path, bool keyboardOnly, out string normalized)
        {
            normalized = null;
            if (string.IsNullOrWhiteSpace(path)) return false;
            // 从布局查询具体键名及别名，不依赖当前连接设备，也拒绝通配符、合成键与设备专属路径。
            if (path.StartsWith("<Keyboard>/", StringComparison.OrdinalIgnoreCase))
            {
                var name = path.Substring("<Keyboard>/".Length);
                foreach (var control in InputSystem.LoadLayout("Keyboard").controls)
                {
                    if (control.layout.ToString() != "Key" || control.name.ToString() == "escape") continue;
                    var matches = string.Equals(control.name.ToString(), name, StringComparison.OrdinalIgnoreCase);
                    foreach (var alias in control.aliases)
                        matches |= string.Equals(alias.ToString(), name, StringComparison.OrdinalIgnoreCase);
                    if (!matches) continue;
                    normalized = "<Keyboard>/" + control.name;
                    return true;
                }
            }
            if (!keyboardOnly)
                foreach (var button in new[] { "leftButton", "rightButton", "middleButton", "forwardButton", "backButton" })
                    if (string.Equals(path, "<Mouse>/" + button, StringComparison.OrdinalIgnoreCase))
                    { normalized = "<Mouse>/" + button; return true; }
            return false;
        }
    }
}
