using System;
using System.Linq;
using UnityARPG.Combat;
using UnityARPG.Input;
using UnityARPG.Player;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

namespace UnityARPG.Editor
{
    public static class HealthSetup
    {
        private const string InputPath = "Assets/_Game/Input/PlayerControls.inputactions";
        private const string ResetName = "CombatSandboxReset";

        [MenuItem("UnityARPG/Combat/Install Health And Reset 3A")]
        public static void InstallAndValidate()
        {
            if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
                return;
            var scene = EditorSceneManager.OpenScene(CombatSandboxBuilder.ScenePath, OpenSceneMode.Single);
            ChargedHeavySetup.Validate(scene);
            var player = Root(scene, "Player");
            var targets = Root(scene, "Targets").transform.Cast<Transform>().Select(item => item.gameObject).ToArray();
            var actors = targets.Append(player).ToArray();
            var actions = AssetDatabase.LoadAssetAtPath<InputActionAsset>(InputPath);
            var heal = actions != null ? actions.FindAction("Gameplay/Heal", false) : null;
            var resetRoots = scene.GetRootGameObjects().Where(item => item.name == ResetName).ToArray();
            if (resetRoots.Length == 1 && heal != null && actors.All(item => item.GetComponent<ActorLifeState>() != null))
            {
                Validate(scene);
                Debug.Log("[Health] Existing health and reset configuration preserved; no assets saved.");
                return;
            }
            if (targets.Length != 3 || actions == null || actions.FindActionMap("Control", false) == null
                || heal == null || resetRoots.Length != 0 || player.GetComponent<DamageReceiver>() != null
                || player.GetComponent<ActorHealth>() != null
                || actors.Any(item => item.GetComponent<ActorLifeState>() != null
                    || item.transform.Find("Visual") == null)
                || targets.Any(item => item.GetComponent<DamageReceiver>() == null || item.GetComponent<TargetHitFeedback>() == null)
                || player.GetComponent<PlayerInputReader>() == null || DeathBehaviours(player).Any(item => item == null)
                || heal.bindings.Count != 1)
                throw new InvalidOperationException("生命或输入配置不完整，或存在部分安装/自定义 R 绑定，未覆盖。请检查现有配置。");
            if (!EditorBuildSettings.scenes.Any(item => item.enabled && item.path == scene.path))
                throw new InvalidOperationException("CombatSandbox 未加入启用的构建场景，无法接入战斗重置。");

            foreach (var actor in actors)
            {
                // Unity 可能已为已有 DamageReceiver 补入 RequireComponent 依赖，保留该组件及其参数。
                if (actor.GetComponent<ActorHealth>() == null)
                    actor.AddComponent<ActorHealth>();
                if (actor == player)
                    actor.AddComponent<DamageReceiver>();
                var life = new SerializedObject(actor.AddComponent<ActorLifeState>());
                life.FindProperty("visual").objectReferenceValue = actor.transform.Find("Visual").gameObject;
                var behaviours = actor == player ? DeathBehaviours(player) : new Behaviour[] { actor.GetComponent<TargetHitFeedback>() };
                var disabled = life.FindProperty("disableOnDeath");
                disabled.arraySize = behaviours.Length;
                for (var index = 0; index < behaviours.Length; index++)
                    disabled.GetArrayElementAtIndex(index).objectReferenceValue = behaviours[index];
                life.ApplyModifiedPropertiesWithoutUndo();
            }
            var resetData = new SerializedObject(new GameObject(ResetName).AddComponent<CombatSandboxReset>());
            resetData.FindProperty("input").objectReferenceValue = player.GetComponent<PlayerInputReader>();
            resetData.ApplyModifiedPropertiesWithoutUndo();
            AssetDatabase.SaveAssets();
            EditorSceneManager.MarkSceneDirty(scene);
            if (!EditorSceneManager.SaveScene(scene))
                throw new InvalidOperationException("生命与重置场景保存失败。");
            Validate(EditorSceneManager.OpenScene(CombatSandboxBuilder.ScenePath, OpenSceneMode.Single));
        }

        internal static void Validate(Scene scene)
        {
            ChargedHeavySetup.Validate(scene);
            var player = Root(scene, "Player");
            var targets = Root(scene, "Targets").transform.Cast<Transform>().Select(item => item.gameObject).ToArray();
            if (targets.Length != 3)
                throw new InvalidOperationException("预期三个灰盒目标。");
            foreach (var actor in targets.Append(player))
            {
                var health = actor.GetComponent<ActorHealth>();
                var state = actor.GetComponent<ActorLifeState>();
                var visual = actor.transform.Find("Visual");
                if (health == null || health.Maximum <= 0 || state == null || actor.GetComponent<DamageReceiver>() == null
                    || visual == null || visual.GetComponentsInChildren<Collider>(true).Length != 0)
                    throw new InvalidOperationException($"生命或显示碰撞分离配置缺失：{actor.name}");
                var data = new SerializedObject(state);
                var expected = actor == player ? DeathBehaviours(player) : new Behaviour[] { actor.GetComponent<TargetHitFeedback>() };
                var disabled = data.FindProperty("disableOnDeath");
                if (data.FindProperty("visual").objectReferenceValue != visual.gameObject || disabled.arraySize != expected.Length)
                    throw new InvalidOperationException($"死亡状态引用不正确：{actor.name}");
                for (var index = 0; index < expected.Length; index++)
                    if (expected[index] == null || disabled.GetArrayElementAtIndex(index).objectReferenceValue != expected[index])
                        throw new InvalidOperationException($"死亡停用组件引用不正确：{actor.name}");
            }
            var reset = Root(scene, ResetName).GetComponent<CombatSandboxReset>();
            var action = AssetDatabase.LoadAssetAtPath<InputActionAsset>(InputPath).FindAction("Gameplay/Heal", false);
            if (reset == null || new SerializedObject(reset).FindProperty("input").objectReferenceValue != player.GetComponent<PlayerInputReader>()
                || action == null || action.type != InputActionType.Button || action.bindings.Count == 0
                || !EditorBuildSettings.scenes.Any(item => item.enabled && item.path == scene.path))
                throw new InvalidOperationException("战斗重置或输入引用检查失败。");
            Debug.Log("[Health] PASS: scene reloaded; four health/life receivers, death references and healing action verified.");
        }

        private static Behaviour[] DeathBehaviours(GameObject player) => new Behaviour[]
        {
            player.GetComponent<PlayerAttackController>(), player.GetComponent<PlayerMotor>(), player.GetComponent<TargetLockController>()
        };

        private static GameObject Root(Scene scene, string name) => scene.GetRootGameObjects().Single(item => item.name == name);
    }
}
