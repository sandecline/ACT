using System;
using System.IO;
using System.Linq;
using UnityARPG.Combat;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace UnityARPG.Editor
{
    public static class HeavyAttackSetup
    {
        private const string DefinitionPath = "Assets/_Game/Data/Combat/HeavyAttack.asset";
        private const string ClipPath = "Assets/_Game/Animations/Graybox/HeavyAttack.anim";
        private const string ControllerPath = "Assets/_Game/Animations/Graybox/PlayerAttack.controller";

        [MenuItem("UnityARPG/Combat/Install Normal Heavy Attack 2C1")]
        public static void InstallAndValidate()
        {
            if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
                return;
            var scene = EditorSceneManager.OpenScene(CombatSandboxBuilder.ScenePath, OpenSceneMode.Single);
            var player = scene.GetRootGameObjects().Single(item => item.name == "Player");
            var attacks = player.GetComponent<PlayerAttackController>();
            if (attacks == null || !attacks.HasLightCombo || attacks.GetLightAttack(0) == null)
                throw new InvalidOperationException("请先完成 2B 的三段轻击。");
            if (attacks.HeavyDefinition != null)
            {
                Validate(scene);
                Debug.Log("[HeavyAttack] Existing heavy configuration preserved; no assets saved.");
                return;
            }
            var visual = player.transform.Find("Visual");
            var animator = visual != null ? visual.GetComponent<Animator>() : null;
            var pivot = visual != null ? visual.Find("WeaponPivot") : null;
            var controller = animator != null ? animator.runtimeAnimatorController as AnimatorController : null;
            if (controller == null || AssetDatabase.GetAssetPath(controller) != ControllerPath
                || controller.layers.Length == 0 || animator.applyRootMotion || pivot == null
                || visual.GetComponent<PlayerAttackPresentation>() == null
                || visual.GetComponentsInChildren<Collider>(true).Length != 0)
                throw new InvalidOperationException("现有灰盒动画或显示结构不符合接入条件，未覆盖。");
            var machine = controller.layers[0].stateMachine;
            foreach (var name in new[] { "Idle", "LightAttack", "LightAttack2", "LightAttack3" })
                if (!machine.states.Any(item => item.state.name == name && item.state.motion != null))
                    throw new InvalidOperationException($"现有动画状态缺失：{name}");
            if (machine.states.Any(item => item.state.name == "HeavyAttack"))
                throw new InvalidOperationException("重击状态名已存在，未覆盖。");
            foreach (var path in new[] { DefinitionPath, ClipPath })
                if (File.Exists(path) || File.Exists(path + ".meta"))
                    throw new InvalidOperationException($"重击资源路径已存在，未覆盖：{path}");

            var definition = LightComboSetup.CreateDefinition(attacks.GetLightAttack(0), "HeavyAttack",
                0.32f, 0.14f, 0.46f, 22, new Vector3(0, 1, 1.55f), new Vector3(0.35f, 0.55f, 1));
            var clip = BasicAttackSetup.CreateAttackClip("HeavyAttack", Vector3.zero, Vector3.zero);
            var rest = pivot.localPosition;
            for (var axis = 0; axis < 3; axis++)
            {
                var pull = rest[axis] - (axis == 2 ? 0.25f : 0);
                var thrust = rest[axis] + (axis == 2 ? 0.75f : 0);
                var curve = new AnimationCurve(new Keyframe(0, rest[axis]), new Keyframe(1f / 3, pull),
                    new Keyframe(2f / 3, thrust), new Keyframe(1, rest[axis]));
                for (var key = 0; key < curve.length; key++)
                {
                    AnimationUtility.SetKeyLeftTangentMode(curve, key, AnimationUtility.TangentMode.Linear);
                    AnimationUtility.SetKeyRightTangentMode(curve, key, AnimationUtility.TangentMode.Linear);
                }
                clip.SetCurve("WeaponPivot", typeof(Transform), "localPosition." + "xyz"[axis], curve);
            }
            AssetDatabase.CreateAsset(clip, ClipPath);
            machine.AddState("HeavyAttack").motion = clip;
            EditorUtility.SetDirty(controller);
            var data = new SerializedObject(attacks);
            data.FindProperty("heavyAttack").objectReferenceValue = definition;
            data.ApplyModifiedPropertiesWithoutUndo();
            AssetDatabase.SaveAssets();
            EditorSceneManager.MarkSceneDirty(scene);
            if (!EditorSceneManager.SaveScene(scene))
                throw new InvalidOperationException("普通重击场景保存失败。");
            Validate(EditorSceneManager.OpenScene(CombatSandboxBuilder.ScenePath, OpenSceneMode.Single));
        }

        private static void Validate(Scene scene)
        {
            var player = scene.GetRootGameObjects().Single(item => item.name == "Player");
            var attacks = player.GetComponent<PlayerAttackController>();
            var visual = player.transform.Find("Visual");
            var animator = visual != null ? visual.GetComponent<Animator>() : null;
            var controller = animator != null ? animator.runtimeAnimatorController as AnimatorController : null;
            if (attacks == null || attacks.HeavyDefinition == null || !attacks.HasLightCombo
                || controller == null || controller.layers.Length == 0 || animator.applyRootMotion
                || visual.Find("WeaponPivot/Blade") == null || visual.GetComponent<PlayerAttackPresentation>() == null
                || visual.GetComponentsInChildren<Collider>(true).Length != 0)
                throw new InvalidOperationException("普通重击引用或显示碰撞分离检查失败。");
            var states = controller.layers[0].stateMachine.states;
            foreach (var name in new[] { "Idle", "LightAttack", "LightAttack2", "LightAttack3", "HeavyAttack" })
                if (!states.Any(item => item.state.name == name && item.state.motion != null))
                    throw new InvalidOperationException($"攻击动画状态缺失：{name}");
            var clip = states.Single(item => item.state.name == "HeavyAttack").state.motion as AnimationClip;
            if (clip == null || !AnimationUtility.GetCurveBindings(clip).Any(binding => binding.path == "WeaponPivot"
                && binding.type == typeof(Transform) && binding.propertyName.Contains("Position") && binding.propertyName.EndsWith(".z")))
                throw new InvalidOperationException("重击动画缺少武器突刺位置曲线。");
            Debug.Log("[HeavyAttack] PASS: scene reloaded; heavy definition, thrust animation and light references verified.");
        }
    }
}
