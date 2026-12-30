using System;
using System.Linq;
using Unity.Cinemachine;
using UnityARPG.Cameras;
using UnityARPG.Input;
using UnityARPG.Player;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace UnityARPG.Editor
{
    public static class FreeCameraSetup
    {
        private const string ObstacleLayer = "CameraObstacle";

        [MenuItem("UnityARPG/Camera/Install Camera Obstacles 4B")]
        public static void InstallObstaclesAndValidate()
        {
            if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
                return;
            var scene = EditorSceneManager.OpenScene(CombatSandboxBuilder.ScenePath, OpenSceneMode.Single);
            Validate(scene);
            var follow = Root(scene, "FreeCamera").GetComponent<CinemachineThirdPersonFollow>();
            var obstacles = EnvironmentColliders(scene);
            var layer = LayerMask.NameToLayer(ObstacleLayer);
            // 已配置的层分配作为安装标记，重复执行不恢复默认参数或重新启用用户关闭的功能。
            if (layer >= 0 && obstacles.All(item => item.gameObject.layer == layer))
            {
                ValidateObstacles(scene);
                Debug.Log("[FreeCamera4B] Existing obstacle settings preserved; no assets saved.");
                return;
            }
            if (follow.AvoidObstacles.Enabled || follow.AvoidObstacles.CollisionFilter.value != 1
                || obstacles.Any(item => item.gameObject.layer != 0))
                throw new InvalidOperationException("已有自定义避障或环境层设置，保留配置并停止安装。");

            var settings = new SerializedObject(AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/TagManager.asset")[0]);
            var layers = settings.FindProperty("layers");
            if (layer < 0)
            {
                for (var index = 8; index < layers.arraySize; index++)
                {
                    if (!string.IsNullOrEmpty(layers.GetArrayElementAtIndex(index).stringValue))
                        continue;
                    layer = index;
                    break;
                }
                if (layer < 0)
                    throw new InvalidOperationException("没有可用的用户 Layer，未修改场景或设置。");
                layers.GetArrayElementAtIndex(layer).stringValue = ObstacleLayer;
                settings.ApplyModifiedPropertiesWithoutUndo();
            }

            foreach (var obstacle in obstacles)
                obstacle.gameObject.layer = layer;
            follow.AvoidObstacles.Enabled = true;
            follow.AvoidObstacles.CollisionFilter = 1 << layer;
            follow.AvoidObstacles.IgnoreTag = string.Empty;
            follow.AvoidObstacles.CameraRadius = 0.25f;
            // 收缩立即避让实体表面，离开障碍后再平滑恢复，避免缓慢穿入墙体。
            follow.AvoidObstacles.DampingIntoCollision = 0;
            follow.AvoidObstacles.DampingFromCollision = 0.5f;
            AssetDatabase.SaveAssets();
            EditorSceneManager.MarkSceneDirty(scene);
            if (!EditorSceneManager.SaveScene(scene))
                throw new InvalidOperationException("相机避障场景保存失败。");
            scene = EditorSceneManager.OpenScene(CombatSandboxBuilder.ScenePath, OpenSceneMode.Single);
            Validate(scene);
            ValidateObstacles(scene);
        }

        private static Collider[] EnvironmentColliders(Scene scene)
        {
            var environment = Root(scene, "Environment").transform;
            return new[] { "Ground", "WallNorth", "WallSouth", "WallWest", "WallEast" }
                .Select(name =>
                {
                    var item = environment.Find(name);
                    var collider = item != null ? item.GetComponent<Collider>() : null;
                    if (collider == null || !collider.enabled || collider.isTrigger)
                        throw new InvalidOperationException($"环境缺少有效实体碰撞体：{name}");
                    return collider;
                }).ToArray();
        }

        private static void ValidateObstacles(Scene scene)
        {
            var layer = LayerMask.NameToLayer(ObstacleLayer);
            var follow = Root(scene, "FreeCamera").GetComponent<CinemachineThirdPersonFollow>();
            var settings = follow.AvoidObstacles;
            if (layer < 0 || !settings.Enabled || (settings.CollisionFilter.value & (1 << layer)) == 0
                || EnvironmentColliders(scene).Any(item => item.gameObject.layer != layer))
                throw new InvalidOperationException("相机避障或地面围墙的层配置不完整，未自动覆盖。");
            foreach (var root in new[] { Root(scene, "Player"), Root(scene, "Targets") })
                if (root.GetComponentsInChildren<Collider>(true)
                    .Any(item => (settings.CollisionFilter.value & (1 << item.gameObject.layer)) != 0))
                    throw new InvalidOperationException("相机障碍层包含玩家或目标碰撞体，请检查过滤设置。");
            if (settings.CameraRadius <= 0 || settings.DampingIntoCollision != 0 || settings.DampingFromCollision < 0)
                throw new InvalidOperationException("避障应有正半径、即时收缩和非负恢复阻尼，未自动覆盖参数。");
            Debug.Log("[FreeCamera4B] PASS: scene reloaded; environment mask, character exclusion and obstacle settings verified.");
        }

        [MenuItem("UnityARPG/Camera/Install Free Camera 4A")]
        public static void InstallAndValidate()
        {
            if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
                return;
            var scene = EditorSceneManager.OpenScene(CombatSandboxBuilder.ScenePath, OpenSceneMode.Single);
            if (scene.GetRootGameObjects().Any(item => item.name == "PlayerCameraRig"))
            {
                Validate(scene);
                Debug.Log("[FreeCamera] Existing setup preserved; no assets saved.");
                return;
            }
            var player = Root(scene, "Player");
            var camera = Root(scene, "Main Camera").GetComponent<UnityEngine.Camera>();
            var reader = player.GetComponent<PlayerInputReader>();
            var motor = player.GetComponent<PlayerMotor>();
            var anchor = player.transform.Find("CameraTarget");
            if (reader == null || motor == null || anchor == null)
                throw new InvalidOperationException("请先完成第 3 段玩家控制。");
            if (scene.GetRootGameObjects().Any(item => item.GetComponentInChildren<CinemachineBrain>() != null
                || item.GetComponentInChildren<CinemachineCamera>() != null))
                throw new InvalidOperationException("场景已有其他 Cinemachine 配置，保留原配置并停止安装。");
            var motorData = new SerializedObject(motor);
            var movementReference = motorData.FindProperty("movementReference");
            if (movementReference.objectReferenceValue != null && movementReference.objectReferenceValue != camera.transform)
                throw new InvalidOperationException("移动模块已有自定义参考方向，未覆盖该引用。");

            var brain = camera.gameObject.AddComponent<CinemachineBrain>();
            brain.UpdateMethod = CinemachineBrain.UpdateMethods.ManualUpdate;
            var rig = new GameObject("PlayerCameraRig");
            rig.transform.SetPositionAndRotation(anchor.position, Quaternion.Euler(15, player.transform.eulerAngles.y, 0));
            var controller = rig.AddComponent<PlayerCameraController>();
            var controllerData = new SerializedObject(controller);
            controllerData.FindProperty("input").objectReferenceValue = reader;
            controllerData.FindProperty("trackingTarget").objectReferenceValue = anchor;
            controllerData.FindProperty("brain").objectReferenceValue = brain;
            controllerData.ApplyModifiedPropertiesWithoutUndo();

            var virtualCamera = new GameObject("FreeCamera").AddComponent<CinemachineCamera>();
            virtualCamera.Follow = rig.transform;
            virtualCamera.Lens.FieldOfView = camera.fieldOfView;
            var follow = virtualCamera.gameObject.AddComponent<CinemachineThirdPersonFollow>();
            follow.CameraDistance = 3.5f;
            follow.ShoulderOffset = Vector3.zero;
            follow.VerticalArmLength = 0;
            follow.Damping = new Vector3(0.1f, 0.2f, 0.1f);
            // 4A 只接入基本跟随；碰撞层、近墙和恢复阻尼在 4B 配置与验收。
            follow.AvoidObstacles.Enabled = false;
            movementReference.objectReferenceValue = rig.transform;
            motorData.ApplyModifiedPropertiesWithoutUndo();
            PrefabUtility.RecordPrefabInstancePropertyModifications(motor);
            camera.transform.SetPositionAndRotation(anchor.position - rig.transform.forward * follow.CameraDistance, rig.transform.rotation);
            virtualCamera.transform.SetPositionAndRotation(camera.transform.position, camera.transform.rotation);
            EditorSceneManager.MarkSceneDirty(scene);
            if (!EditorSceneManager.SaveScene(scene))
                throw new InvalidOperationException("相机场景保存失败。");
            scene = EditorSceneManager.OpenScene(CombatSandboxBuilder.ScenePath, OpenSceneMode.Single);
            Validate(scene);
        }

        private static void Validate(Scene scene)
        {
            var rig = Root(scene, "PlayerCameraRig");
            var virtualCamera = Root(scene, "FreeCamera").GetComponent<CinemachineCamera>();
            var brain = Root(scene, "Main Camera").GetComponent<CinemachineBrain>();
            var controller = rig.GetComponent<PlayerCameraController>();
            if (controller == null || virtualCamera == null || brain == null || virtualCamera.Follow != rig.transform
                || brain.UpdateMethod != CinemachineBrain.UpdateMethods.ManualUpdate
                || virtualCamera.GetComponent<CinemachineThirdPersonFollow>() == null)
                throw new InvalidOperationException("自由相机组件或更新方式不完整。");
            var data = new SerializedObject(controller);
            foreach (var field in new[] { "input", "trackingTarget", "brain" })
                if (data.FindProperty(field).objectReferenceValue == null)
                    throw new InvalidOperationException($"相机引用缺失：{field}");
            var motor = new SerializedObject(Root(scene, "Player").GetComponent<PlayerMotor>());
            if (motor.FindProperty("movementReference").objectReferenceValue != rig.transform)
                throw new InvalidOperationException("玩家移动参考未连接到相机方向。");
            Debug.Log("[FreeCamera] PASS: saved scene references and manual camera update verified.");
        }

        private static GameObject Root(Scene scene, string name)
        {
            return scene.GetRootGameObjects().Single(item => item.name == name);
        }
    }
}
