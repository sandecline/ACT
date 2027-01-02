using UnityEngine;
using UnityEngine.UI;

namespace UnityARPG.UI
{
    // 让标题与横线一起展开；不移动可选控件，也不接管结算页已有的输入门控。
    internal sealed class MenuReveal : MonoBehaviour
    {
        private RectTransform title;
        private RectTransform line;
        private Vector2 origin;
        private float elapsed;
        private CanvasGroup transition;

        internal static void Attach(Text caption, float width)
        {
            var rect = caption.rectTransform;
            var stripe = MenuTheme.Rule(rect, 0, rect.sizeDelta.y - 3, width, MenuTheme.Gold, 3);
            var reveal = caption.gameObject.AddComponent<MenuReveal>();
            reveal.title = rect;
            reveal.origin = rect.anchoredPosition;
            reveal.line = stripe;
            reveal.transition = caption.GetComponentInParent<CanvasGroup>(true);
            reveal.Slide(0);
        }

        private void OnEnable()
        {
            elapsed = 0;
            if (line) Slide(0);
        }

        private void Update()
        {
            if (elapsed >= 0.36f || (transition && transition.alpha <= 0)) return;
            elapsed += Time.unscaledDeltaTime;
            Slide(Mathf.Clamp01(elapsed / 0.36f));
        }

        private void Slide(float t)
        {
            var rest = (1 - t) * (1 - t) * (1 - t);
            title.anchoredPosition = origin + Vector2.left * (rest * 21);
            line.localScale = new Vector3(1 - rest * 0.92f, 1, 1);
        }
    }
}
