using UnityEngine;
using UnityEngine.UI;

namespace UnityARPG.UI
{
    // 山水与人物只在画布尺寸变化时重建。图形统一使用 1920 × 1080 左上角坐标。
    internal sealed class MoonlitPass : MaskableGraphic
    {
        public MoonlitPass() => useLegacyMeshGeneration = false;
        private VertexHelper mesh;
        private Rect area;
        private System.Random random;
        private static readonly Color32 Ink = new(9, 20, 30, 255);
        private static readonly Color32 Edge = new(239, 206, 146, 255);

        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();
            mesh = vh;
            area = rectTransform.rect;
            random = new System.Random(3157);
            var horizon = new Color32(231, 180, 121, 255);
            var sky = new Color32(79, 127, 138, 255);
            Band(0, 0, 1920, 465, new Color32(12, 32, 52, 255), sky);
            Band(0, 465, 1920, 720, sky, horizon);
            Band(0, 720, 1920, 1080, horizon, Ink);
            for (var i = 0; i < 125; i++)
            {
                var x = Range(390, 1918);
                var y = Range(0, 445);
                var r = Range(0.7f, 2.7f);
                Tri(new Color32(255, 231, 198, (byte)Range(62, 205)), x - r, y, x, y - r, x + r, y + r);
            }

            Moon();
            CloudBank(310, 105);
            CloudBank(520, 170);
            Ridge(533, 112, new Color32(72, 101, 121, 190), new Color32(244, 193, 140, 225));
            Ridge(582, 107, new Color32(49, 83, 99, 255), new Color32(203, 179, 150, 255));
            Temple(977, 526);
            Ridge(664, 80, new Color32(29, 58, 73, 255), new Color32(136, 158, 152, 255));
            Lake();
            Swordsman();
            Cliff();
            // 暗部逐渐融入远山，给左侧菜单保留稳定的文字对比度。
            var shade = new Color32(6, 16, 27, 249);
            var middle = new Color32(7, 18, 29, 243);
            Wash(0, 460, shade, middle);
            Wash(460, 985, middle, new Color32(8, 21, 32, 0));
            mesh = null;
            random = null;
        }

        private void Moon()
        {
            const float x = 1372, y = 366;
            var paper = new Color32(255, 235, 191, 255);
            var rim = new Color32(250, 192, 124, 255);
            for (var i = 0; i < 144; i++)
            {
                var a = i * Mathf.PI / 72;
                var b = (i + 1) * Mathf.PI / 72;
                var u = new Vector2(Mathf.Cos(a), Mathf.Sin(a));
                var v = new Vector2(Mathf.Cos(b), Mathf.Sin(b));
                var center = new Vector2(x, y);
                void Ring(float inner, float outer, Color32 from, Color32 to) =>
                    Quad(center + u * inner, center + v * inner, center + v * outer, center + u * outer, from, from, to, to);
                Ring(235, 297, new Color32(255, 226, 165, 94), new Color32(255, 220, 150, 32));
                Ring(297, 410, new Color32(255, 220, 150, 32), new Color32(255, 222, 147, 0));
                Ring(0, 236, paper, Color.Lerp(paper, rim, (u.y + 1) * 0.48f));
                if (i < 32 || i > 41 && i < 77 || i > 96)
                    Ring(251, 252.6f, Edge, Edge);
            }
            for (var i = 0; i < 9; i++)
            {
                var bx = 1010 + 32 * i;
                var by = 333 - 40 * Mathf.Sin(i * 0.35f) + Range(-32, 24);
                var w = Range(6, 18);
                Tri(Ink, bx, by, bx - w, by - 0.45f * w, bx - w * 0.25f, by - 0.4f * w);
                Tri(Ink, bx, by, bx + w * 0.9f, by - 0.85f * w, bx + w * 0.2f, by - 0.44f * w);
            }
        }

        private void CloudBank(float y, float depth)
        {
            for (var i = 0; i < 42; i++)
            {
                var x = Range(200, 2110);
                var top = y + Range(-depth, depth);
                var length = Range(130, 580);
                Tri(new Color32(208, 222, 211, (byte)Range(8, 40)),
                    x, top, x - length, top + Range(3, 19), x - length * 0.62f, top - Range(1, 6));
            }
        }

        private void Ridge(float level, float depth, Color32 peak, Color32 baseColor)
        {
            var seed = Range(2, 100);
            float Height(float x) => level - depth * (0.35f * Mathf.Sin(x * 0.017f + seed)
                + 1.8f * (Mathf.PerlinNoise(x / 172, seed) - 0.4f)
                + 0.32f * Mathf.PerlinNoise(x / 25, seed)) + Range(-4, 4)
                + (level < 600 ? 74 * Mathf.Clamp01(1 - Mathf.Abs(980 - x) / 170) : 0);
            var last = Height(0);
            for (var x = 6; x <= 1920; x += 6)
            {
                var next = Height(x);
                Quad(new(x - 6, last), new(x, next), new(x, 738), new(x - 6, 738), peak, peak, baseColor, baseColor);
                if (level > 600 && next < 677) Pine(x, next + 5, Range(10, 38), peak);
                last = next;
            }
        }

