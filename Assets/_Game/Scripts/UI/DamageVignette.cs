using UnityEngine;
using UnityEngine.UI;

namespace UnityARPG.UI
{
    // 四条渐隐边缘共用一个网格，画面中央和交互区域保持透明。
    internal sealed class DamageVignette : MaskableGraphic
    {
        private float remaining, strength;
        private const float Duration = 0.38f;

        internal static DamageVignette Create(Transform parent)
        {
            var node = new GameObject("DamageVignette", typeof(RectTransform), typeof(CanvasRenderer));
            var rect = (RectTransform)node.transform;
            rect.SetParent(parent, false);
            rect.SetAsFirstSibling();
            rect.anchorMin = rect.offsetMin = rect.offsetMax = Vector2.zero;
            rect.anchorMax = Vector2.one;
            var view = node.AddComponent<DamageVignette>();
            view.raycastTarget = false;
            view.canvasRenderer.SetAlpha(0);
            return view;
        }

        internal void Sample(float previous, float current)
        {
            if (current < previous)
            {
                strength = Mathf.Clamp(0.33f + (previous - current) * 0.024f, 0.36f, 0.83f);
                remaining = Duration;
            }
            else if (remaining <= 0) return;
            else remaining = current > previous ? 0 : Mathf.Max(0, remaining - Time.deltaTime);
            var t = remaining / Duration;
            canvasRenderer.SetAlpha(strength * t * t);
        }

        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            mesh.Clear();
            var rect = rectTransform.rect;
            var inset = Mathf.Min(rect.width, rect.height) * 0.155f;
            for (var i = 0; i < 4; i++)
            {
                var left = i == 0 || i == 3;
                var bottom = i < 2;
                var outer = new Vector2(left ? rect.xMin : rect.xMax, bottom ? rect.yMin : rect.yMax);
                var inner = outer + new Vector2(left ? inset : -inset, bottom ? inset : -inset);
                mesh.AddVert(outer, new Color32(195, 18, 10, 255), Vector2.zero);
                mesh.AddVert(inner, new Color32(135, 4, 0, 0), Vector2.zero);
            }
            for (var i = 0; i < 8; i += 2)
            {
                var next = (i + 2) % 8;
                mesh.AddTriangle(i, i + 1, next);
                mesh.AddTriangle(next, i + 1, next + 1);
            }
        }
    }
}
