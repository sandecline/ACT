using System;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace UnityARPG.Editor
{
    public static class CombatSandboxBuilder
    {
        public const string ScenePath = "Assets/_Game/Scenes/CombatSandbox.unity";
        public const string PlayerPrefabPath = "Assets/_Game/Prefabs/Player.prefab";
        private const string MaterialFolder = "Assets/_Game/Materials/Graybox";

        [MenuItem("UnityARPG/Graybox/Create CombatSandbox")]
        public static void CreateAndValidate()
        {
            if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
                return;

            // 已有场景只验证，不重建，也不覆盖场景或预制体的手动调整。
            if (File.Exists(ScenePath))
            {
                Debug.Log("[Graybox] Existing scene preserved; creation skipped.");
                CombatSandboxValidation.ValidateAndCapture();
                return;
            }

            var materialNames = new[] { "Ground", "Wall", "Player", "Target", "Facing" };
            RequireUnusedPath(ScenePath);
            RequireUnusedPath(PlayerPrefabPath);
            foreach (var name in materialNames)
                RequireUnusedPath($"{MaterialFolder}/{name}.mat");

            var shader = Shader.Find("Universal Render Pipeline/Lit");
            if (shader == null)
                throw new InvalidOperationException("找不到 URP/Lit，请先修复渲染管线依赖。");

            EnsureFolder("Assets/_Game/Scenes");
            EnsureFolder("Assets/_Game/Prefabs");
            EnsureFolder(MaterialFolder);
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var groundMaterial = CreateMaterial("Ground", new Color(0.25f, 0.28f, 0.31f), shader);
            var wallMaterial = CreateMaterial("Wall", new Color(0.43f, 0.46f, 0.49f), shader);
            var playerMaterial = CreateMaterial("Player", new Color(0.12f, 0.48f, 0.8f), shader);
            var targetMaterial = CreateMaterial("Target", new Color(0.87f, 0.34f, 0.12f), shader);
            var facingMaterial = CreateMaterial("Facing", new Color(0.9f, 0.91f, 0.82f), shader);

            var environment = new GameObject("Environment").transform;
            CreatePrimitive("Ground", PrimitiveType.Cube, environment,
                new Vector3(0, -0.25f, 0), new Vector3(20, 0.5f, 20), groundMaterial, true);
            CreatePrimitive("WallNorth", PrimitiveType.Cube, environment,
                new Vector3(0, 1, 10.25f), new Vector3(21, 2, 0.5f), wallMaterial, true);
            CreatePrimitive("WallSouth", PrimitiveType.Cube, environment,
                new Vector3(0, 1, -10.25f), new Vector3(21, 2, 0.5f), wallMaterial, true);
            CreatePrimitive("WallWest", PrimitiveType.Cube, environment,
                new Vector3(-10.25f, 1, 0), new Vector3(0.5f, 2, 20), wallMaterial, true);
            CreatePrimitive("WallEast", PrimitiveType.Cube, environment,
                new Vector3(10.25f, 1, 0), new Vector3(0.5f, 2, 20), wallMaterial, true);

            var player = CreatePlayer(playerMaterial, facingMaterial);
            var prefab = PrefabUtility.SaveAsPrefabAsset(player, PlayerPrefabPath);
            if (prefab == null)
                throw new InvalidOperationException("玩家预制体保存失败。");
            UnityEngine.Object.DestroyImmediate(player);
            player = (GameObject)PrefabUtility.InstantiatePrefab(prefab, scene);
            player.transform.position = new Vector3(0, 0, -5);

            var targets = new GameObject("Targets").transform;
            CreateTarget("TargetLeft", new Vector3(-4, 0, 3), targets, targetMaterial);
            CreateTarget("TargetCenter", new Vector3(0, 0, 5), targets, targetMaterial);
            CreateTarget("TargetRight", new Vector3(4, 0, 3), targets, targetMaterial);

            var light = new GameObject("Directional Light").AddComponent<Light>();
            light.type = LightType.Directional;
            light.intensity = 2;
            light.shadows = LightShadows.Soft;
            light.transform.rotation = Quaternion.Euler(50, -30, 0);
            light.gameObject.AddComponent<UniversalAdditionalLightData>();
            RenderSettings.sun = light;
            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.48f, 0.51f, 0.56f);
            RenderSettings.skybox = null;
            RenderSettings.fog = false;

            var camera = new GameObject("Main Camera").AddComponent<Camera>();
            camera.tag = "MainCamera";
            camera.transform.position = new Vector3(0, 15, -18);
            camera.transform.LookAt(new Vector3(0, 0, 0));
            camera.fieldOfView = 55;
            camera.nearClipPlane = 0.1f;
            camera.farClipPlane = 100;
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color(0.08f, 0.1f, 0.13f);
            camera.gameObject.AddComponent<AudioListener>();
            camera.gameObject.AddComponent<UniversalAdditionalCameraData>();

            AssetDatabase.SaveAssets();
            if (!EditorSceneManager.SaveScene(scene, ScenePath))
                throw new InvalidOperationException("灰盒场景保存失败。");

            Debug.Log($"[Graybox] Created: {ScenePath}");
            CombatSandboxValidation.ValidateAndCapture();
        }

        private static GameObject CreatePlayer(Material material, Material facingMaterial)
        {
            var player = new GameObject("Player");
            player.tag = "Player";
            var controller = player.AddComponent<CharacterController>();
            controller.height = 1.8f;
            controller.radius = 0.35f;
            controller.center = new Vector3(0, 0.9f, 0);
            controller.skinWidth = 0.03f;
            controller.stepOffset = 0.3f;
            controller.slopeLimit = 45;
            controller.minMoveDistance = 0;
            var visual = new GameObject("Visual").transform;
            visual.SetParent(player.transform, false);
            CreatePrimitive("Capsule", PrimitiveType.Capsule, visual,
                new Vector3(0, 0.9f, 0), new Vector3(0.7f, 0.9f, 0.7f), material, false);
            CreatePrimitive("FacingMarker", PrimitiveType.Cube, visual,
                new Vector3(0, 1.15f, 0.36f), new Vector3(0.16f, 0.16f, 0.12f), facingMaterial, false);
            var cameraTarget = new GameObject("CameraTarget").transform;
            cameraTarget.SetParent(player.transform, false);
            cameraTarget.localPosition = new Vector3(0, 1.5f, 0);
            return player;
        }

        private static void CreateTarget(string name, Vector3 position, Transform parent, Material material)
        {
            var target = new GameObject(name);
            target.transform.SetParent(parent, false);
            target.transform.localPosition = position;
            var collider = target.AddComponent<CapsuleCollider>();
            collider.height = 1.8f;
            collider.radius = 0.35f;
            collider.center = new Vector3(0, 0.9f, 0);
            CreatePrimitive("Visual", PrimitiveType.Capsule, target.transform,
                new Vector3(0, 0.9f, 0), new Vector3(0.7f, 0.9f, 0.7f), material, false);
            var aimPoint = new GameObject("AimPoint").transform;
            aimPoint.SetParent(target.transform, false);
            aimPoint.localPosition = new Vector3(0, 1.2f, 0);
        }

        private static GameObject CreatePrimitive(string name, PrimitiveType type, Transform parent,
            Vector3 position, Vector3 scale, Material material, bool collision)
        {
            var instance = GameObject.CreatePrimitive(type);
            instance.name = name;
            instance.transform.SetParent(parent, false);
            instance.transform.localPosition = position;
            instance.transform.localScale = scale;
            instance.GetComponent<Renderer>().sharedMaterial = material;
            if (!collision)
                UnityEngine.Object.DestroyImmediate(instance.GetComponent<Collider>());
            return instance;
        }

        private static Material CreateMaterial(string name, Color color, Shader shader)
        {
            var material = new Material(shader) { name = name };
            material.SetColor("_BaseColor", color);
            material.SetFloat("_Smoothness", 0.15f);
            AssetDatabase.CreateAsset(material, $"{MaterialFolder}/{name}.mat");
            return material;
        }

        private static void RequireUnusedPath(string path)
        {
            if (File.Exists(path) || File.Exists(path + ".meta"))
                throw new InvalidOperationException($"资源路径已存在，停止创建以保留原始资源：{path}");
        }

        private static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path))
                return;
            var parent = path.Substring(0, path.LastIndexOf('/'));
            EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, path.Substring(parent.Length + 1));
        }
    }
}
