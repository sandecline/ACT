using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace UnityARPG.UI
{
    // 鼠标悬停与键盘选择分别显示，避免移出鼠标后丢失键盘焦点。
    internal sealed class MenuFocus : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler,
        IPointerDownHandler, IPointerUpHandler, ISelectHandler, IDeselectHandler
    {
        private Button button;
        private InkSurface face;
        private Image mark;
        private Text label;
        private Vector2 initial;
        private bool hovered, selected, held;
        private float amount, intro, delay;

        private void Awake()
        {
            button = GetComponent<Button>();
            face = GetComponent<InkSurface>();
            mark = transform.Find("Accent").GetComponent<Image>();
            label = EncounterMenuWidgets.Caption(button);
            initial = label.rectTransform.anchoredPosition;
            delay = Mathf.Clamp01((-((RectTransform)transform).anchoredPosition.y - 350) / 500) * 0.12f;
        }

        private void OnEnable()
        {
            selected = EventSystem.current && EventSystem.current.currentSelectedGameObject == gameObject;
            hovered = held = false;
            intro = face.Shape == InkSurface.Style.Tab ? 0 : 1;
            Draw(selected ? 1 : 0);
        }

        private void Update()
        {
            float goal = !button.IsInteractable() ? -1 : held ? 1.35f : selected ? 1 : hovered ? 0.76f : 0;
            if (intro >= 1 && goal == amount) return;
            intro = Mathf.Min(1, intro + Time.unscaledDeltaTime / (0.25f + delay));
            Draw(Mathf.MoveTowards(amount, goal, Time.unscaledDeltaTime * 10));
        }

        private void Draw(float value)
        {
            amount = value;
            float t = Mathf.Clamp01(value);
            label.color = value < 0 ? MenuTheme.Muted : Color.Lerp(MenuTheme.Paper, MenuTheme.Gold, t);
            var offset = (1 - intro) * (1 - intro) * 18;
            label.rectTransform.anchoredPosition = initial + Vector2.right * ((value > 1 ? 5 : 11 * t) - offset);
            mark.color = Color.Lerp(new Color32(119, 163, 164, 105), MenuTheme.Gold, t);
            mark.rectTransform.sizeDelta = Vector2.one * (6 + 7 * t);
            face.Focus = t;
            button.image.SetVerticesDirty();
        }

        public void OnPointerEnter(PointerEventData e) => hovered = true;
        public void OnPointerExit(PointerEventData e) => hovered = held = false;
        public void OnPointerDown(PointerEventData e) => held = e.button == PointerEventData.InputButton.Left;
        public void OnPointerUp(PointerEventData e) => held = false;
        public void OnSelect(BaseEventData e) => selected = true;
        public void OnDeselect(BaseEventData e) => selected = held = false;
    }
}
