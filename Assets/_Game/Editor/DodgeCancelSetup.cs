using System;
using System.Linq;
using UnityARPG.Combat;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace UnityARPG.Editor
{
    public static class DodgeCancelSetup
    {
        [MenuItem("UnityARPG/Combat/Install Dodge Cancel 4B")]
        public static void InstallAndValidate()
        {
            if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
                return;
            var scene = EditorSceneManager.OpenScene(CombatSandboxBuilder.ScenePath, OpenSceneMode.Single);
            PlayerDodgeSetup.Validate(scene);
            var definitions = Definitions(scene);
            // 先检查全部资产，避免发现部分自定义配置时已改动其他招式。
            foreach (var definition in definitions)
            {
                var data = new SerializedObject(definition);
                ValidateSettings(data, false);
                if (!data.FindProperty("dodgeCancelConfigured").boolValue
                    && (data.FindProperty("dodgeCancelEnabled").boolValue
                        || data.FindProperty("dodgeCancelRecoveryStart").floatValue != 0.5f))
                    throw new InvalidOperationException($"未安装的招式已有自定义取消参数，未覆盖：{definition.name}");
            }
            var installed = 0;
            foreach (var definition in definitions)
            {
                var data = new SerializedObject(definition);
                if (data.FindProperty("dodgeCancelConfigured").boolValue)
                    continue;
                data.FindProperty("dodgeCancelEnabled").boolValue = true;
                data.FindProperty("dodgeCancelConfigured").boolValue = true;
                data.ApplyModifiedPropertiesWithoutUndo();
                AssetDatabase.SaveAssetIfDirty(definition);
                AssetDatabase.ImportAsset(AssetDatabase.GetAssetPath(definition), ImportAssetOptions.ForceUpdate);
                installed++;
            }
            Validate(EditorSceneManager.OpenScene(CombatSandboxBuilder.ScenePath, OpenSceneMode.Single));
            Debug.Log($"[DodgeCancel] PASS: installed {installed} definitions; existing settings preserved; scene not saved.");
        }

        internal static void Validate(Scene scene)
        {
            PlayerDodgeSetup.Validate(scene);
            foreach (var definition in Definitions(scene))
                ValidateSettings(new SerializedObject(definition), true);
        }

        private static AttackDefinition[] Definitions(Scene scene)
        {
            var player = scene.GetRootGameObjects().Single(item => item.name == "Player");
            var attacks = player.GetComponent<PlayerAttackController>();
            var definitions = new[] { attacks.GetLightAttack(0), attacks.GetLightAttack(1),
                attacks.GetLightAttack(2), attacks.HeavyDefinition, attacks.ChargedHeavyDefinition };
            var names = new[] { "LightAttack1", "LightAttack2", "LightAttack3", "HeavyAttack", "ChargedHeavyAttack" };
            for (var index = 0; index < definitions.Length; index++)
                if (definitions[index] == null || AssetDatabase.GetAssetPath(definitions[index])
                    != $"Assets/_Game/Data/Combat/{names[index]}.asset")
                    throw new InvalidOperationException("玩家招式引用与既定资产不一致，未改动自定义资源。");
            return definitions;
        }

        private static void ValidateSettings(SerializedObject data, bool requireInstalled)
        {
            var ratio = data.FindProperty("dodgeCancelRecoveryStart").floatValue;
            if (!float.IsFinite(ratio) || ratio < 0 || ratio > 1
                || (requireInstalled && !data.FindProperty("dodgeCancelConfigured").boolValue))
                throw new InvalidOperationException($"取消参数未接入或比例不在 [0, 1]：{data.targetObject.name}");
        }
    }
}
