using System.Collections.Generic;
using UnityEngine.InputSystem;

namespace UnityARPG.Input
{
    // 只将配置转换为提示文字，不读取按键状态或决定动作规则。
    public static class InputBindingLabels
    {
        public static string Describe(InputAction action, bool compactMouse = false)
        {
            if (action == null) return "未绑定";
            var labels = new List<string>();
            for (var i = 0; i < action.bindings.Count; i++)
            {
                var binding = action.bindings[i];
                if (binding.isPartOfComposite || string.IsNullOrEmpty(binding.effectivePath)) continue;
                if (binding.isComposite && !HasCompositePart(action, i)) continue;
                var label = Format(binding.effectivePath, action.GetBindingDisplayString(i), compactMouse);
                if (!string.IsNullOrWhiteSpace(label) && !labels.Contains(label)) labels.Add(label);
            }
            return labels.Count == 0 ? "未绑定" : string.Join(" / ", labels);
        }

        public static string DescribePath(string path) => string.IsNullOrEmpty(path) ? "未绑定" :
            Format(path, InputControlPath.ToHumanReadableString(path, InputControlPath.HumanReadableStringOptions.OmitDevice), false);

        private static string Format(string path, string fallback, bool compactMouse)
        {
            var label = path switch
            {
                "<Mouse>/delta" => "鼠标移动",
                "<Mouse>/leftButton" => compactMouse ? "左键" : "鼠标左键",
                "<Mouse>/rightButton" => compactMouse ? "右键" : "鼠标右键",
                "<Mouse>/middleButton" => compactMouse ? "中键" : "鼠标中键",
                "<Mouse>/forwardButton" => compactMouse ? "侧键前" : "鼠标侧键（前）",
                "<Mouse>/backButton" => compactMouse ? "侧键后" : "鼠标侧键（后）",
                _ => fallback
            };
            return label.Replace("Left Control", "左 Ctrl").Replace("Left Ctrl", "左 Ctrl")
                .Replace("Right Control", "右 Ctrl").Replace("Right Ctrl", "右 Ctrl")
                .Replace("Left Shift", "左 Shift").Replace("Right Shift", "右 Shift").Replace("Escape", "Esc");
        }

        private static bool HasCompositePart(InputAction action, int index)
        {
            for (var i = index + 1; i < action.bindings.Count && action.bindings[i].isPartOfComposite; i++)
                if (!string.IsNullOrEmpty(action.bindings[i].effectivePath)) return true;
            return false;
        }

        public static bool BelongsTo(InputActionAsset asset, object changed)
        {
            if (asset == null) return false;
            return ReferenceEquals(changed, asset) || changed is InputActionMap map && map.asset == asset
                || changed is InputAction action && action.actionMap?.asset == asset;
        }
    }
}
