using System;
using System.Linq;
using UnityARPG.Combat;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace UnityARPG.Editor
{
    public static class PlayerHitSetup
    {
        [MenuItem("UnityARPG/Combat/Install Player Hit Reaction 3B2")]
        public static void InstallAndValidate()
        {
            if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
                return;
            var scene = EditorSceneManager.OpenScene(CombatSandboxBuilder.ScenePath, OpenSceneMode.Single);
            EnemyAttackSetup.Validate(scene);
            var player = Player(scene);
            if (player.GetComponent<PlayerHitReaction>() != null && player.GetComponent<TargetHitFeedback>() != null)
            {
                Validate(scene);
                Debug.Log("[PlayerHit] Existing hit reaction preserved; no assets saved.");
                return;
            }
            var capsule = player.transform.Find("Visual/Capsule");
            var renderer = capsule != null ? capsule.GetComponent<Renderer>() : null;
            if (player.GetComponent<PlayerHitReaction>() != null || player.GetComponent<TargetHitFeedback>() != null
                || renderer == null || renderer.sharedMaterial == null)
                throw new InvalidOperationException("玩家受击配置不完整或已有部分配置，未覆盖。");
            player.AddComponent<PlayerHitReaction>();
            var feedback = new SerializedObject(player.AddComponent<TargetHitFeedback>());
            feedback.FindProperty("visual").objectReferenceValue = renderer;
            feedback.FindProperty("flashColor").colorValue = new Color(1, 0.25f, 0.25f);
            feedback.FindProperty("flashDuration").floatValue = 0.15f;
            feedback.ApplyModifiedPropertiesWithoutUndo();
            AssetDatabase.SaveAssets();
            EditorSceneManager.MarkSceneDirty(scene);
            if (!EditorSceneManager.SaveScene(scene))
                throw new InvalidOperationException("玩家受击场景保存失败。");
            Validate(EditorSceneManager.OpenScene(CombatSandboxBuilder.ScenePath, OpenSceneMode.Single));
        }

        internal static void Validate(Scene scene)
        {
            EnemyAttackSetup.Validate(scene);
            var player = Player(scene);
            var reaction = player.GetComponent<PlayerHitReaction>();
            var feedback = player.GetComponent<TargetHitFeedback>();
            var renderer = player.transform.Find("Visual/Capsule").GetComponent<Renderer>();
            if (reaction == null || reaction.StunDuration <= 0 || feedback == null || renderer == null
                || new SerializedObject(feedback).FindProperty("visual").objectReferenceValue != renderer)
                throw new InvalidOperationException("玩家受击时长或闪色显示引用检查失败。");
            Debug.Log("[PlayerHit] PASS: scene reloaded; player stun and shared hit feedback verified.");
        }

        private static GameObject Player(Scene scene) => scene.GetRootGameObjects().Single(item => item.name == "Player");
    }
}