        private void Temple(float x, float y)
        {
            var slate = new Color32(45, 74, 86, 255);
            var haze = new Color32(129, 152, 147, 255);
            Quad(new(x - 52, y - 4), new(x + 56, y - 9), new(x + 234, 720), new(x - 252, 720),
                slate, slate, haze, haze);
            for (var i = 0; i < 46; i++)
            {
                var dx = Range(-140, 142);
                Pine(x + dx, y + Mathf.Abs(dx) * 0.74f + 5, Range(28, 80), slate);
            }
            Tri(slate, x - 4, y - 96, x + 4, y - 96, x, y - 164);
            for (var i = 0; i < 4; i++)
            {
                var w = 35 + 9 * i;
                var top = y - 124 + i * 30;
                Band(x - w * 0.53f, top + 16, x + w * 0.53f, top + 41, slate, slate);
                for (var j = -1; j < 2; j++)
                    Band(x + j * 12 - 2, top + 24, x + j * 12 + 2, top + 31, Edge, Edge);
                Tri(slate, x - w, top + 22, x, top - 6, x + w, top + 22);
                foreach (var dir in new[] { -1, 1 })
                    Tri(slate, x, top + 15, x + dir * w, top + 23, x + dir * w * 1.18f, top + 12);
            }
        }

        private void Lake()
        {
            Band(0, 718, 1920, 1080, new Color32(133, 161, 157, 255), new Color32(18, 44, 59, 255));
            for (var i = 0; i < 320; i++)
            {
                var y = Range(718, 1030);
                var x = Range(325, 1890);
                var shine = Mathf.Abs(x - 1420) < 116 + Range(-58, 80);
                var color = shine ? new Color32(255, 209, 138, 177) : new Color32(210, 231, 214, 63);
                Tri(color, x, y, x - Range(40, 260), y + Range(-1, 2), x - 40, y + Range(1, 6));
            }
            Tri(Ink, 0, 524, 1096, 802, 0, 824);
            for (var x = 250; x < 948; x += 11)
                Pine(x, 530 + 0.25f * x, Range(26, 118), Ink);
        }

        private void Pine(float x, float y, float h, Color32 color)
        {
            for (var i = 0; i < 3; i++)
            {
                var baseY = y - h * i * 0.23f;
                var w = h * (0.18f - i * 0.034f);
                Tri(color, x - w, baseY, x, baseY - h * 0.6f, x + w, baseY - 3);
            }
        }

        private void Swordsman()
        {
            var silk = new Color32(26, 45, 54, 255);
            var fold = new Color32(44, 64, 70, 255);
            var red = new Color32(187, 55, 39, 255);
            // 斗笠、侧脸和束发
            Tri(Ink, 1322, 424, 1408, 414, 1361, 508);
            Tri(Ink, 1328, 432, 1320, 461, 1362, 470);
            Tri(Ink, 1362, 416, 1420, 410, 1401, 495);
            Tri(Ink, 1382, 437, 1453, 464, 1424, 448);
            Tri(Ink, 1270, 439, 1372, 375, 1477, 415);
            Tri(silk, 1270, 439, 1372, 375, 1342, 430);
            Tri(fold, 1270, 439, 1372, 375, 1297, 426);
            Tri(Ink, 1270, 439, 1477, 415, 1398, 439);
            Tri(Edge, 1269, 439, 1337, 428, 1394, 425);
            // 两腿分立，外袍顺风向后掀起
            Tri(Ink, 1331, 642, 1395, 664, 1290, 874);
            Tri(Ink, 1312, 771, 1334, 817, 1256, 854);
            Tri(Ink, 1400, 688, 1471, 723, 1508, 868);
            Tri(Ink, 1459, 807, 1500, 804, 1529, 844);
            Tri(Ink, 1351, 575, 1235, 786, 1535, 753);
            Tri(silk, 1351, 575, 1223, 766, 1281, 750);
            Tri(Ink, 1399, 565, 1281, 757, 1552, 789);
            Tri(silk, 1385, 582, 1339, 804, 1417, 779);
            Tri(fold, 1351, 610, 1275, 772, 1310, 722);
            Tri(silk, 1413, 599, 1535, 774, 1609, 720);
            Tri(Ink, 1390, 556, 1457, 751, 1614, 737);
            Tri(Ink, 1393, 536, 1470, 700, 1651, 690);
            Tri(silk, 1397, 557, 1516, 686, 1624, 683);
            Tri(Ink, 1345, 455, 1297, 599, 1443, 623);
            Tri(Ink, 1350, 491, 1401, 451, 1498, 637);
            Tri(Ink, 1326, 482, 1400, 642, 1460, 530);
            Tri(fold, 1324, 491, 1377, 461, 1298, 560);
            Tri(silk, 1325, 494, 1373, 513, 1266, 619);
            Tri(Ink, 1360, 496, 1398, 575, 1264, 626);
            Tri(silk, 1406, 477, 1436, 578, 1534, 626);
            Tri(Edge, 1326, 481, 1294, 547, 1329, 490);
            Tri(fold, 1325, 602, 1469, 578, 1395, 619);
            // 刀背、刀镡与刀鞘
            Tri(Ink, 1259, 609, 1280, 641, 1321, 590);
            Tri(Ink, 1380, 585, 1376, 600, 1680, 656);
            Tri(Ink, 1376, 600, 1679, 662, 1680, 656);
            Tri(Edge, 1531, 625, 1679, 656, 1681, 652);
            Tri(Ink, 1212, 650, 1218, 664, 1353, 582);
            Tri(Ink, 1211, 636, 1242, 679, 1222, 647);
            Tri(Ink, 1223, 652, 1218, 647, 978, 765);
            Tri(Edge, 1222, 652, 1218, 659, 978, 765);
            Tri(new Color32(255, 251, 223, 255), 1219, 654, 1206, 666, 975, 766);
            Tri(Edge, 1212, 634, 1236, 676, 1228, 659);
            // 朱色围巾在月面前留出清晰的反差
            Tri(red, 1325, 465, 1416, 449, 1377, 491);
            Tri(red, 1331, 469, 1408, 473, 1437, 456);
            Tri(red, 1360, 473, 1480, 421, 1419, 470);
            Tri(red, 1419, 470, 1479, 422, 1559, 423);
            Tri(red, 1446, 447, 1533, 422, 1648, 470);
            Tri(red, 1533, 422, 1628, 442, 1699, 413);
            Tri(red, 1532, 422, 1640, 438, 1596, 444);
            Tri(red, 1628, 442, 1699, 413, 1791, 420);
            Tri(red, 1390, 461, 1481, 465, 1557, 526);
            Tri(red, 1481, 465, 1561, 497, 1640, 490);
        }

