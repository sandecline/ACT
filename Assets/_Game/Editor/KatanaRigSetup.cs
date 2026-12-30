using System;
using System.Collections.Generic;
using UnityARPG.Player;
using UnityEditor;
using UnityEngine;

namespace UnityARPG.Editor
{
    public static class KatanaRigSetup
    {
        internal const string Actor = "Assets/Oedo TIME!/SamuraiFreeModel/Prefabs/SamuraiFreeModel_Katana.prefab";

        private const string Folder = "Assets/_Game/Resources";
        private const string Path = Folder + "/" + KatanaRigProfile.Resource + ".asset";

        [MenuItem("UnityARPG/Character/Install Practice Katana G4b")]
        public static void Install()
        {
            var current = AssetDatabase.LoadAssetAtPath<KatanaRigProfile>(Path);
            if (current)
            {
                if (!current.Available) throw new InvalidOperationException("角色配置缺少引用，未覆盖。请核对原包。");
                Debug.Log("[G4b] PASS 已有角色配置，未覆盖。");
                return;
            }
            var actor = AssetDatabase.LoadAssetAtPath<GameObject>(Actor);
            if (!actor || !actor.GetComponent<Animator>().avatar.isHuman || actor.GetComponentInChildren<Collider>(true))
                throw new InvalidOperationException("请先验证无碰撞体的 Humanoid 角色。");
            if (!AssetDatabase.IsValidFolder(Folder)) AssetDatabase.CreateFolder("Assets/_Game", "Resources");
            KatanaComboSetup.CheckUnused(Path);
            var profile = ScriptableObject.CreateInstance<KatanaRigProfile>();
            profile.actor = actor;
            var shader = Shader.Find("Universal Render Pipeline/Lit");
            profile.finishes = new[]
            {
                Finish(shader, "Hamon", new Color(0.79f, 0.91f, 1), 0.32f),
                Finish(shader, "Lacquer", new Color(0.075f, 0.115f, 0.19f), 0.16f),
                Finish(shader, "Brass", new Color(0.91f, 0.57f, 0.18f), 0.48f),
                Finish(shader, "Braid", new Color(0.59f, 0.08f, 0.065f), 0)
            };
            profile.katana = new Smith().Make(false);
            profile.scabbard = new Smith().Make(true);
            AssetDatabase.CreateAsset(profile, Path);
            foreach (var material in profile.finishes) AssetDatabase.AddObjectToAsset(material, profile);
            AssetDatabase.AddObjectToAsset(profile.katana, profile);
            AssetDatabase.AddObjectToAsset(profile.scabbard, profile);
            EditorUtility.SetDirty(profile);
            AssetDatabase.SaveAssetIfDirty(profile);
            Debug.Log($"[G4b] PASS 已生成独立刀鞘 {profile.katana.vertexCount} / {profile.scabbard.vertexCount}");
        }

        private static Material Finish(Shader shader, string name, Color tint, float metal)
        {
            var material = new Material(shader) { name = name };
            material.SetColor("_BaseColor", tint);
            material.SetFloat("_Metallic", metal);
            material.SetFloat("_Smoothness", metal == 0 ? 0.18f : 0.56f);
            return material;
        }

        [MenuItem("UnityARPG/Combat/Install Healing Flask C6a")]
        public static void InstallFlask()
        {
            const string path = Folder + "/HealingFlask.asset";
            if (AssetDatabase.LoadAssetAtPath<Mesh>(path)) return;
            KatanaComboSetup.CheckUnused(path);
            var flask = new Smith().MakeFlask();
            AssetDatabase.CreateAsset(flask, path);
            AssetDatabase.SaveAssetIfDirty(flask);
            Debug.Log($"[C6a] PASS 已生成手持药瓶 {flask.vertexCount}");
        }

        // 沿局部 Z 轴扫出刀身和刀鞘，二者共用弧线，刀镡位于右手握点前 8 厘米。
        private sealed class Smith
        {
            private readonly List<Vector3> vertices = new();
            private readonly List<int>[] triangles = { new(), new(), new(), new() };

