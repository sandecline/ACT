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
    public static class LightComboSetup
    {
        private const string DataFolder = "Assets/_Game/Data/Combat/";
        private const string AnimationFolder = "Assets/_Game/Animations/Graybox/";

        [MenuItem("UnityARPG/Combat/Install Three Light Combo 2B")]
        public static void InstallAndValidate()
        {
            if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
                return;
            var scene = EditorSceneManager.OpenScene(CombatSandboxBuilder.ScenePath, OpenSceneMode.Single);
            var player = scene.GetRootGameObjects().Single(item => item.name == "Player");
            var attacks = player.GetComponent<PlayerAttackController>();
            if (attacks == null || attacks.GetLightAttack(0) == null)
                throw new InvalidOperationException("请先完成 2A 的基础轻击接入。");
            if (attacks.HasLightCombo)
            {
                Validate(scene);
                Debug.Log("[LightCombo] Existing combo preserved; no assets saved.");
                return;
            }
            var visual = player.transform.Find("Visual");
            var animator = visual != null ? visual.GetComponent<Animator>() : null;
            var controller = animator != null ? animator.runtimeAnimatorController as AnimatorController : null;
            if (attacks.GetLightAttack(1) != null || attacks.GetLightAttack(2) != null || controller == null
                || AssetDatabase.GetAssetPath(controller) != AnimationFolder + "PlayerAttack.controller"
                || controller.layers.Length == 0)
                throw new InvalidOperationException("检测到部分连段配置或自定义动画控制器，未覆盖。");
            var machine = controller.layers[0].stateMachine;
            if (!machine.states.Any(item => item.state.name == "Idle" && item.state.motion != null)
                || !machine.states.Any(item => item.state.name == "LightAttack" && item.state.motion != null)
                || machine.states.Any(item => item.state.name == "LightAttack2" || item.state.name == "LightAttack3"))
                throw new InvalidOperationException("原轻击状态缺失或新增状态名冲突，未覆盖。");
            foreach (var name in new[] { "LightAttack2", "LightAttack3" })
                foreach (var path in new[] { DataFolder + name + ".asset", AnimationFolder + name + ".anim" })
                    if (File.Exists(path) || File.Exists(path + ".meta"))
                        throw new InvalidOperationException($"连段资源路径已存在，未覆盖：{path}");

            var second = CreateDefinition(attacks.GetLightAttack(0), "LightAttack2", 0.16f, 0.14f, 0.28f, 12,
                new Vector3(0, 1, 1.1f), new Vector3(1.05f, 0.65f, 0.6f));
            var third = CreateDefinition(attacks.GetLightAttack(0), "LightAttack3", 0.24f, 0.16f, 0.42f, 18,
                new Vector3(0, 1, 1.2f), new Vector3(0.65f, 0.85f, 0.7f));
            AddAnimation(machine, "LightAttack2", new Vector3(0, 70, 0), new Vector3(0, -70, 0));
            AddAnimation(machine, "LightAttack3", new Vector3(-95, -20, -15), new Vector3(55, 25, -15));
            EditorUtility.SetDirty(controller);
            var data = new SerializedObject(attacks);
            data.FindProperty("secondLightAttack").objectReferenceValue = second;
            data.FindProperty("thirdLightAttack").objectReferenceValue = third;
            data.ApplyModifiedPropertiesWithoutUndo();
            AssetDatabase.SaveAssets();
            EditorSceneManager.MarkSceneDirty(scene);
            if (!EditorSceneManager.SaveScene(scene))
                throw new InvalidOperationException("轻击连段场景保存失败。");
            Validate(EditorSceneManager.OpenScene(CombatSandboxBuilder.ScenePath, OpenSceneMode.Single));
        }

        internal static AttackDefinition CreateDefinition(AttackDefinition source, string name,
            float windup, float active, float recovery, float damage, Vector3 center, Vector3 extents)
        {
            var definition = UnityEngine.Object.Instantiate(source);
            definition.name = name;
            var data = new SerializedObject(definition);
            data.FindProperty("windup").floatValue = windup;
            data.FindProperty("active").floatValue = active;
            data.FindProperty("recovery").floatValue = recovery;
            data.FindProperty("damage").floatValue = damage;
            data.FindProperty("hitCenter").vector3Value = center;
            data.FindProperty("hitHalfExtents").vector3Value = extents;
            data.ApplyModifiedPropertiesWithoutUndo();
            AssetDatabase.CreateAsset(definition, DataFolder + name + ".asset");
            return definition;
        }

        private static void AddAnimation(AnimatorStateMachine machine, string name, Vector3 preparation, Vector3 end)
        {
            var clip = BasicAttackSetup.CreateAttackClip(name, preparation, end);
            AssetDatabase.CreateAsset(clip, AnimationFolder + name + ".anim");
            machine.AddState(name).motion = clip;
        }

        private static void Validate(Scene scene)
        {
            var player = scene.GetRootGameObjects().Single(item => item.name == "Player");
            var attacks = player.GetComponent<PlayerAttackController>();
            var visual = player.transform.Find("Visual");
            var animator = visual != null ? visual.GetComponent<Animator>() : null;
            var controller = animator != null ? animator.runtimeAnimatorController as AnimatorController : null;
            if (attacks == null || !attacks.HasLightCombo || attacks.GetLightAttack(0) == null
                || controller == null || animator.applyRootMotion || visual.GetComponentsInChildren<Collider>(true).Length != 0
                || controller.layers.Length == 0 || visual.GetComponent<PlayerAttackPresentation>() == null)
                throw new InvalidOperationException("三段轻击的参数、动画或碰撞分离配置无效。");
            var states = controller.layers[0].stateMachine.states;
            foreach (var name in new[] { "Idle", "LightAttack", "LightAttack2", "LightAttack3" })
                if (!states.Any(item => item.state.name == name && item.state.motion != null))
                    throw new InvalidOperationException($"连段动画状态缺失：{name}");
            Debug.Log("[LightCombo] PASS: scene reloaded; three definitions and animation states verified.");
        }
    }
}
