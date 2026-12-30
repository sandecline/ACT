using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

namespace UnityARPG.Editor
{
    public static class CombatSandboxValidation
    {
        [MenuItem("UnityARPG/Graybox/Validate CombatSandbox")]
        public static void ValidateAndCapture()
        {
            if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
                return;
            var scene = EditorSceneManager.OpenScene(CombatSandboxBuilder.ScenePath, OpenSceneMode.Single);
            Validate(scene);
            // 再次从磁盘加载，验证资产引用确实已持久化；不保存任何检查过程的状态。
            scene = EditorSceneManager.OpenScene(CombatSandboxBuilder.ScenePath, OpenSceneMode.Single);
            Validate(scene);
            CaptureEvidence(FindRoot(scene, "Main Camera").GetComponent<Camera>());
            Debug.Log("[Graybox] PASS: scene reopened twice; references, prefab, colliders and physics raycasts verified.");
        }

        private static void Validate(Scene scene)
        {
            var player = FindRoot(scene, "Player");
            var controller = player.GetComponent<CharacterController>();
            Require(controller != null && controller.enabled, "玩家缺少启用的 CharacterController。");
            Require(player.GetComponentsInChildren<Collider>(true).Length == 1, "玩家存在重复碰撞体。");
            Require(player.GetComponentsInChildren<Rigidbody>(true).Length == 0, "玩家不应使用 Rigidbody。");
            Require(player.transform.Find("Visual/Capsule") != null, "缺少玩家占位模型。");
            Require(player.transform.Find("CameraTarget") != null, "缺少相机跟踪点。");
            Require(PrefabUtility.GetPrefabAssetPathOfNearestInstanceRoot(player) == CombatSandboxBuilder.PlayerPrefabPath,
                "玩家预制体引用丢失。");
            Require(Mathf.Abs(controller.height - 1.8f) < 0.001f && Mathf.Abs(controller.radius - 0.35f) < 0.001f,
                "角色碰撞体不符合灰盒基线。");

            var environment = FindRoot(scene, "Environment").transform;
            var ground = environment.Find("Ground").GetComponent<BoxCollider>();
            Require(ground != null && ground.enabled && !ground.isTrigger, "缺少地面实体碰撞体。");
            Require(Mathf.Abs(ground.bounds.size.x - 20) < 0.01f && Mathf.Abs(ground.bounds.size.z - 20) < 0.01f,
                "场地尺寸不符合 20×20 米基线。");
            Require(environment.GetComponentsInChildren<Collider>().Length == 5, "场地需要地面及四面围墙碰撞体。");

            var targets = FindRoot(scene, "Targets").transform;
            Require(targets.childCount == 3, "场景必须包含三个静止目标。");
            foreach (Transform target in targets)
            {
                Require(target.GetComponent<CapsuleCollider>() != null, "目标根对象缺少碰撞体。");
                Require(target.GetComponentsInChildren<Collider>(true).Length == 1, "目标存在重复碰撞体。");
                Require(target.Find("AimPoint") != null, "目标缺少瞄准点。");
            }

            var camera = FindRoot(scene, "Main Camera").GetComponent<Camera>();
            Require(camera != null && camera.enabled && camera.CompareTag("MainCamera"), "缺少主相机。");
            Require(scene.GetRootGameObjects().Sum(root => root.GetComponentsInChildren<AudioListener>().Length) == 1,
                "场景需要唯一的 AudioListener。");
            Require(RenderSettings.sun != null && RenderSettings.sun.type == LightType.Directional, "缺少主方向光。");

            foreach (var root in scene.GetRootGameObjects())
            foreach (var transform in root.GetComponentsInChildren<Transform>(true))
            {
                Require(GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(transform.gameObject) == 0,
                    $"存在丢失脚本：{transform.name}");
                foreach (var renderer in transform.GetComponents<Renderer>())
                foreach (var material in renderer.sharedMaterials)
                    Require(material != null && material.shader != null && material.shader.isSupported,
                        $"材质或 Shader 无效：{transform.name}");

                foreach (var component in transform.GetComponents<Component>())
                {
                    var properties = new SerializedObject(component).GetIterator();
                    while (properties.Next(true))
                        if (properties.propertyType == SerializedPropertyType.ObjectReference)
                            Require(properties.objectReferenceValue != null || properties.objectReferenceInstanceIDValue == 0,
                                $"序列化引用丢失：{transform.name}/{properties.propertyPath}");
                }
            }

            Physics.SyncTransforms();
            Require(Physics.Raycast(new Vector3(2, 3, -3), Vector3.down, out var groundHit, 5)
                && groundHit.collider == ground, "地面射线未命中正确碰撞体。");
            CheckWall(environment, "WallNorth", Vector3.forward);
            CheckWall(environment, "WallSouth", Vector3.back);
            CheckWall(environment, "WallWest", Vector3.left);
            CheckWall(environment, "WallEast", Vector3.right);
            foreach (Transform target in targets)
            {
                var point = target.Find("AimPoint").position;
                var origin = point + Vector3.back * 2;
                Require(Physics.Raycast(origin, Vector3.forward, out var hit, 3)
                    && hit.collider.gameObject == target.gameObject, $"目标碰撞体射线检查失败：{target.name}");
                var viewport = camera.WorldToViewportPoint(point);
                Require(viewport.z > 0 && viewport.x > 0 && viewport.x < 1 && viewport.y > 0 && viewport.y < 1,
                    $"目标不在基础相机画面内：{target.name}");
            }
            Debug.Log("[Graybox] Validated: 20x20 ground, 4 walls, 1 player controller, 3 static targets, 8 physics probes.");
        }

