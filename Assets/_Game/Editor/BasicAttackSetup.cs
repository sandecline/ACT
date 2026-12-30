using System;
using System.IO;
using System.Linq;
using UnityARPG.Combat;
using UnityARPG.Input;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace UnityARPG.Editor
{
    public static class BasicAttackSetup
    {
        private const string DefinitionPath = "Assets/_Game/Data/Combat/LightAttack1.asset";
        private const string AnimationFolder = "Assets/_Game/Animations/Graybox";
        private const string ControllerPath = AnimationFolder + "/PlayerAttack.controller";

        [MenuItem("UnityARPG/Combat/Install Basic Light Attack 2A")]
        public static void InstallAndValidate()
        {
            if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
                return;
            var scene = EditorSceneManager.OpenScene(CombatSandboxBuilder.ScenePath, OpenSceneMode.Single);
            var player = Root(scene, "Player");
            var visual = player.transform.Find("Visual");
            var targets = Root(scene, "Targets").transform.Cast<Transform>().ToArray();
            if (player.GetComponent<PlayerAttackController>() != null)
            {
                Validate(scene);
                Debug.Log("[BasicAttack] Existing attack configuration preserved; no assets saved.");
                return;
            }
            if (visual == null || player.GetComponent<PlayerInputReader>() == null || targets.Length != 3
                || visual.GetComponent<Animator>() != null || visual.Find("WeaponPivot") != null
                || targets.Any(item => item.GetComponent<DamageReceiver>() != null
                    || item.GetComponent<TargetHitFeedback>() != null || item.Find("Visual")?.GetComponent<Renderer>() == null))
                throw new InvalidOperationException("灰盒基础结构不完整或已有自定义攻击资源，未覆盖。");
            var obstacleMask = LayerMask.GetMask("CameraObstacle");
            if (obstacleMask == 0)
                throw new InvalidOperationException("缺少环境障碍层，停止安装攻击。");
            foreach (var path in new[] { DefinitionPath, ControllerPath, AnimationFolder + "/Idle.anim", AnimationFolder + "/LightAttack1.anim" })
                if (File.Exists(path) || File.Exists(path + ".meta"))
                    throw new InvalidOperationException($"资源路径已存在，未覆盖：{path}");
            var material = AssetDatabase.LoadAssetAtPath<Material>("Assets/_Game/Materials/Graybox/Facing.mat");
            if (material == null)
                throw new InvalidOperationException("缺少已有灰盒材质。");

            EnsureFolder("Assets/_Game/Data/Combat");
            EnsureFolder(AnimationFolder);
            var definition = ScriptableObject.CreateInstance<AttackDefinition>();
            AssetDatabase.CreateAsset(definition, DefinitionPath);
            var animatorController = CreateAnimations();
            var pivot = new GameObject("WeaponPivot").transform;
            pivot.SetParent(visual, false);
            pivot.localPosition = new Vector3(0.25f, 1, 0.2f);
            pivot.localRotation = Quaternion.Euler(0, 30, -15);
            CreatePart(pivot, "Blade", new Vector3(0, 0, 0.75f), new Vector3(0.07f, 0.025f, 1.3f), material);
            CreatePart(pivot, "Guard", new Vector3(0, 0, 0.08f), new Vector3(0.22f, 0.08f, 0.04f), material);
            CreatePart(pivot, "Grip", new Vector3(0, 0, -0.08f), new Vector3(0.05f, 0.05f, 0.26f), material);

            var attacks = player.AddComponent<PlayerAttackController>();
            var data = new SerializedObject(attacks);
            data.FindProperty("lightAttack").objectReferenceValue = definition;
            data.FindProperty("obstructionMask").intValue = obstacleMask;
            data.ApplyModifiedPropertiesWithoutUndo();
            var animator = visual.gameObject.AddComponent<Animator>();
            animator.runtimeAnimatorController = animatorController;
            animator.applyRootMotion = false;
            animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            var presentation = new SerializedObject(visual.gameObject.AddComponent<PlayerAttackPresentation>());
            presentation.FindProperty("attacks").objectReferenceValue = attacks;
            presentation.ApplyModifiedPropertiesWithoutUndo();
            foreach (var target in targets)
            {
                target.gameObject.AddComponent<DamageReceiver>();
                var feedback = new SerializedObject(target.gameObject.AddComponent<TargetHitFeedback>());
                feedback.FindProperty("visual").objectReferenceValue = target.Find("Visual").GetComponent<Renderer>();
                feedback.ApplyModifiedPropertiesWithoutUndo();
            }
            AssetDatabase.SaveAssets();
            EditorSceneManager.MarkSceneDirty(scene);
            if (!EditorSceneManager.SaveScene(scene))
                throw new InvalidOperationException("基础攻击场景保存失败。");
            Validate(EditorSceneManager.OpenScene(CombatSandboxBuilder.ScenePath, OpenSceneMode.Single));
        }

        private static AnimatorController CreateAnimations()
        {
            var idle = new AnimationClip { name = "Idle", frameRate = 60 };
            var rest = new Vector3(0, 30, -15);
            for (var axis = 0; axis < 3; axis++)
            {
                var binding = EditorCurveBinding.FloatCurve("WeaponPivot", typeof(Transform),
                    "localEulerAnglesRaw." + "xyz"[axis]);
                AnimationUtility.SetEditorCurve(idle, binding, AnimationCurve.Linear(0, rest[axis], 1, rest[axis]));
            }
            var attack = CreateAttackClip("LightAttack1", new Vector3(-25, -70, -35), new Vector3(25, 65, 35));
            AssetDatabase.CreateAsset(idle, AnimationFolder + "/Idle.anim");
            AssetDatabase.CreateAsset(attack, AnimationFolder + "/LightAttack1.anim");
            var controller = AnimatorController.CreateAnimatorControllerAtPath(ControllerPath);
            var machine = controller.layers[0].stateMachine;
            var idleState = machine.AddState("Idle");
            idleState.motion = idle;
            machine.defaultState = idleState;
            machine.AddState("LightAttack").motion = attack;
            EditorUtility.SetDirty(controller);
            return controller;
        }

        internal static AnimationClip CreateAttackClip(string name, Vector3 preparation, Vector3 strikeEnd)
        {
            var attack = new AnimationClip { name = name, frameRate = 60 };
            var rest = new Vector3(0, 30, -15);
            for (var axis = 0; axis < 3; axis++)
            {
                var binding = EditorCurveBinding.FloatCurve("WeaponPivot", typeof(Transform),
                    "localEulerAnglesRaw." + "xyz"[axis]);
                var curve = new AnimationCurve(new Keyframe(0, rest[axis]), new Keyframe(1f / 3, preparation[axis]),
                    new Keyframe(2f / 3, strikeEnd[axis]), new Keyframe(1, rest[axis]));
                for (var key = 0; key < curve.length; key++)
                {
                    AnimationUtility.SetKeyLeftTangentMode(curve, key, AnimationUtility.TangentMode.Linear);
                    AnimationUtility.SetKeyRightTangentMode(curve, key, AnimationUtility.TangentMode.Linear);
                }
                AnimationUtility.SetEditorCurve(attack, binding, curve);
            }
            return attack;
        }

        private static void CreatePart(Transform parent, string name, Vector3 position, Vector3 scale, Material material)
        {
            var part = GameObject.CreatePrimitive(PrimitiveType.Cube);
            part.name = name;
            part.transform.SetParent(parent, false);
            part.transform.localPosition = position;
            part.transform.localScale = scale;
            part.GetComponent<Renderer>().sharedMaterial = material;
            UnityEngine.Object.DestroyImmediate(part.GetComponent<Collider>());
        }

        private static void Validate(Scene scene)
        {
            var player = Root(scene, "Player");
            var attacks = player.GetComponent<PlayerAttackController>();
            var visual = player.transform.Find("Visual");
            var animator = visual.GetComponent<Animator>();
            if (attacks == null || attacks.Definition == null || animator == null || animator.applyRootMotion
                || animator.runtimeAnimatorController == null || visual.Find("WeaponPivot/Blade") == null
                || visual.GetComponentsInChildren<Collider>(true).Length != 0)
                throw new InvalidOperationException("攻击配置、动画或显示碰撞分离检查失败。");
            var presentation = visual.GetComponent<PlayerAttackPresentation>();
            if (presentation == null || new SerializedObject(presentation).FindProperty("attacks").objectReferenceValue != attacks)
                throw new InvalidOperationException("攻击表现没有引用当前动作控制器。");
            foreach (Transform target in Root(scene, "Targets").transform)
                if (target.GetComponent<DamageReceiver>() == null || target.GetComponent<TargetHitFeedback>() == null
                    || new SerializedObject(target.GetComponent<TargetHitFeedback>()).FindProperty("visual").objectReferenceValue == null)
                    throw new InvalidOperationException($"靶子缺少命中结算或显示引用：{target.name}");
            Debug.Log("[BasicAttack] PASS: scene reloaded; attack definition, Animator, weapon and three receivers verified.");
        }

        private static GameObject Root(Scene scene, string name) => scene.GetRootGameObjects().Single(item => item.name == name);

        private static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path))
                return;
            var parent = path.Substring(0, path.LastIndexOf('/'));
            EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, path.Substring(parent.Length + 1));
        }
    }
}