        private void Cliff()
        {
            var rock = new Color32(18, 37, 47, 255);
            Tri(Ink, 1104, 863, 1920, 714, 1920, 1080);
            Tri(Ink, 1104, 863, 1920, 1080, 1280, 1080);
            Tri(Ink, 1104, 863, 1307, 815, 1654, 857);
            Tri(Ink, 1215, 890, 1920, 719, 1920, 1080);
            Tri(Ink, 1148, 869, 1920, 710, 1920, 825);
            Tri(rock, 1104, 863, 1360, 830, 1201, 881);
            Tri(rock, 1275, 907, 1564, 848, 1350, 920);
            Tri(rock, 1345, 962, 1904, 865, 1638, 935);
            Tri(rock, 1541, 813, 1920, 720, 1823, 794);
            for (var i = 0; i < 156; i++)
            {
                var x = Range(1155, 1935);
                var y = 885 - 0.19f * (x - 1100);
                var h = Range(14, 81) * (x > 1580 ? 1.7f : 0.58f);
                Tri(Ink, x, y, x + 6, y, x + h * Range(-0.24f, 1), y - h);
            }
        }

        private float Range(float min, float max) => Mathf.Lerp(min, max, (float)random.NextDouble());

        private void Band(float x, float y, float right, float bottom, Color32 topColor, Color32 bottomColor) =>
            Quad(new(x, y), new(right, y), new(right, bottom), new(x, bottom), topColor, topColor, bottomColor, bottomColor);

        private void Wash(float x, float right, Color32 leftColor, Color32 rightColor) =>
            Quad(new(x, 0), new(right, 0), new(right, 1080), new(x, 1080), leftColor, rightColor, rightColor, leftColor);

        private void Quad(Vector2 a, Vector2 b, Vector2 c, Vector2 d, Color32 ca, Color32 cb, Color32 cc, Color32 cd)
        {
            var index = mesh.currentVertCount;
            Point(a.x, a.y, ca);
            Point(b.x, b.y, cb);
            Point(c.x, c.y, cc);
            Point(d.x, d.y, cd);
            mesh.AddTriangle(index, index + 1, index + 2);
            mesh.AddTriangle(index + 2, index + 3, index);
        }

        private void Tri(Color32 tint, float x, float y, float bx, float by, float cx, float cy)
        {
            var index = mesh.currentVertCount;
            Point(x, y, tint);
            Point(bx, by, tint);
            Point(cx, cy, tint);
            mesh.AddTriangle(index, index + 1, index + 2);
        }

        private void Point(float x, float y, Color32 tint) =>
            mesh.AddVert(new Vector3(area.xMin + area.width * x / 1920, area.yMax - area.height * y / 1080), tint, Vector2.zero);
    }
}