        private static void CheckWall(Transform environment, string name, Vector3 direction)
        {
            // 绕开角色与目标的位置，检查场地内侧到围墙的实体碰撞。
            var origin = new Vector3(2, 1, -3);
            var wall = environment.Find(name).GetComponent<BoxCollider>();
            Require(wall != null && !wall.isTrigger && wall.enabled, $"围墙实体碰撞体无效：{name}");
            Require(Physics.Raycast(origin, direction, out var hit, 25) && hit.collider == wall,
                $"围墙射线检查失败：{name}");
        }

        private static void CaptureEvidence(Camera camera)
        {
            var path = Path.GetFullPath("Docs/Evidence/CombatSandbox-Stage2.png");
            if (File.Exists(path))
            {
                Debug.Log("[Graybox] Existing evidence preserved; capture skipped.");
                return;
            }

            var texture = new RenderTexture(1920, 1080, 24);
            var image = new Texture2D(1920, 1080, TextureFormat.RGB24, false);
            var previousActive = RenderTexture.active;
            var previousAspect = camera.aspect;
            try
            {
                texture.Create();
                camera.aspect = 1920f / 1080;
                // 由实际 URP 场景渲染取得证据，不生成或拼接模拟运行画面。
                RenderPipeline.SubmitRenderRequest(camera,
                    new UniversalRenderPipeline.SingleCameraRequest { destination = texture });
                RenderTexture.active = texture;
                image.ReadPixels(new Rect(0, 0, 1920, 1080), 0, 0);
                image.Apply();
                Directory.CreateDirectory(Path.GetDirectoryName(path));
                File.WriteAllBytes(path, image.EncodeToPNG());
                Debug.Log($"[Graybox] Render evidence captured: {path}");
            }
            finally
            {
                camera.aspect = previousAspect;
                RenderTexture.active = previousActive;
                texture.Release();
                UnityEngine.Object.DestroyImmediate(texture);
                UnityEngine.Object.DestroyImmediate(image);
            }
        }

        private static GameObject FindRoot(Scene scene, string name)
        {
            var root = scene.GetRootGameObjects().FirstOrDefault(item => item.name == name);
            Require(root != null, $"场景缺少根对象：{name}");
            return root;
        }

        private static void Require(bool condition, string message)
        {
            if (!condition)
                throw new InvalidOperationException(message);
        }
    }
}
