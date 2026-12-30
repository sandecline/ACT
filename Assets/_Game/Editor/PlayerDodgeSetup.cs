using System;
using System.Linq;
using UnityARPG.Combat;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

namespace UnityARPG.Editor
{
    public static class PlayerDodgeSetup
    {
        [MenuItem("UnityARPG/Combat/Install Ground Dodge 3C1")]
        public static void InstallAndValidate()
        {
            if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
                return;
            var scene = EditorSceneManager.OpenScene(CombatSandboxBuilder.ScenePath, OpenSceneMode.Single);
            PlayerHitSetup.Validate(scene);
            ValidateInput();
            var player = Player(scene);
            if (player.GetComponent<PlayerDodgeController>() != null)
            {
                Validate(scene);
                Debug.Log("[Dodge] Existing dodge configuration preserved; no assets saved.");
                return;
            }
            player.AddComponent<PlayerDodgeController>();
            AssetDatabase.SaveAssets();
            EditorSceneManager.MarkSceneDirty(scene);
            if (!EditorSceneManager.SaveScene(scene))
                throw new InvalidOperationException("玩家闪避场景保存失败。");
            Validate(EditorSceneManager.OpenScene(CombatSandboxBuilder.ScenePath, OpenSceneMode.Single));
        }

        [MenuItem("UnityARPG/Combat/Install Dodge Invulnerability 3C2")]
        public static void InstallInvulnerabilityAndValidate()
        {
            if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
                return;
            var scene = EditorSceneManager.OpenScene(CombatSandboxBuilder.ScenePath, OpenSceneMode.Single);
            Validate(scene);
            // 将新增窗口字段写入场景；保留已存在的数值，不恢复默认值。
            EditorSceneManager.MarkSceneDirty(scene);
            if (!EditorSceneManager.SaveScene(scene))
                throw new InvalidOperationException("闪避无敌窗口保存失败。");
            Validate(EditorSceneManager.OpenScene(CombatSandboxBuilder.ScenePath, OpenSceneMode.Single));
            Debug.Log("[DodgeInvulnerability] PASS: window settings saved and reloaded; existing values preserved.");
        }

        internal static void Validate(Scene scene)
        {
            PlayerHitSetup.Validate(scene);
            ValidateInput();
            var dodge = Player(scene).GetComponent<PlayerDodgeController>();
            if (dodge == null || dodge.Distance <= 0 || dodge.MoveDuration <= 0)
                throw new InvalidOperationException("玩家闪避组件或位移参数检查失败。");
            var settings = new SerializedObject(dodge);
            var start = settings.FindProperty("invulnerabilityStart").floatValue;
            var end = settings.FindProperty("invulnerabilityEnd").floatValue;
            if (!float.IsFinite(start) || !float.IsFinite(end) || start < 0 || end < start || end > dodge.MoveDuration)
                throw new InvalidOperationException("闪避无敌窗口必须位于移动阶段内，结束不得早于开始。");
            Debug.Log("[Dodge] PASS: scene reloaded; ground dodge and existing input action verified.");
        }

        private static void ValidateInput()
        {
            var actions = AssetDatabase.LoadAssetAtPath<InputActionAsset>("Assets/_Game/Input/PlayerControls.inputactions");
            var dodge = actions != null ? actions.FindAction("Gameplay/Dodge", false) : null;
            if (dodge == null || dodge.type != InputActionType.Button || dodge.bindings.Count == 0)
                throw new InvalidOperationException("现有 Dodge 输入动作缺失或类型不正确，未覆盖按键配置。");
        }

        private static GameObject Player(Scene scene) => scene.GetRootGameObjects().Single(item => item.name == "Player");
    }
}
