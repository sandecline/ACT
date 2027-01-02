using UnityARPG.Combat;
using UnityEngine;
using UnityEngine.Rendering;

namespace UnityARPG.Player
{
    // 只在无痕拔刀和刀锋过身时各采一帧蒙皮。保留采样时的世界位置，不复制角色组件和碰撞体。
    internal sealed class KatanaAfterimage
    {
        private readonly SkinnedMeshRenderer body;
        private readonly Mesh[] poses = new Mesh[2];
        private readonly MeshRenderer[] echoes = new MeshRenderer[2];
        private readonly Vector3[] positions = new Vector3[2];
        private readonly Quaternion[] rotations = new Quaternion[2];
        private readonly double[] times = new double[2];
        private readonly Material material;
        private readonly MaterialPropertyBlock tint = new();
        private int count;

        internal KatanaAfterimage(SkinnedMeshRenderer body)
        {
            this.body = body;
            var shader = Resources.Load<Shader>("IaiEcho");
            if (!shader || !body) return;
            material = new Material(shader);
            var materials = new Material[body.sharedMesh.subMeshCount];
            System.Array.Fill(materials, material);
            for (var i = 0; i < poses.Length; i++)
            {
                var node = new GameObject("IaiEcho" + i);
                node.layer = body.gameObject.layer;
                node.transform.SetParent(body.transform, false);
                poses[i] = new Mesh { name = node.name };
                node.AddComponent<MeshFilter>().sharedMesh = poses[i];
                var echo = node.AddComponent<MeshRenderer>();
                echo.enabled = false;
                echo.sharedMaterials = materials;
                echo.shadowCastingMode = ShadowCastingMode.Off;
                echo.receiveShadows = false;
                echo.lightProbeUsage = LightProbeUsage.Off;
                echoes[i] = echo;
            }
        }

        internal void Sample(AttackPhase phase, float progress)
        {
            if (!material || !body) return;
            var now = Time.timeAsDouble;
            if (phase == AttackPhase.Active && (count == 0 || (count == 1 && progress >= 0.42f)))
            {
                body.BakeMesh(poses[count]);
                // 新烘焙的网格沿用空网格的包围盒会导致边缘视角误剔除。
                poses[count].RecalculateBounds();
                positions[count] = body.transform.position;
                rotations[count] = body.transform.rotation;
                times[count++] = now;
            }
            for (var i = 0; i < count; i++)
            {
                var echo = echoes[i];
                var fade = 1 - (float)(now - times[i]) / 0.28f;
                echo.enabled = fade > 0;
                if (!echo.enabled) continue;
                // 随本体继承模型比例，抵消角色后续的位移与转向。两台相机可以重复绘制同一姿态。
                echo.transform.SetPositionAndRotation(positions[i], rotations[i]);
                tint.SetColor("_Tint", new Color(0.26f, 0.84f, 1.1f, 0.68f * fade));
                echo.SetPropertyBlock(tint);
            }
        }

        internal void Clear()
        {
            for (var i = 0; i < count; i++) echoes[i].enabled = false;
            count = 0;
        }

        internal void Dispose()
        {
            if (material) Object.Destroy(material);
            foreach (var pose in poses)
                if (pose) Object.Destroy(pose);
        }
    }
}
