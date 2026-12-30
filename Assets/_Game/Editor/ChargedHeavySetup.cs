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
    public static class ChargedHeavySetup
    {
        private const string DefinitionPath = "Assets/_Game/Data/Combat/ChargedHeavyAttack.asset";
        private const string ClipPath = "Assets/_Game/Animations/Graybox/ChargedHeavyAttack.anim";
        private const string ControllerPath = "Assets/_Game/Animations/Graybox/PlayerAttack.controller";

        [MenuItem("UnityARPG/Combat/Install Charged Heavy Attack 2C2")]
        public static void InstallAndValidate()
        {
            if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
                return;
            var scene = EditorSceneManager.OpenScene(CombatSandboxBuilder.ScenePath, OpenSceneMode.Single);
            var player = scene.GetRootGameObjects().Single(item => item.name == "Player");
            var attacks = player.GetComponent<PlayerAttackController>();
            if (attacks == null || attacks.HeavyDefinition == null || !attacks.HasLightCombo)
                throw new InvalidOperationException("请先完成 2C1 的普通重击。");
            if (attacks.ChargedHeavyDefinition != null)
            {
                Validate(scene);
                Debug.Log("[ChargedHeavy] Existing charge configuration preserved; no assets saved.");
                return;
            }
            var visual = player.transform.Find("Visual");
            var animator = visual != null ? visual.GetComponent<Animator>() : null;
            var pivot = visual != null ? visual.Find("WeaponPivot") : null;
            var controller = animator != null ? animator.runtimeAnimatorController as AnimatorController : null;
            if (controller == null || AssetDatabase.GetAssetPath(controller) != ControllerPath
                || controller.layers.Length == 0 || animator.applyRootMotion || pivot == null
                || visual.GetComponent<PlayerAttackPresentation>() == null
                || visual.GetComponentsInChildren<Collider>(true).Length != 0)
                throw new InvalidOperationException("现有灰盒动画或显示结构不符合接入条件，未覆盖。");
            var machine = controller.layers[0].stateMachine;
            foreach (var name in new[] { "Idle", "LightAttack", "LightAttack2", "LightAttack3", "HeavyAttack" })
                if (!machine.states.Any(item => item.state.name == name && item.state.motion != null))
                    throw new InvalidOperationException($"现有动画状态缺失：{name}");
            if (machine.states.Any(item => item.state.name == "ChargedHeavyAttack"))
                throw new InvalidOperationException("蓄力重击状态名已存在，未覆盖。");
            foreach (var path in new[] { DefinitionPath, ClipPath })
                if (File.Exists(path) || File.Exists(path + ".meta"))
                    throw new InvalidOperationException($"蓄力资源路径已存在，未覆盖：{path}");

            var source = machine.states.Single(item => item.state.name == "HeavyAttack").state.motion as AnimationClip;
            if (source == null)
                throw new InvalidOperationException("普通重击不是预期动画片段，未覆盖。");
            var binding = AnimationUtility.GetCurveBindings(source).SingleOrDefault(item => item.path == "WeaponPivot"
                && item.type == typeof(Transform) && item.propertyName.Contains("Position") && item.propertyName.EndsWith(".z"));
            var curve = string.IsNullOrEmpty(binding.path) ? null : AnimationUtility.GetEditorCurve(source, binding);
            if (curve == null || curve.length != 4 || Mathf.Abs(curve.keys[2].time - 2f / 3) > 0.001f)
                throw new InvalidOperationException("普通重击突刺曲线已改变，需要人工确认表现适配。");

            var definition = LightComboSetup.CreateDefinition(attacks.HeavyDefinition, "ChargedHeavyAttack",
                0.24f, 0.18f, 0.58f, 36, new Vector3(0, 1, 1.75f), new Vector3(0.35f, 0.55f, 1.2f));
            // 复制普通突刺的准备姿态，仅增加强化突刺的前伸，保留原动画资产。
            var clip = UnityEngine.Object.Instantiate(source);
            clip.name = "ChargedHeavyAttack";
            var key = curve.keys[2];
            key.value = pivot.localPosition.z + 1.05f;
            curve.MoveKey(2, key);
            for (var index = 0; index < curve.length; index++)
            {
                AnimationUtility.SetKeyLeftTangentMode(curve, index, AnimationUtility.TangentMode.Linear);
                AnimationUtility.SetKeyRightTangentMode(curve, index, AnimationUtility.TangentMode.Linear);
            }
            AnimationUtility.SetEditorCurve(clip, binding, curve);
            AssetDatabase.CreateAsset(clip, ClipPath);
            machine.AddState("ChargedHeavyAttack").motion = clip;
            EditorUtility.SetDirty(controller);
            var data = new SerializedObject(attacks);
            data.FindProperty("chargedHeavyAttack").objectReferenceValue = definition;
            data.ApplyModifiedPropertiesWithoutUndo();
            AssetDatabase.SaveAssets();
            EditorSceneManager.MarkSceneDirty(scene);
            if (!EditorSceneManager.SaveScene(scene))
                throw new InvalidOperationException("蓄力场景保存失败。");
            Validate(EditorSceneManager.OpenScene(CombatSandboxBuilder.ScenePath, OpenSceneMode.Single));
        }

        internal static void Validate(Scene scene)
        {
            var player = scene.GetRootGameObjects().Single(item => item.name == "Player");
            var attacks = player.GetComponent<PlayerAttackController>();
            var visual = player.transform.Find("Visual");
            var animator = visual != null ? visual.GetComponent<Animator>() : null;
            var controller = animator != null ? animator.runtimeAnimatorController as AnimatorController : null;
            if (attacks == null || attacks.HeavyDefinition == null || attacks.ChargedHeavyDefinition == null
                || !attacks.HasLightCombo || attacks.FullChargeDuration <= 0 || controller == null
                || controller.layers.Length == 0 || animator.applyRootMotion
                || visual.Find("WeaponPivot/Blade") == null || visual.GetComponent<PlayerAttackPresentation>() == null
                || visual.GetComponentsInChildren<Collider>(true).Length != 0)
                throw new InvalidOperationException("蓄力配置或显示碰撞分离检查失败。");
            var states = controller.layers[0].stateMachine.states;
            foreach (var name in new[] { "Idle", "LightAttack", "LightAttack2", "LightAttack3", "HeavyAttack", "ChargedHeavyAttack" })
                if (!states.Any(item => item.state.name == name && item.state.motion != null))
                    throw new InvalidOperationException($"攻击动画状态缺失：{name}");
            var clip = states.Single(item => item.state.name == "ChargedHeavyAttack").state.motion as AnimationClip;
            if (clip == null || !AnimationUtility.GetCurveBindings(clip).Any(item => item.path == "WeaponPivot"
                && item.propertyName.Contains("Position") && item.propertyName.EndsWith(".z")))
                throw new InvalidOperationException("蓄力动画缺少武器突刺位置曲线。");
            Debug.Log("[ChargedHeavy] PASS: scene reloaded; charge definition, animation and prior attack references verified.");
        }
    }
}
