using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace UnityARPG.Editor
{
    // 只在独立预览场景中驱动骨骼，不修改选中的模型、材质或当前战斗场景。
    public static class HumanoidRigValidation
    {
        [Serializable]
        private sealed class Report
        {
            public string unity, source, avatar;
            public bool validHumanoid, rootMotion;
            public int skins, vertices, mappedBones, fingerBones, incompatibleMaterialSlots;
            public Bounds bounds;
            public string[] missingOptional;
            public List<JointSample> joints = new();
        }

        [Serializable]
        private struct JointSample
        {
            public string joint;
            public float endTravel, maxVertexTravel;
            public int movedVertices;
        }

        private static readonly HumanBodyBones[] Required =
        {
            HumanBodyBones.Hips, HumanBodyBones.Spine, HumanBodyBones.Head,
            HumanBodyBones.LeftUpperArm, HumanBodyBones.LeftLowerArm, HumanBodyBones.LeftHand,
            HumanBodyBones.RightUpperArm, HumanBodyBones.RightLowerArm, HumanBodyBones.RightHand,
            HumanBodyBones.LeftUpperLeg, HumanBodyBones.LeftLowerLeg, HumanBodyBones.LeftFoot,
            HumanBodyBones.RightUpperLeg, HumanBodyBones.RightLowerLeg, HumanBodyBones.RightFoot
        };

        [MenuItem("UnityARPG/Character/Validate Selected Humanoid G4a")]
        public static void ValidateSelected()
        {
            var path = AssetDatabase.GetAssetPath(Selection.activeObject);
            if (string.IsNullOrEmpty(path) || !path.StartsWith("Assets/", StringComparison.Ordinal))
                throw new InvalidOperationException("请在 Project 窗口选中已导入的角色模型或预制体。");
            Validate(path, path);
        }

        public static void ValidateFromCommandLine()
        {
            var args = Environment.GetCommandLineArgs();
            var index = Array.IndexOf(args, "-rigAsset");
            if (index < 0 || index + 1 >= args.Length) throw new ArgumentException("缺少 -rigAsset 模型路径。");
            Validate(args[index + 1], args[index + 1]);
        }

        internal static void Validate(string path, string source)
        {
            var asset = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (!asset) throw new InvalidOperationException($"无法加载角色资源 {path}");
            var preview = new PreviewRenderUtility();
            var buffer = new Mesh();
            var rigName = Path.GetFileNameWithoutExtension(path);
            try
            {
                var instance = preview.InstantiatePrefabInScene(asset);
                var animator = instance.GetComponentInChildren<Animator>();
                if (!animator || !animator.avatar || !animator.avatar.isValid || !animator.avatar.isHuman)
                    throw new InvalidOperationException("未找到有效 Humanoid Avatar。");
                if (animator.applyRootMotion)
                    throw new InvalidOperationException("角色启用了 Root Motion，请关闭后再验证。");
                animator.Rebind();
                var missing = Required.Where(b => animator.GetBoneTransform(b) == null).ToArray();
                if (missing.Length != 0)
                    throw new InvalidOperationException("缺少必要关节 " + string.Join(", ", missing));

                var skins = instance.GetComponentsInChildren<SkinnedMeshRenderer>()
                    .Where(s => s.enabled && s.sharedMesh && s.bones.Length > 0).ToArray();
                if (skins.Length == 0) throw new InvalidOperationException("未找到带骨骼的蒙皮网格。");
                var mapped = Enum.GetValues(typeof(HumanBodyBones)).Cast<HumanBodyBones>()
                    .Where(b => b != HumanBodyBones.LastBone && animator.GetBoneTransform(b)).ToArray();
                var report = new Report
                {
                    unity = Application.unityVersion, source = source, avatar = animator.avatar.name,
                    validHumanoid = animator.avatar.isValid && animator.avatar.isHuman,
                    rootMotion = animator.applyRootMotion, skins = skins.Length, mappedBones = mapped.Length,
                    fingerBones = mapped.Count(b => b >= HumanBodyBones.LeftThumbProximal && b <= HumanBodyBones.RightLittleDistal),
                    missingOptional = new[] { HumanBodyBones.Chest, HumanBodyBones.Neck,
                        HumanBodyBones.LeftShoulder, HumanBodyBones.RightShoulder }.Except(mapped).Select(b => b.ToString()).ToArray()
                };

                var rest = Bake(skins, buffer);
                if (rest.Length == 0) throw new InvalidOperationException("蒙皮没有顶点。");
                report.vertices = rest.Length;
                report.bounds = new Bounds(rest[0], Vector3.zero);
                foreach (var v in rest) report.bounds.Encapsulate(v);
                if (!(report.bounds.size.y > 0.8f && report.bounds.size.y < 2.5f))
                    throw new InvalidOperationException($"角色高度异常 {report.bounds.size.y} 米，请确认单位和朝向。");

                foreach (var renderer in instance.GetComponentsInChildren<Renderer>())
                {
                    var slots = renderer.sharedMaterials;
                    report.incompatibleMaterialSlots += slots.Count(m => !m || !m.shader || !m.shader.isSupported
                        || m.shader.name == "Standard" || m.shader.name == "Hidden/InternalErrorShader");
                }
                if (report.incompatibleMaterialSlots > 0)
                    throw new InvalidOperationException("角色包含丢失或不兼容的材质。");
                var folder = $"Docs/Evidence/G4a-{rigName}-{DateTime.Now:yyyyMMdd-HHmmss-fff}";
                Directory.CreateDirectory(folder);
                Capture(preview, report.bounds, Path.Combine(folder, "Rest.png"), 0);
                var checks = new[]
                {
                    (HumanBodyBones.LeftLowerArm, HumanBodyBones.LeftHand, Vector3.forward),
                    (HumanBodyBones.RightLowerArm, HumanBodyBones.RightHand, Vector3.forward),
                    (HumanBodyBones.LeftLowerLeg, HumanBodyBones.LeftFoot, Vector3.back),
                    (HumanBodyBones.RightLowerLeg, HumanBodyBones.RightFoot, Vector3.back)
                };
                var rotations = new List<(Transform joint, Quaternion rotation)>();
                foreach (var (bone, tip, direction) in checks)
                {
                    var joint = animator.GetBoneTransform(bone);
                    var end = animator.GetBoneTransform(tip);
                    if (!end.IsChildOf(joint)) throw new InvalidOperationException($"{tip} 未连接到 {bone}。");
                    var original = joint.localRotation;
                    var start = end.position;
                    var target = Quaternion.FromToRotation(start - joint.position, direction) * joint.rotation;
                    joint.rotation = Quaternion.RotateTowards(joint.rotation, target, 45);
                    rotations.Add((joint, joint.localRotation));
                    var sample = new JointSample { joint = bone.ToString(), endTravel = Vector3.Distance(start, end.position) };
                    var deformed = Bake(skins, buffer);
                    for (var i = 0; i < rest.Length; i++)
                    {
                        var change = Vector3.Distance(rest[i], deformed[i]);
                        if (change > 0.001f) sample.movedVertices++;
                        sample.maxVertexTravel = Mathf.Max(sample.maxVertexTravel, change);
                    }
                    joint.localRotation = original;
                    if (sample.endTravel < 0.01f || sample.movedVertices < 3 || sample.maxVertexTravel < 0.01f)
                        throw new InvalidOperationException($"{bone} 旋转未带动末端或蒙皮。");
                    report.joints.Add(sample);
                }
                var restored = Bake(skins, buffer);
                for (var i = 0; i < rest.Length; i++)
                    if (Vector3.Distance(rest[i], restored[i]) > 0.0001f)
                        throw new InvalidOperationException("姿态复位后顶点仍有偏移。");
                foreach (var (joint, rotation) in rotations) joint.localRotation = rotation;
                Capture(preview, report.bounds, Path.Combine(folder, "Bend.png"), 38);
                File.WriteAllText(Path.Combine(folder, "Rig.json"), JsonUtility.ToJson(report, true), new UTF8Encoding(false));
                Debug.Log($"[G4a] PASS {source} -> {folder}，映射 {mapped.Length}，手指 {report.fingerBones}，顶点 {rest.Length}");
            }
            finally
            {
                preview.Cleanup();
                Object.DestroyImmediate(buffer);

            }
        }

        private static Vector3[] Bake(SkinnedMeshRenderer[] skins, Mesh buffer)
        {
            var vertices = new List<Vector3>();
            foreach (var skin in skins)
            {
                skin.BakeMesh(buffer);
                foreach (var v in buffer.vertices) vertices.Add(skin.transform.TransformPoint(v));
            }
            return vertices.ToArray();
        }

        private static void Capture(PreviewRenderUtility preview, Bounds bounds, string path, float yaw)
        {
            var camera = preview.camera;
            camera.orthographic = true;
            camera.orthographicSize = Mathf.Max(bounds.size.x, bounds.size.y) * 0.64f;
            camera.transform.position = bounds.center + Quaternion.Euler(0, yaw, 0) * new Vector3(0, 0.45f, 4);
            camera.transform.LookAt(bounds.center);
            camera.nearClipPlane = 0.01f;
            camera.farClipPlane = 10;
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color(0.08f, 0.11f, 0.16f);
            preview.lights[0].transform.rotation = Quaternion.Euler(36, 145, 0);
            preview.lights[0].intensity = 1.3f;
            preview.lights[1].transform.rotation = Quaternion.Euler(15, -65, 0);
            preview.lights[1].intensity = 0.7f;
            preview.BeginStaticPreview(new Rect(0, 0, 800, 800));
            preview.Render(true);
            var image = preview.EndStaticPreview();
            try { File.WriteAllBytes(path, image.EncodeToPNG()); }
            finally { Object.DestroyImmediate(image); }
        }
    }
}
