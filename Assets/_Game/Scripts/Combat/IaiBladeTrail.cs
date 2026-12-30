using UnityEngine;
using UnityEngine.Rendering;

namespace UnityARPG.Combat
{
    // 灰盒刀光仅采样已经播放的刀刃轨迹，既不附带碰撞体，也不修改武器共享材质。
    internal sealed class IaiBladeTrail
    {
        private readonly Transform pivot;
        private const int Capacity = 64;
        private readonly LineRenderer[] arcs = new LineRenderer[3];
        private readonly Vector3[][] points = new Vector3[3][];
        private readonly double[] times = new double[Capacity];
        private readonly MaterialPropertyBlock properties = new();
        private int visible, count;

        private readonly float length;

        internal IaiBladeTrail(Transform pivot, Material material, float length = 1.38f)
        {
            this.pivot = pivot;
            this.length = length;
            for (var i = 0; i < arcs.Length; i++)
            {
                var node = new GameObject($"IaiTrail{i + 1}");
                node.transform.SetParent(pivot, false);
                var arc = node.AddComponent<LineRenderer>();
                arc.useWorldSpace = true;
                arc.generateLightingData = true;
                arc.positionCount = 0;
                arc.enabled = false;
                arc.sharedMaterial = material;
                arc.shadowCastingMode = ShadowCastingMode.Off;
                arc.receiveShadows = false;
                arc.startWidth = 0;
                arc.numCapVertices = 3;
                arc.numCornerVertices = 3;
                arcs[i] = arc;
                points[i] = new Vector3[Capacity];
            }
        }

        internal void Sample(IaiCounter iai, AttackPhase phase)
        {
            if (Time.deltaTime <= 0 || (phase != AttackPhase.Active && visible == 0)) return;
            if (visible == 0)
            {
                visible = iai.Level;
                var color = iai.Succeeded ? new Color(1.6f, 0.76f, 0.14f) : new Color(0.26f, 0.76f, 1.2f);
                properties.SetColor("_BaseColor", color);
                for (var i = 0; i < visible; i++)
                {
                    var arc = arcs[i];
                    arc.SetPropertyBlock(properties);
                    arc.endWidth = (iai.Succeeded ? 0.14f : 0.08f) / (i + 1);
                    arc.enabled = true;
                }
            }
            // 保留最近一段刀路，停顿时不采样，收招后沿时间顺序消退。离屏渲染也使用相同的点列。
            var now = Time.timeAsDouble;
            var expired = count == Capacity ? 1 : 0;
            while (expired < count && now - times[expired] > 0.08 + visible * 0.04) expired++;
            if (expired > 0)
            {
                count -= expired;
                System.Array.Copy(times, expired, times, 0, count);
                for (var i = 0; i < visible; i++)
                    System.Array.Copy(points[i], expired, points[i], 0, count);
            }
            if (phase == AttackPhase.Active)
            {
                for (var i = 0; i < visible; i++)
                    points[i][count] = pivot.TransformPoint(Vector3.forward * (length * (1 - 0.152f * i)));
                times[count++] = now;
            }
            else if (count < 2)
            {
                Clear();
                return;
            }
            for (var i = 0; i < visible; i++)
            {
                arcs[i].positionCount = count;
                arcs[i].SetPositions(points[i]);
            }
        }

        internal void Clear()
        {
            for (var i = 0; i < visible; i++)
            {
                arcs[i].positionCount = 0;
                arcs[i].enabled = false;
            }
            visible = count = 0;
        }
    }
}
