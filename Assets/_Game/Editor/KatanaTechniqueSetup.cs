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
    public static class KatanaTechniqueSetup
    {
        private const string Data = "Assets/_Game/Data/Combat/";
        private const string Clips = "Assets/_Game/Animations/Graybox/";
        private static readonly (string field, string name)[] Moves =
        {
            ("pursuitAttack", "PursuitSlash"), ("breakerAttack", "BreakerSlash")
        };

        [MenuItem("UnityARPG/Combat/Install Katana Techniques C5c")]
        public static void InstallAndValidate()
        {
            if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            var scene = EditorSceneManager.OpenScene(CombatSandboxBuilder.ScenePath, OpenSceneMode.Single);
            var (attacks, controller) = KatanaComboSetup.GetBindings(scene);
            if (attacks.LightAttackCount != 4 || attacks.GetLightAttack(0) == null)
                throw new InvalidOperationException("请先完成四段太刀接入。");
            var data = new SerializedObject(attacks);
            var machine = controller.layers[0].stateMachine;
            if (Moves.Any(move => data.FindProperty(move.field).objectReferenceValue != null))
            {
                Validate(scene);
                return;
            }
            foreach (var move in Moves)
            {
                KatanaComboSetup.CheckUnused(Data + move.name + ".asset");
                KatanaComboSetup.CheckUnused(Clips + move.name + ".anim");
                if (machine.states.Any(item => item.state.name == move.name))
                    throw new InvalidOperationException($"已有同名状态 {move.name}，未覆盖。");
            }
            var source = attacks.GetLightAttack(0);
            var pursuit = LightComboSetup.CreateDefinition(source, Moves[0].name, 0.14f, 0.18f, 0.32f, 18,
                new Vector3(0, 0.9f, 1.35f), new Vector3(1.05f, 0.65f, 0.75f));
            var breaker = LightComboSetup.CreateDefinition(source, Moves[1].name, 0.2f, 0.14f, 0.4f, 24,
                new Vector3(0, 1, 1.15f), new Vector3(0.8f, 0.8f, 0.75f));
            Bind(machine, data, Moves[0], pursuit, new Vector3(26, -88, -48), new Vector3(-12, 82, 28));
            Bind(machine, data, Moves[1], breaker, new Vector3(-76, 46, 28), new Vector3(48, -20, -32));
            data.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(controller);
            AssetDatabase.SaveAssets();
            EditorSceneManager.MarkSceneDirty(scene);
            if (!EditorSceneManager.SaveScene(scene)) throw new InvalidOperationException("保存派生引用失败。");
            Validate(EditorSceneManager.OpenScene(CombatSandboxBuilder.ScenePath, OpenSceneMode.Single));
        }

        private static void Bind(AnimatorStateMachine machine, SerializedObject data, (string field, string name) move,
            AttackDefinition asset, Vector3 start, Vector3 end)
        {
            var settings = new SerializedObject(asset);
            settings.FindProperty("dodgeCancelEnabled").boolValue = false;
            settings.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(asset);
            var clip = BasicAttackSetup.CreateAttackClip(move.name, start, end);
            AssetDatabase.CreateAsset(clip, Clips + move.name + ".anim");
            machine.AddState(move.name).motion = clip;
            data.FindProperty(move.field).objectReferenceValue = asset;
        }

        private static void Validate(Scene scene)
        {
            var (attacks, controller) = KatanaComboSetup.GetBindings(scene);
            var data = new SerializedObject(attacks);
            var states = controller.layers[0].stateMachine.states;
            foreach (var move in Moves)
            {
                var definition = data.FindProperty(move.field).objectReferenceValue;
                var state = states.Single(item => item.state.name == move.name).state;
                if (AssetDatabase.GetAssetPath(definition) != Data + move.name + ".asset"
                    || AssetDatabase.GetAssetPath(state.motion) != Clips + move.name + ".anim")
                    throw new InvalidOperationException($"派生引用异常：{move.name}");
            }
            Debug.Log("[KatanaTechnique] PASS: pursuit and breaker references verified.");
        }
    }
}
