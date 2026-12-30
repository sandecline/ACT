using System;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace UnityARPG.Editor
{
    public static class IaiSetup
    {
        private const string AssetPath = "Assets/_Game/Data/Combat/IaiSlash.asset";
        private const string Clips = "Assets/_Game/Animations/Graybox/";
        private static readonly string[] Names = { "IaiFlash", "IaiCross", "IaiTrace" };

        [MenuItem("UnityARPG/Combat/Install Iai C5e")]
        public static void InstallAndValidate()
        {
            if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            var scene = EditorSceneManager.OpenScene(CombatSandboxBuilder.ScenePath, OpenSceneMode.Single);
            var (attacks, controller) = KatanaComboSetup.GetBindings(scene);
            var machine = controller.layers[0].stateMachine;
            var data = new SerializedObject(attacks);
            var field = data.FindProperty("iaiSlash");
            if (field.objectReferenceValue != null)
            {
                Validate(scene);
                return;
            }
            if (attacks.LightAttackCount != 4 || data.FindProperty("drawSlash").objectReferenceValue == null
                || machine.states.Any(item => Names.Contains(item.state.name)))
                throw new InvalidOperationException("纳刀绑定缺失或已有部分居合状态，未覆盖。");
            KatanaComboSetup.CheckUnused(AssetPath);
            foreach (var name in Names) KatanaComboSetup.CheckUnused(Clips + name + ".anim");

            var rest = attacks.transform.Find("Visual/WeaponPivot").localPosition;
            var idle = new Vector3(0, 30, -15);
            var hip = new Vector3(-0.38f, 0.84f, 0.14f);
            var sheathed = new Vector3(10, -156, -22);
            var start = new Vector3(-0.28f, 0.94f, 0.38f);
            var center = new Vector3(0.08f, 1.12f, 0.54f);
            var right = new Vector3(0.45f, 1.2f, 0.31f);
            var left = new Vector3(-0.42f, 1, 0.34f);
            KatanaStanceSetup.AddClip(machine, Names[0],
                new[] { hip, start, right, rest },
                new[] { sheathed, new Vector3(8, -83, -30), new Vector3(-8, 86, 12), idle });
            // 13 个关键点使两次斜斩都落在中间三分之一，仍共用一次接触记录。
            KatanaStanceSetup.AddClip(machine, Names[1],
                new[] { hip, hip, hip, start, start, center, right, center, left, left, center, rest, rest },
                new[] { sheathed, sheathed, new Vector3(12, -132, -25), new Vector3(24, -110, -34),
                    new Vector3(39, -76, -44), new Vector3(0, 0, -22), new Vector3(-42, 82, 10),
                    new Vector3(-9, 8, 25), new Vector3(34, -71, 36), new Vector3(23, -55, 28),
                    new Vector3(5, -12, 5), idle, idle });
            KatanaStanceSetup.AddClip(machine, Names[2],
                new[] { hip, hip, start, start, center, right, right, hip, hip, rest },
                new[] { sheathed, sheathed, new Vector3(12, -138, -35), new Vector3(22, -98, -40),
                    new Vector3(-4, 0, -14), new Vector3(-26, 85, 28), new Vector3(-35, 109, 30),
                    sheathed, sheathed, idle });
            // 判定盒共用，逐阶数值和真实时序在 FightingSpirit.json 中配置。
            var asset = LightComboSetup.CreateDefinition(attacks.GetLightAttack(0), "IaiSlash",
                0.16f, 0.16f, 0.42f, 40, new Vector3(0, 1, 1.3f), new Vector3(1.23f, 0.8f, 0.9f));
            var defaults = new SerializedObject(asset);
            defaults.FindProperty("dodgeCancelEnabled").boolValue = false;
            defaults.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(asset);
            field.objectReferenceValue = asset;
            data.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(controller);
            AssetDatabase.SaveAssets();
            EditorSceneManager.MarkSceneDirty(scene);
            if (!EditorSceneManager.SaveScene(scene)) throw new InvalidOperationException("居合引用保存失败。");
            Validate(EditorSceneManager.OpenScene(CombatSandboxBuilder.ScenePath, OpenSceneMode.Single));
        }

        private static void Validate(Scene scene)
        {
            var (attacks, controller) = KatanaComboSetup.GetBindings(scene);
            var asset = new SerializedObject(attacks).FindProperty("iaiSlash").objectReferenceValue;
            if (AssetDatabase.GetAssetPath(asset) != AssetPath)
                throw new InvalidOperationException("居合判定盒引用异常。");
            foreach (var name in Names)
            {
                var state = controller.layers[0].stateMachine.states.Single(item => item.state.name == name).state;
                if (AssetDatabase.GetAssetPath(state.motion) != Clips + name + ".anim")
                    throw new InvalidOperationException($"居合动作引用异常：{name}");
            }
            Debug.Log("[IaiSetup] PASS: all three motions and shared hit box verified.");
        }
    }
}
