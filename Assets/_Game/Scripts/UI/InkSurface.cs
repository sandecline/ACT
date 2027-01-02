using UnityEngine;
using UnityEngine.UI;

namespace UnityARPG.UI
{
    // 仅用于无贴图的 Image，保持原始矩形命中区域。边角、渐变和细线共用 UI 默认材质。
    internal sealed class InkSurface : BaseMeshEffect
    {
        public enum Style { Frame, Veil, Row, Tab, Meter, Sheet, Ribbon }
        public Style Shape;
        public float Focus;

        public override void ModifyMesh(VertexHelper mesh)
        {
            if (!IsActive() || mesh.currentVertCount == 0) return;
            mesh.Clear();
            var r = graphic.rectTransform.rect;
            var c = graphic.color;
            Color edge = MenuTheme.Gold;
            var dark = new Color(0.7f, 0.76f, 0.88f);
            var bright = new Color(1.4f, 1.35f, 1.21f);
            void Band(float left, float right, float top, float bottom, Color a, Color b, float slant = 0)
            {
                var index = mesh.currentVertCount;
                mesh.AddVert(new Vector2(left + slant, top), a, Vector2.zero);
                mesh.AddVert(new Vector2(right + slant, top), b, Vector2.zero);
                mesh.AddVert(new Vector2(right - slant, bottom), b, Vector2.zero);
                mesh.AddVert(new Vector2(left - slant, bottom), a, Vector2.zero);
                mesh.AddTriangle(index, index + 1, index + 2);
                mesh.AddTriangle(index + 2, index + 3, index);
            }
            var x = r.xMin;
            var y = r.yMax;
            var end = r.xMax;
            var bottom = r.yMin;
            switch (Shape)
            {
                case Style.Frame:
                    Band(x, end, y, bottom, c * bright, c * dark);
                    Band(x, end, y, y - 2, edge, edge * 0.23f);
                    Band(x, x + 6, y, y - 45, edge, edge);
                    Band(x, end, bottom + 2, bottom, edge * 0.24f, edge * 0.55f);
                    break;
                case Style.Sheet:
                    Band(x, end, y, bottom, c, c * dark);
                    Band(x, end, y, y - 5, edge, edge * 0.2f);
                    break;
                case Style.Veil:
                    Band(x, x + r.width * 0.86f, y, bottom, c, c);
                    Band(x + r.width * 0.86f, end, y, bottom, c, new Color(c.r, c.g, c.b, 0));
                    break;
                case Style.Row:
                case Style.Tab:
                    var tab = Shape == Style.Tab;
                    var tone = Color.Lerp(c, new Color32(71, 77, 67, 244), Focus);
                    var tail = tab ? Color.clear : tone * dark;
                    Band(x + 5, end - 5, y, bottom, tone, tail, 5);
                    Band(x + 9, end, y, y - 2, edge * Focus, Color.clear);
                    Band(x, end - 10, bottom + 2, bottom, edge * (0.19f + 0.6f * Focus), Color.clear);
                    break;
                case Style.Meter:
                    var bevel = Mathf.Min(r.width * 0.5f, r.height * 0.23f);
                    Band(x + bevel, end - bevel, y, bottom, c * dark, c, bevel);
                    Band(x + 2 * bevel, end, y, y - 2, c * bright, Color.Lerp(c, Color.white, 0.45f));
                    break;
                case Style.Ribbon:
                    Band(x + 8, end - 8, y, bottom, c, c * dark, 8);
                    Band(x + 16, end, y, y - 2, edge, edge * 0.2f);
                    break;
            }
        }

        internal static InkSurface Apply(Image target, Style style, Color tint)
        {
            target.color = tint;
            var surface = target.gameObject.AddComponent<InkSurface>();
            surface.Shape = style;
            return surface;
        }
    }
}
