using System;
using System.Linq;
using UnityARPG.Cameras;
using UnityARPG.Combat;
using UnityARPG.Input;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace UnityARPG.Editor
{
    public static class TargetLockSetup
    {
        [MenuItem("UnityARPG/Combat/Install Target Lock")]
        public static void InstallAndValidate()
        {
            if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
                return;
            var scene = EditorSceneManager.OpenScene(CombatSandboxBuilder.ScenePath, OpenSceneMode.Single);
            var player = Root(scene, "Player");
            var camera = Root(scene, "Main Camera").GetComponent<UnityEngine.Camera>();
            var controller = Root(scene, "PlayerCameraRig").GetComponent<PlayerCameraController>();
            var targets = Targets(scene);
            if (camera == null || controller == null || player.GetComponent<PlayerInputReader>() == null
                || targets.Any(item => item.Find("AimPoint") == null))
                throw new InvalidOperationException("锁定安装需要完整的玩家、自由相机和目标瞄准点。");
            var cameraData = new SerializedObject(controller);
            if (player.GetComponent<TargetLockController>() != null
                || targets.Any(item => item.GetComponent<LockableTarget>() != null)
                || cameraData.FindProperty("targetLock").objectReferenceValue != null)
            {
                Validate(scene);
                Debug.Log("[TargetLock] Existing settings preserved; no assets saved.");
                return;
            }

            var targetLock = player.AddComponent<TargetLockController>();
            var lockData = new SerializedObject(targetLock);
            lockData.FindProperty("viewCamera").objectReferenceValue = camera;
            lockData.ApplyModifiedPropertiesWithoutUndo();
            cameraData.FindProperty("targetLock").objectReferenceValue = targetLock;
            cameraData.ApplyModifiedPropertiesWithoutUndo();
            foreach (var target in targets)
            {
                var data = new SerializedObject(target.gameObject.AddComponent<LockableTarget>());
                data.FindProperty("aimPoint").objectReferenceValue = target.Find("AimPoint");
                data.ApplyModifiedPropertiesWithoutUndo();
            }
            EditorSceneManager.MarkSceneDirty(scene);
            if (!EditorSceneManager.SaveScene(scene))
                throw new InvalidOperationException("锁定场景保存失败。");
            scene = EditorSceneManager.OpenScene(CombatSandboxBuilder.ScenePath, OpenSceneMode.Single);
            Validate(scene);
        }

        private static void Validate(Scene scene)
        {
            var targetLock = Root(scene, "Player").GetComponent<TargetLockController>();
            var controller = Root(scene, "PlayerCameraRig").GetComponent<PlayerCameraController>();
            if (targetLock == null || controller == null
                || new SerializedObject(controller).FindProperty("targetLock").objectReferenceValue != targetLock
                || new SerializedObject(targetLock).FindProperty("viewCamera").objectReferenceValue
                    != Root(scene, "Main Camera").GetComponent<UnityEngine.Camera>())
                throw new InvalidOperationException("锁定控制或相机引用不完整，保留原配置。");
            foreach (var target in Targets(scene))
            {
                var component = target.GetComponent<LockableTarget>();
                if (component == null || new SerializedObject(component).FindProperty("aimPoint").objectReferenceValue
                    != target.Find("AimPoint"))
                    throw new InvalidOperationException($"目标瞄准点引用缺失或自定义：{target.name}，未覆盖。");
            }
            Debug.Log("[TargetLock] PASS: saved scene reloaded; player, camera and three aim points verified.");
        }

        private static Transform[] Targets(Scene scene)
        {
            var root = Root(scene, "Targets").transform;
            return new[] { "TargetLeft", "TargetCenter", "TargetRight" }.Select(name =>
            {
                var target = root.Find(name);
                if (target == null)
                    throw new InvalidOperationException($"灰盒目标缺失：{name}");
                return target;
            }).ToArray();
        }

        private static GameObject Root(Scene scene, string name)
            => scene.GetRootGameObjects().Single(item => item.name == name);
    }
}
