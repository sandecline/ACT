using UnityEngine;
using UnityEngine.UI;

namespace UnityARPG.UI
{
    // 飘叶单独绘制，风速按真实时间计算，无需逐帧重画远景。
    internal sealed class WindLeaves : MaskableGraphic
    {
        private float started;
        public WindLeaves() => useLegacyMeshGeneration = false;

        protected override void OnEnable()
        {
            base.OnEnable();
            started = Time.unscaledTime;
        }

        private void Update() => SetVerticesDirty();

        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();
            var bounds = rectTransform.rect;
            var t = Time.unscaledTime - started;
            var glint = Mathf.Repeat(t, 7.5f) / 1.3f;
            if (glint < 1) BladeGlint(vh, bounds, glint);
            for (var i = 0; i < 38; i++)
            {
                var phase = i * 11.71f + t;
                var depth = Mathf.Repeat(i * 0.71f, 1);
                var x = Mathf.Repeat(i * 0.438f + t * (0.014f + depth * 0.038f), 1);
                var y = Mathf.Repeat(i * 0.763f + t * (0.021f + depth * 0.033f) + Mathf.Sin(phase) * 0.013f, 1);
                var center = new Vector2(bounds.xMin + bounds.width * x, bounds.yMax - bounds.height * y);
                var axis = new Vector2(8 + 7 * Mathf.Cos(phase * 2), Mathf.Sin(phase * 1.4f) * 9) * (0.25f + depth);
                var side = new Vector2(-axis.y, axis.x) * 0.34f;
                var tint = i % 3 == 0 ? new Color32(255, 202, 119, 220) : new Color32(220, 72, 40, 234);
                tint.a = (byte)(tint.a * Mathf.SmoothStep(0, 1, (x - 0.31f) * 6) * Mathf.Clamp01((1 - x) * 20));
                var v = vh.currentVertCount;
                vh.AddVert(center - axis, tint, Vector2.zero);
                vh.AddVert(center + side, tint, Vector2.zero);
                vh.AddVert(center + axis, tint, Vector2.zero);
                tint.a /= 2;
                vh.AddVert(center - side, tint, Vector2.zero);
                vh.AddTriangle(v, v + 1, v + 2);
                vh.AddTriangle(v, v + 2, v + 3);
            }
        }

        // 沿画面里刀镡至刀尖的斜线掠过一束微光。
        private static void BladeGlint(VertexHelper vh, Rect bounds, float t)
        {
            var center = new Vector2(bounds.xMin + bounds.width * Mathf.Lerp(1219, 978, t) / 1920,
                bounds.yMax - bounds.height * Mathf.Lerp(654, 765, t) / 1080);
            var strength = Mathf.Sin(t * Mathf.PI);
            var white = new Color(1, 1, 0.93f, strength);
            var fade = new Color(1, 0.82f, 0.55f, 0);
            var blade = new Vector2(bounds.width * 241 / 1920, bounds.height * 111 / 1080).normalized;
            var cross = new Vector2(-blade.y, blade.x);
            for (var i = 0; i < 2; i++)
            {
                var axis = (i == 0 ? blade * 94 : cross * 28) * strength;
                var width = (i == 0 ? cross : blade) * 3;
                var start = vh.currentVertCount;
                vh.AddVert(center + axis, fade, Vector2.zero);
                vh.AddVert(center + width, white, Vector2.zero);
                vh.AddVert(center - axis, fade, Vector2.zero);
                vh.AddVert(center - width, white, Vector2.zero);
                vh.AddTriangle(start, start + 1, start + 3);
                vh.AddTriangle(start + 2, start + 3, start + 1);
            }
        }
    }
}
