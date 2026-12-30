using System;
using System.Linq;
using UnityARPG.Combat;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace UnityARPG.Editor
{
    public static class DodgeContinuationSetup
    {
        [MenuItem("UnityARPG/Combat/Install Dodge Continuation 4C")]
        public static void InstallAndValidate()
        {
            if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
                return;
            var scene = EditorSceneManager.OpenScene(CombatSandboxBuilder.ScenePath, OpenSceneMode.Single);
            Validate(scene, false);
            var data = new SerializedObject(Attacks(scene));
            if (data.FindProperty("dodgeContinuationConfigured").boolValue)
            {
                Debug.Log("[DodgeContinuation] PASS: existing configuration preserved; scene not saved.");
                return;
            }
            // 只写首次接入标记，新字段或已调整的期限按当前值保存，不恢复初值。
            data.FindProperty("dodgeContinuationConfigured").boolValue = true;
            data.ApplyModifiedPropertiesWithoutUndo();
            EditorSceneManager.MarkSceneDirty(scene);
            if (!EditorSceneManager.SaveScene(scene))
                throw new InvalidOperationException("续势参数场景保存失败。");
            Validate(EditorSceneManager.OpenScene(CombatSandboxBuilder.ScenePath, OpenSceneMode.Single));
            Debug.Log("[DodgeContinuation] PASS: configuration saved and scene reloaded.");
        }

        internal static void Validate(Scene scene, bool requireInstalled = true)
        {
            DodgeCancelSetup.Validate(scene);
            var data = new SerializedObject(Attacks(scene));
            var duration = data.FindProperty("dodgeContinuationWindow").floatValue;
            if (!float.IsFinite(duration) || duration < 0
                || (requireInstalled && !data.FindProperty("dodgeContinuationConfigured").boolValue))
                throw new InvalidOperationException("续势期限必须是有限非负值，且需完成场景接入。");
        }

        private static PlayerAttackController Attacks(Scene scene) => scene.GetRootGameObjects()
            .Single(item => item.name == "Player").GetComponent<PlayerAttackController>();
    }
}
