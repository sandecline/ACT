using UnityARPG.Combat;
using UnityEngine;
using UnityEngine.Rendering;

namespace UnityARPG.Enemy
{
    // 练习场平地上的剑气和冲击轮廓。只读取攻击进度，所有点共用两组缓存。
    internal sealed class BossHazardView
    {
        private const int Count = 49;
        private readonly LineRenderer outer, inner;
        private readonly Vector3[] points = new Vector3[Count];
        private readonly float floor;

        internal BossHazardView(Transform parent, Material material, float ground)
        {
            floor = ground + 0.035f;
            outer = Create(parent, material, "BossWave", new Color(0.64f, 0.26f, 1.65f));
            inner = Create(parent, material, "BossEdge", new Color(1.2f, 0.95f, 2.4f));
        }

        private static LineRenderer Create(Transform parent, Material material, string name, Color color)
        {
            var node = new GameObject(name);
            node.transform.SetParent(parent, false);
            var line = node.AddComponent<LineRenderer>();
            line.useWorldSpace = true;
            line.generateLightingData = true;
            line.shadowCastingMode = ShadowCastingMode.Off;
            line.receiveShadows = false;
            line.sharedMaterial = material;
            line.positionCount = Count;
            line.numCornerVertices = 2;
            line.enabled = false;
            var block = new MaterialPropertyBlock();
            block.SetColor("_BaseColor", color);
            line.SetPropertyBlock(block);
            return line;
        }

        internal void Sample(EnemyAttackController action)
        {
            var moon = action.CurrentStrike == BossStrike.BloodMoon;
            var casting = action.Phase == AttackPhase.Windup;
            var visible = (action.GroundBurst || moon) && (casting || action.Phase == AttackPhase.Active);
            if (outer.enabled != visible) outer.enabled = inner.enabled = visible;
            if (!visible) return;
            var t = action.PhaseProgress;
            var root = action.transform;
            var radius = action.HitHalfExtents.x;
            var center = root.TransformPoint(action.HitCenter);
            if (moon)
            {
                var depth = action.WaveDepth(casting ? 0 : t);
                var width = casting ? radius * Mathf.SmoothStep(0.2f, 1, t) : radius;
                Arc(outer, root, width, depth, casting ? 0.05f : 0.19f, action.HitCenter.y);
                Arc(inner, root, width, depth + 0.08f, casting ? 0.018f : 0.066f, action.HitCenter.y + 0.045f);
                return;
            }
            if (casting && action.CurrentStrike == BossStrike.Meteor)
                center += action.Approach.RemainingTravel;
            center.y = floor;
            Circle(outer, center, radius, casting ? 0.065f : 0.18f);
            center.y += casting ? 0.008f : 0.45f * Mathf.Sin(t * Mathf.PI);
            Circle(inner, center, radius * (casting ? t : Mathf.Sqrt(t)), casting ? 0.03f : 0.13f);
        }

        private void Arc(LineRenderer line, Transform root, float radius, float depth, float width, float height)
        {
            for (var i = 0; i < Count; i++)
            {
                var x = 2f * i / (Count - 1) - 1;
                points[i] = root.TransformPoint(x * radius, height + x * 0.18f, depth - x * x * 0.31f);
            }
            line.startWidth = line.endWidth = width;
            line.SetPositions(points);
        }

        private void Circle(LineRenderer line, Vector3 center, float radius, float width)
        {
            for (var i = 0; i < Count; i++)
            {
                var a = 2 * Mathf.PI * i / (Count - 1);
                points[i] = center + new Vector3(Mathf.Sin(a), 0, Mathf.Cos(a)) * radius;
            }
            line.startWidth = line.endWidth = width;
            line.SetPositions(points);
        }
    }
}
