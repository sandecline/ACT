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
    public static class KatanaComboSetup
    {
        private const string Data = "Assets/_Game/Data/Combat/LightAttack";
        private const string Animations = "Assets/_Game/Animations/Graybox/";
        private static readonly string[] States = { "LightAttack", "LightAttack2", "LightAttack3", "LightAttack4" };

        [MenuItem("UnityARPG/Combat/Install Four Katana Strikes C5a")]
        public static void InstallAndValidate()
        {
            if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            var scene = EditorSceneManager.OpenScene(CombatSandboxBuilder.ScenePath, OpenSceneMode.Single);
            var (attacks, controller) = GetBindings(scene);
            if (attacks.LightAttackCount == 4)
            {
                Validate(attacks, controller);
                Debug.Log("[KatanaCombo] Existing assets preserved.");
                return;
            }

            var machine = controller.layers[0].stateMachine;
            var states = machine.states.Select(item => item.state).ToArray();
            if (!attacks.HasLightCombo || states.Any(state => state.name == States[3]))
                throw new InvalidOperationException("三段基线缺失或第四段已部分接入。");
            CheckUnused(Data + "4.asset");
            for (var index = 0; index < 4; index++)
            {
                CheckUnused(ClipPath(index));
                if (index == 3) break;
                var asset = attacks.GetLightAttack(index);
                var state = states.Single(item => item.name == States[index]);
                if (AssetDatabase.GetAssetPath(asset) != Data + (index + 1) + ".asset"
                    || AssetDatabase.GetAssetPath(state.motion) != Animations + "LightAttack" + (index + 1) + ".anim"
                    || !asset.DodgeCancelEnabled || asset.DodgeCancelRecoveryStart != 0.5f)
                    throw new InvalidOperationException($"第 {index + 1} 刀引用或取消窗口已经调整，未覆盖。");
            }
            var third = attacks.GetLightAttack(2);
            if (third.Damage != 18 || third.Active != 0.16f || third.Recovery != 0.42f
                || third.HitHalfExtents != new Vector3(0.65f, 0.85f, 0.7f))
                throw new InvalidOperationException("第三刀已有自定义参数，未覆盖。");

            var fourth = LightComboSetup.CreateDefinition(attacks.GetLightAttack(0), "LightAttack4",
                0.38f, 0.16f, 0.52f, 28, new Vector3(0, 1, 1.2f), new Vector3(0.7f, 0.9f, 0.75f));
            Configure(attacks.GetLightAttack(0), 0.4f);
            Configure(attacks.GetLightAttack(1), 0.4f);
            Configure(third, 0.5f, true);
            Configure(fourth, 0.7f);

            // 武器沿局部 Z 轴伸出。保留旧片段，仅改变原状态引用并补充终结段。
            var starts = new[] { new Vector3(-36, 65, 30), new Vector3(32, -65, -35),
                new Vector3(-8, 88, 0), new Vector3(-105, -15, -12) };
            var ends = new[] { new Vector3(32, -65, -35), new Vector3(-36, 65, 30),
                new Vector3(7, -90, 0), new Vector3(54, 10, -12) };
            for (var index = 0; index < 4; index++)
            {
                var state = index == 3 ? machine.AddState(States[index])
                    : states.Single(item => item.name == States[index]);
                var clip = BasicAttackSetup.CreateAttackClip("Katana" + (index + 1), starts[index], ends[index]);
                AssetDatabase.CreateAsset(clip, ClipPath(index));
                state.motion = clip;
                EditorUtility.SetDirty(state);
            }
            EditorUtility.SetDirty(controller);
            var serialized = new SerializedObject(attacks);
            serialized.FindProperty("fourthLightAttack").objectReferenceValue = fourth;
            serialized.ApplyModifiedPropertiesWithoutUndo();
            AssetDatabase.SaveAssets();
            EditorSceneManager.MarkSceneDirty(scene);
            if (!EditorSceneManager.SaveScene(scene)) throw new InvalidOperationException("第四段绑定保存失败。");
            var reloaded = GetBindings(EditorSceneManager.OpenScene(CombatSandboxBuilder.ScenePath, OpenSceneMode.Single));
            Validate(reloaded.attacks, reloaded.controller);
        }

        internal static (PlayerAttackController attacks, AnimatorController controller) GetBindings(Scene scene)
        {
            var player = scene.GetRootGameObjects().Single(item => item.name == "Player");
            var animator = player.transform.Find("Visual").GetComponent<Animator>();
            var controller = animator.runtimeAnimatorController as AnimatorController;
            if (controller == null || animator.applyRootMotion || controller.layers.Length == 0
                || AssetDatabase.GetAssetPath(controller) != Animations + "PlayerAttack.controller")
                throw new InvalidOperationException("灰盒控制器或根运动设置已变化。");
            return (player.GetComponent<PlayerAttackController>(), controller);
        }

        private static string ClipPath(int index) => Animations + "Katana" + (index + 1) + ".anim";

        internal static void CheckUnused(string path)
        {
            if (File.Exists(path) || File.Exists(path + ".meta"))
                throw new InvalidOperationException($"资源已存在，未覆盖：{path}");
        }

        private static void Configure(AttackDefinition asset, float cancelStart, bool horizontal = false)
        {
            var data = new SerializedObject(asset);
            data.FindProperty("dodgeCancelRecoveryStart").floatValue = cancelStart;
            if (horizontal)
            {
                data.FindProperty("active").floatValue = 0.18f;
                data.FindProperty("recovery").floatValue = 0.34f;
                data.FindProperty("damage").floatValue = 16;
                data.FindProperty("hitHalfExtents").vector3Value = new Vector3(1.25f, 0.65f, 0.7f);
            }
            data.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(asset);
        }

        private static void Validate(PlayerAttackController attacks, AnimatorController controller)
        {
            var states = controller.layers[0].stateMachine.states;
            for (var index = 0; index < 4; index++)
            {
                var state = states.Single(item => item.state.name == States[index]).state;
                if (AssetDatabase.GetAssetPath(attacks.GetLightAttack(index)) != Data + (index + 1) + ".asset"
                    || AssetDatabase.GetAssetPath(state.motion) != ClipPath(index))
                    throw new InvalidOperationException($"第 {index + 1} 刀资源引用不完整。");
            }
            Debug.Log("[KatanaCombo] PASS: four attacks and four motion references verified.");
        }
    }
}
