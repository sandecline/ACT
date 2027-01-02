using UnityEngine;
using UnityEngine.Rendering;

namespace UnityARPG.Combat
{
    // 用刀身中部和刃尖的世界坐标扫出短弧。只是一条可见的挥刀轨迹，空挥时同样显示。
    internal sealed class LightBladeTrail
    {
        private const int Capacity = 48;
        private readonly Vector3[] vertices = new Vector3[Capacity * 3];
        private readonly Color[] colors = new Color[Capacity * 3];
        private readonly int[] triangles = new int[(Capacity - 1) * 12];
        private readonly double[] times = new double[Capacity];
        private readonly MeshRenderer renderer;
        private readonly Mesh mesh;
        private readonly PlayerAttackPresentation appearance;
        private int count;
        private ulong sequence;

        internal LightBladeTrail(Transform parent, Material material, PlayerAttackPresentation view)
        {
            appearance = view;
            var node = new GameObject("LightBladeTrail");
            node.transform.SetParent(parent, false);
            mesh = new Mesh { name = "LightBladeTrail" };
            mesh.MarkDynamic();
            node.AddComponent<MeshFilter>().sharedMesh = mesh;
            renderer = node.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            renderer.enabled = false;
            var index = 0;
            for (var i = 0; i < Capacity - 1; i++)
            for (var j = 0; j < 2; j++)
            {
                var a = i * 3 + j;
                triangles[index++] = a;
                triangles[index++] = a + 1;
                triangles[index++] = a + 3;
                triangles[index++] = a + 1;
                triangles[index++] = a + 4;
                triangles[index++] = a + 3;
            }
        }

        internal void Sample(PlayerAttackController action)
        {
            if (!appearance || !appearance.RigVisible || action.CurrentKind != AttackKind.Light || !action.IsAttacking)
            {
                Clear();
                return;
            }
            if (sequence != action.AttackSequence)
            {
                Clear();
                sequence = action.AttackSequence;
            }
            var stage = action.CurrentAttackIndex;
            var duration = 0.134f + 0.011f * stage;
            var now = Time.timeAsDouble;
            var expired = count == Capacity ? 1 : 0;
            while (expired < count && now - times[expired] > duration) expired++;
            if (expired > 0)
            {
                count -= expired;
                System.Array.Copy(times, expired, times, 0, count);
                System.Array.Copy(vertices, expired * 3, vertices, 0, count * 3);
            }
            if (action.Phase == AttackPhase.Active ||
                (action.Phase == AttackPhase.Windup && action.Timing.Windup - action.Elapsed <= (stage == 3 ? 0.12f : 0.1f)))
            {
                var rig = appearance.Rig;
                var root = rig.Blade.position;
                var tip = rig.Blade.TransformPoint(Vector3.forward * rig.BladeLength);
                vertices[count * 3] = Vector3.Lerp(root, tip, 0.47f);
                vertices[count * 3 + 1] = Vector3.Lerp(root, tip, 0.926f);
                vertices[count * 3 + 2] = tip;
                times[count++] = now;
            }
            renderer.enabled = count >= 2;
            if (!renderer.enabled) return;
            // 保留历史世界坐标，不让跟步把已经划过的刀光带走。
            renderer.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            for (var i = 0; i < count; i++)
            {
                var alpha = Mathf.Clamp01(1 - (float)(now - times[i]) / duration);
                colors[i * 3] = new Color(0.24f, 0.44f, 0.63f, 0);
                colors[i * 3 + 1] = stage == 3 ? new Color(1, 0.62f, 0.22f, alpha * 0.58f)
                    : new Color(0.52f, 0.84f, 1, alpha * 0.56f);
                colors[i * 3 + 2] = new Color(1.6f, 1.7f, 1.8f, alpha);
            }
            mesh.SetVertices(vertices);
            mesh.SetColors(colors);
            mesh.SetTriangles(triangles, 0, (count - 1) * 12, 0, false);
            var bounds = new Bounds(vertices[0], Vector3.zero);
            for (var i = 1; i < count * 3; i++) bounds.Encapsulate(vertices[i]);
            mesh.bounds = bounds;
        }

        internal void Clear()
        {
            count = 0;
            if (renderer && renderer.enabled) renderer.enabled = false;
        }

        internal void Dispose() => Object.Destroy(mesh);
    }
}