            public Mesh Make(bool sheath)
            {
                if (sheath)
                {
                    Tube(1, 0, 0.762f, 0.022f, 0.033f, 24, 0);
                    foreach (var z in new[] { 0, 0.043f, 0.721f, 0.749f })
                        Tube(2, z, z + 0.013f, 0.024f, 0.035f, 1, 0);
                    Tube(3, 0.13f, 0.174f, 0.024f, 0.036f, 2, 0);
                }
                else
                {
                    Tube(0, 0.08f, 0.824f, 0.008f, 0.024f, 30, 0.08f, true);
                    Tube(1, -0.216f, 0.075f, 0.019f, 0.022f, 1);
                    for (var i = 0; i < 12; i++)
                    {
                        var start = -0.202f + i * 0.022f;
                        Tube(3, start, start + 0.011f, 0.021f, 0.024f, 1);
                    }
                    Tube(2, -0.229f, -0.206f, 0.021f, 0.023f, 1);
                    Tube(2, 0.052f, 0.069f, 0.024f, 0.026f, 1);
                    Tube(2, 0.069f, 0.08f, 0.065f, 0.072f, 1);
                    Tube(2, 0.08f, 0.112f, 0.012f, 0.026f, 1);
                }
                return FinishMesh(sheath ? "Saya" : "Katana");
            }

            public Mesh MakeFlask()
            {
                Tube(3, -0.071f, 0.028f, 0.045f, 0.045f, 1);
                Tube(2, -0.075f, -0.063f, 0.046f, 0.046f, 1);
                Tube(2, 0.017f, 0.031f, 0.046f, 0.046f, 1);
                Tube(3, 0.031f, 0.048f, 0.032f, 0.032f, 1);
                Tube(1, 0.048f, 0.082f, 0.016f, 0.016f, 1);
                Tube(2, 0.078f, 0.088f, 0.022f, 0.022f, 1);
                return FinishMesh("HealingFlask");
            }

            private Mesh FinishMesh(string name)
            {
                var mesh = new Mesh { name = name };
                mesh.SetVertices(vertices);
                mesh.subMeshCount = triangles.Length;
                for (var i = 0; i < triangles.Length; i++) mesh.SetTriangles(triangles[i], i);
                mesh.RecalculateNormals();
                mesh.RecalculateBounds();
                return mesh;
            }

            private void Tube(int slot, float from, float to, float width, float height, int steps,
                float? bend = null, bool sharpen = false)
            {
                var sides = sharpen ? 4 : 12;
                var first = vertices.Count;
                var indices = triangles[slot];
                for (var i = 0; i <= steps; i++)
                {
                    float t = (float)i / steps, z = Mathf.Lerp(from, to, t);
                    var y = bend.HasValue ? 0.071f * Mathf.Pow(z - bend.Value, 2) : 0;
                    var size = sharpen ? Mathf.Min(1 - 0.2f * t, 0.012f + (1 - t) * 12) : 1;
                    for (var j = 0; j < sides; j++)
                    {
                        float angle = j * Mathf.PI * 2 / sides;
                        vertices.Add(new Vector3(width * Mathf.Cos(angle) * size, y + height * Mathf.Sin(angle) * size, z));
                        var a = first + i * sides + j;
                        var b = first + i * sides + (j + 1) % sides;
                        if (i < steps) indices.AddRange(new[] { a, b, b + sides, a, b + sides, a + sides });
                        if (j == 0 || j == sides - 1) continue;
                        if (i == 0) indices.AddRange(new[] { first, b, a });
                        if (i == steps) indices.AddRange(new[] { first + steps * sides, a, b });
                    }
                }
            }
        }

        [MenuItem("UnityARPG/Character/Inspect Samurai Proportions")]
        public static void Measure()
        {
            var preview = new PreviewRenderUtility();
            try
            {
                var actor = preview.InstantiatePrefabInScene(AssetDatabase.LoadAssetAtPath<GameObject>(Actor));
                var animator = actor.GetComponent<Animator>();
                animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
                animator.Rebind();
                foreach (var time in new[] { -1f, 0.22f, 0.91f })
                {
                    if (time >= 0)
                    {
                        animator.Play("Base Layer.Samurai_DrawSword", 0, time);
                        animator.Update(0);
                    }
                    foreach (var t in actor.GetComponentsInChildren<Transform>())
                    {
                        if (t.name.EndsWith(".l") || t.name.StartsWith("root") || t.name.StartsWith("bone_")
                            || t.name.EndsWith(".x") || t.name.StartsWith("hand"))
                            Debug.Log($"[Rig] {time} {t.name} p{t.position:F3} r{t.eulerAngles:F1} s{t.lossyScale:F2}");
                    }
                }
            }
            finally { preview.Cleanup(); }
        }
    }
}
