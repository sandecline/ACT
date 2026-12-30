using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

namespace UnityARPG.UI
{
    // 沿用场景里的字体、色板和按钮反馈。菜单资源初始化前完成布局，统一注册音效和导航。
    internal static class EncounterMenuWidgets
    {
        internal static T Copy<T>(T template, Transform parent, string name, float x, float y) where T : Component
        {
            var clone = Object.Instantiate(template, parent, false);
            clone.name = name;
            var rect = (RectTransform)clone.transform;
            rect.anchoredPosition = new Vector2(x, -y);
            return clone;
        }

        internal static Button Action(Button template, Transform parent, string name, string label,
            float x, float y, UnityAction onClick)
        {
            var button = Copy(template, parent, name, x, y);
            button.onClick = new Button.ButtonClickedEvent();
            button.onClick.AddListener(onClick);
            Caption(button).text = label;
            return button;
        }

        internal static Text Caption(Button button) => button.GetComponentInChildren<Text>(true);
    }
}
