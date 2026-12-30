using System;
using System.Linq;
using UnityARPG.Combat;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace UnityARPG.Editor
{
    public static class KatanaStanceSetup
    {
        private const string AssetPath = "Assets/_Game/Data/Combat/DrawSlash.asset";
        private const string Folder = "Assets/_Game/Animations/Graybox/";
        private static readonly string[] States = { "Sheathe", "DrawSlash" };

        [MenuItem("UnityARPG/Combat/Install Katana Stance C5d")]
        public static void InstallAndValidate()
        {
            if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            var scene = EditorSceneManager.OpenScene(CombatSandboxBuilder.ScenePath, OpenSceneMode.Single);
            var (attacks, controller) = KatanaComboSetup.GetBindings(scene);
            var machine = controller.layers[0].stateMachine;
            var data = new SerializedObject(attacks);
            var field = data.FindProperty("drawSlash");
            if (field.objectReferenceValue != null)
            {
                Validate(scene);
                return;
            }
            if (attacks.LightAttackCount != 4 || data.FindProperty("pursuitAttack").objectReferenceValue == null
                || data.FindProperty("breakerAttack").objectReferenceValue == null
                || machine.states.Any(item => States.Contains(item.state.name)))
                throw new InvalidOperationException("派生绑定不完整或纳刀状态已存在，未覆盖。");
            KatanaComboSetup.CheckUnused(AssetPath);
            foreach (var state in States) KatanaComboSetup.CheckUnused(Folder + state + ".anim");
            var rest = attacks.transform.Find("Visual/WeaponPivot").localPosition;
            var hip = new Vector3(-0.38f, 0.84f, 0.14f);
            var idle = new Vector3(0, 30, -15);
            var sheathed = new Vector3(10, -156, -22);
            AddClip(machine, States[0], new[] { rest, new Vector3(0.1f, 1.14f, 0.38f),
                new Vector3(-0.34f, 0.92f, 0.32f), hip },
                new[] { idle, new Vector3(-35, -30, -40), new Vector3(5, -100, -28), sheathed });
            AddClip(machine, States[1], new[] { hip, new Vector3(-0.26f, 0.9f, 0.4f),
                new Vector3(0.4f, 1.24f, 0.42f), rest },
                new[] { sheathed, new Vector3(18, -85, -44), new Vector3(-28, 77, 34), idle });
            var definition = LightComboSetup.CreateDefinition(attacks.GetLightAttack(0), "DrawSlash",
                0.1f, 0.14f, 0.32f, 20, new Vector3(0, 1, 1.18f), new Vector3(1.1f, 0.7f, 0.7f));
            var settings = new SerializedObject(definition);
            settings.FindProperty("dodgeCancelEnabled").boolValue = true;
            settings.FindProperty("dodgeCancelRecoveryStart").floatValue = 0.6f;
            settings.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(definition);
            field.objectReferenceValue = definition;
            data.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(controller);
            AssetDatabase.SaveAssets();
            EditorSceneManager.MarkSceneDirty(scene);
            if (!EditorSceneManager.SaveScene(scene)) throw new InvalidOperationException("保存拔刀引用失败。");
            Validate(EditorSceneManager.OpenScene(CombatSandboxBuilder.ScenePath, OpenSceneMode.Single));
        }

        // 四个关键姿态分别对应起点、前摇末、生效末、收招，纳刀和拔刀在左胯处衔接。
        internal static void AddClip(AnimatorStateMachine machine, string name, Vector3[] positions, Vector3[] angles)
        {
            var clip = new AnimationClip { name = name, frameRate = 60 };
            for (var axis = 0; axis < 3; axis++)
            {
                SetCurve(clip, positions, "m_LocalPosition.", axis);
                SetCurve(clip, angles, "localEulerAnglesRaw.", axis);
            }
            AssetDatabase.CreateAsset(clip, Folder + name + ".anim");
            machine.AddState(name).motion = clip;
        }

        private static void SetCurve(AnimationClip clip, Vector3[] values, string property, int axis)
        {
            var binding = EditorCurveBinding.FloatCurve("WeaponPivot", typeof(Transform), property + "xyz"[axis]);
            var curve = new AnimationCurve();
            for (var i = 0; i < values.Length; i++) curve.AddKey(i / (values.Length - 1f), values[i][axis]);
            for (var i = 0; i < curve.length; i++)
                AnimationUtility.SetKeyLeftTangentMode(curve, i, AnimationUtility.TangentMode.ClampedAuto);
            AnimationUtility.SetEditorCurve(clip, binding, curve);
        }

        private static void Validate(Scene scene)
        {
            var (attacks, controller) = KatanaComboSetup.GetBindings(scene);
            var definition = new SerializedObject(attacks).FindProperty("drawSlash").objectReferenceValue;
            if (AssetDatabase.GetAssetPath(definition) != AssetPath)
                throw new InvalidOperationException("拔刀斩引用异常。");
            foreach (var name in States)
            {
                var state = controller.layers[0].stateMachine.states.Single(item => item.state.name == name).state;
                if (AssetDatabase.GetAssetPath(state.motion) != Folder + name + ".anim")
                    throw new InvalidOperationException($"灰盒片段异常：{name}");
            }
            Debug.Log("[KatanaStance] PASS: stance clips and draw slash verified.");
        }
    }
}
