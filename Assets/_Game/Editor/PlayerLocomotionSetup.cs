using System;
using System.IO;
using System.Linq;
using System.Text;
using UnityARPG.Input;
using UnityARPG.Player;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.InputSystem;

namespace UnityARPG.Editor
{
    public static class PlayerLocomotionSetup
    {
        public const string ActionsPath = "Assets/_Game/Input/PlayerControls.inputactions";

        [MenuItem("UnityARPG/Player/Install Input and Movement")]
        public static void InstallAndValidate()
        {
            if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
                return;
            if (!File.Exists(CombatSandboxBuilder.ScenePath) || !File.Exists(CombatSandboxBuilder.PlayerPrefabPath))
                throw new InvalidOperationException("请先完成第 2 段灰盒场景。");

            var actions = CreateActionsIfMissing();
            var root = PrefabUtility.LoadPrefabContents(CombatSandboxBuilder.PlayerPrefabPath);
            try
            {
                var changed = false;
                var reader = root.GetComponent<PlayerInputReader>();
                if (reader == null)
                {
                    reader = root.AddComponent<PlayerInputReader>();
                    changed = true;
                }
                var serialized = new SerializedObject(reader);
                var assetField = serialized.FindProperty("actions");
                if (assetField.objectReferenceValue == null)
                {
                    assetField.objectReferenceValue = actions;
                    serialized.ApplyModifiedPropertiesWithoutUndo();
                    changed = true;
                }
                else if (assetField.objectReferenceValue != actions)
                    throw new InvalidOperationException("玩家已绑定其他输入资源，保留原配置并停止安装。");

                if (root.GetComponent<PlayerMotor>() == null)
                {
                    root.AddComponent<PlayerMotor>();
                    changed = true;
                }
                if (changed)
                    PrefabUtility.SaveAsPrefabAsset(root, CombatSandboxBuilder.PlayerPrefabPath);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }

            var scene = EditorSceneManager.OpenScene(CombatSandboxBuilder.ScenePath, OpenSceneMode.Single);
            var player = scene.GetRootGameObjects().Single(item => item.name == "Player");
            var camera = scene.GetRootGameObjects().Single(item => item.name == "Main Camera");
            var motor = new SerializedObject(player.GetComponent<PlayerMotor>());
            var reference = motor.FindProperty("movementReference");
            if (reference.objectReferenceValue == null)
            {
                reference.objectReferenceValue = camera.transform;
                motor.ApplyModifiedPropertiesWithoutUndo();
                PrefabUtility.RecordPrefabInstancePropertyModifications(player.GetComponent<PlayerMotor>());
                EditorSceneManager.MarkSceneDirty(scene);
            }
            if (scene.isDirty)
                EditorSceneManager.SaveScene(scene);

            // 模板的全局动作集不再自动启用；角色读取自己实例化的动作集。
            const string configKey = "com.unity.input.settings.actions";
            if (EditorBuildSettings.TryGetConfigObject<InputActionAsset>(configKey, out var previous))
            {
                if (AssetDatabase.GetAssetPath(previous) != "Assets/InputSystem_Actions.inputactions")
                    throw new InvalidOperationException("检测到自定义全局输入配置，请先核对，未覆盖该配置。");
                EditorBuildSettings.RemoveConfigObject(configKey);
            }
            AssetDatabase.SaveAssets();
            CombatSandboxValidation.ValidateAndCapture();
            Debug.Log("[LocomotionSetup] PASS: player prefab connected; input asset and camera reference assigned; graybox regression passed.");
        }

        private static InputActionAsset CreateActionsIfMissing()
        {
            var existing = AssetDatabase.LoadAssetAtPath<InputActionAsset>(ActionsPath);
            if (existing != null)
                return existing;
            if (File.Exists(ActionsPath) || File.Exists(ActionsPath + ".meta"))
                throw new InvalidOperationException("输入资源路径已占用且无法正常导入，停止覆盖。");
            if (!AssetDatabase.IsValidFolder("Assets/_Game/Input"))
                AssetDatabase.CreateFolder("Assets/_Game", "Input");

            var asset = ScriptableObject.CreateInstance<InputActionAsset>();
            try
            {
                asset.name = "PlayerControls";
                var gameplay = asset.AddActionMap("Gameplay");
                gameplay.AddAction("Move", InputActionType.Value, expectedControlLayout: "Vector2")
                    .AddCompositeBinding("2DVector")
                    .With("Up", "<Keyboard>/w").With("Down", "<Keyboard>/s")
                    .With("Left", "<Keyboard>/a").With("Right", "<Keyboard>/d");
                gameplay.AddAction("Look", InputActionType.PassThrough, "<Mouse>/delta", expectedControlLayout: "Vector2");
                gameplay.AddAction("Sprint", InputActionType.Button, "<Keyboard>/leftCtrl");
                gameplay.AddAction("LockTarget", InputActionType.Button, "<Mouse>/middleButton");
                gameplay.AddAction("Menu", InputActionType.Button, "<Keyboard>/escape");
                gameplay.AddAction("Dodge", InputActionType.Button, "<Keyboard>/leftShift");
                gameplay.AddAction("LightAttack", InputActionType.Button, "<Mouse>/leftButton");
                gameplay.AddAction("HeavyAttack", InputActionType.Button, "<Mouse>/rightButton");
                gameplay.AddAction("AbilityOne", InputActionType.Button, "<Keyboard>/q");
                gameplay.AddAction("AbilityTwo", InputActionType.Button, "<Keyboard>/e");
                gameplay.AddAction("Defense", InputActionType.Button, "<Keyboard>/f");
            gameplay.AddAction("Heal", InputActionType.Button, "<Keyboard>/r");
                asset.AddActionMap("Control").AddAction("Capture", InputActionType.Button, "<Mouse>/leftButton");
                File.WriteAllText(ActionsPath, asset.ToJson(), new UTF8Encoding(false));
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(asset);
            }
            AssetDatabase.ImportAsset(ActionsPath, ImportAssetOptions.ForceSynchronousImport);
            return AssetDatabase.LoadAssetAtPath<InputActionAsset>(ActionsPath)
                ?? throw new InvalidOperationException("Input Actions 导入失败。");
        }
    }
}
