using System;
using System.IO;
using System.Linq;
using UnityARPG.Combat;
using UnityARPG.Enemy;
using UnityARPG.Input;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace UnityARPG.Editor
{
    public static class EnemyAttackSetup
    {
        private const string DefinitionPath = "Assets/_Game/Data/Combat/EnemyAttack.asset";
        private const string Folder = "Assets/_Game/Animations/Graybox/";
        private const string ControllerPath = Folder + "EnemyAttack.controller";
        private const string PivotName = "AttackPivot";
        private static readonly Vector3 Rest = new(0.45f, 0, 0.6f);

        [MenuItem("UnityARPG/Combat/Install Stationary Enemy Attack 3B1")]
        public static void InstallAndValidate()
        {
            if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
                return;
            var scene = EditorSceneManager.OpenScene(CombatSandboxBuilder.ScenePath, OpenSceneMode.Single);
            HealthSetup.Validate(scene);
            var player = scene.GetRootGameObjects().Single(item => item.name == "Player");
            var target = Center(scene);
            if (target.GetComponent<EnemyAttackController>() != null)
            {
                Validate(scene);
                Debug.Log("[EnemyAttack] Existing enemy configuration preserved; no assets saved.");
                return;
            }
            var visual = target.Find("Visual");
            var material = AssetDatabase.LoadAssetAtPath<Material>("Assets/_Game/Materials/Graybox/Facing.mat");
            var mask = LayerMask.GetMask("CameraObstacle");
            if (visual == null || visual.Find(PivotName) != null || material == null || mask == 0
                || visual.localScale.x <= 0 || visual.localScale.y <= 0 || visual.localScale.z <= 0)
                throw new InvalidOperationException("中央靶子显示结构或环境障碍层不符合接入条件，未覆盖。");
            foreach (var path in new[] { DefinitionPath, ControllerPath, Folder + "EnemyIdle.anim", Folder + "EnemyAttack.anim" })
                if (File.Exists(path) || File.Exists(path + ".meta"))
                    throw new InvalidOperationException($"敌人资源路径已存在，未覆盖：{path}");

            var definition = LightComboSetup.CreateDefinition(player.GetComponent<PlayerAttackController>().Definition,
                "EnemyAttack", 0.65f, 0.15f, 0.65f, 10, new Vector3(0, 1, 1), new Vector3(0.65f, 0.6f, 0.7f));
            var attacks = target.gameObject.AddComponent<EnemyAttackController>();
            var data = new SerializedObject(attacks);
            data.FindProperty("attack").objectReferenceValue = definition;
            data.FindProperty("player").objectReferenceValue = player.GetComponent<DamageReceiver>();
            data.FindProperty("playerInput").objectReferenceValue = player.GetComponent<PlayerInputReader>();
            data.FindProperty("obstructionMask").intValue = mask;
            data.ApplyModifiedPropertiesWithoutUndo();

            var pivot = new GameObject(PivotName).transform;
            pivot.SetParent(visual, false);
            // 胶囊显示自身带非均匀缩放，抵消它以让武器尺寸仍按米配置。
            pivot.localPosition = visual.InverseTransformPoint(target.TransformPoint(Vector3.up));
            pivot.localScale = new Vector3(1 / visual.localScale.x, 1 / visual.localScale.y, 1 / visual.localScale.z);
            var blade = GameObject.CreatePrimitive(PrimitiveType.Cube);
            blade.name = "Blade";
            blade.transform.SetParent(pivot, false);
            blade.transform.localPosition = Rest;
            blade.transform.localScale = new Vector3(0.12f, 0.12f, 1);
            blade.GetComponent<Renderer>().sharedMaterial = material;
            UnityEngine.Object.DestroyImmediate(blade.GetComponent<Collider>());
            var animator = pivot.gameObject.AddComponent<Animator>();
            animator.runtimeAnimatorController = CreateAnimations();
            animator.applyRootMotion = false;
            animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            var presentation = new SerializedObject(pivot.gameObject.AddComponent<EnemyAttackPresentation>());
            presentation.FindProperty("attacks").objectReferenceValue = attacks;
            presentation.ApplyModifiedPropertiesWithoutUndo();
            AssetDatabase.SaveAssets();
            EditorSceneManager.MarkSceneDirty(scene);
            if (!EditorSceneManager.SaveScene(scene))
                throw new InvalidOperationException("敌人攻击场景保存失败。");
            Validate(EditorSceneManager.OpenScene(CombatSandboxBuilder.ScenePath, OpenSceneMode.Single));
        }

        private static AnimatorController CreateAnimations()
        {
            var idle = new AnimationClip { name = "EnemyIdle", frameRate = 60 };
            var strike = new AnimationClip { name = "EnemyAttack", frameRate = 60 };
            var preparation = new Vector3(0.45f, 0.3f, 0.1f);
            var extension = new Vector3(0.1f, 0, 1.1f);
            for (var axis = 0; axis < 3; axis++)
            {
                var binding = EditorCurveBinding.FloatCurve("Blade", typeof(Transform), "m_LocalPosition." + "xyz"[axis]);
                AnimationUtility.SetEditorCurve(idle, binding, AnimationCurve.Linear(0, Rest[axis], 1, Rest[axis]));
                var curve = new AnimationCurve(new Keyframe(0, Rest[axis]), new Keyframe(1f / 3, preparation[axis]),
                    new Keyframe(2f / 3, extension[axis]), new Keyframe(1, Rest[axis]));
                for (var key = 0; key < curve.length; key++)
                {
                    AnimationUtility.SetKeyLeftTangentMode(curve, key, AnimationUtility.TangentMode.Linear);
                    AnimationUtility.SetKeyRightTangentMode(curve, key, AnimationUtility.TangentMode.Linear);
                }
                AnimationUtility.SetEditorCurve(strike, binding, curve);
            }
            AssetDatabase.CreateAsset(idle, Folder + "EnemyIdle.anim");
            AssetDatabase.CreateAsset(strike, Folder + "EnemyAttack.anim");
            var controller = AnimatorController.CreateAnimatorControllerAtPath(ControllerPath);
            var machine = controller.layers[0].stateMachine;
            var idleState = machine.AddState("Idle");
            idleState.motion = idle;
            machine.defaultState = idleState;
            machine.AddState("EnemyAttack").motion = strike;
            EditorUtility.SetDirty(controller);
            return controller;
        }

        internal static void Validate(Scene scene)
        {
            HealthSetup.Validate(scene);
            var player = scene.GetRootGameObjects().Single(item => item.name == "Player");
            var target = Center(scene);
            var attack = target.GetComponent<EnemyAttackController>();
            var pivot = target.Find("Visual/" + PivotName);
            var animator = pivot != null ? pivot.GetComponent<Animator>() : null;
            var presentation = pivot != null ? pivot.GetComponent<EnemyAttackPresentation>() : null;
            if (attack == null || attack.Definition == null || pivot == null || pivot.Find("Blade") == null
                || animator == null || animator.applyRootMotion || presentation == null
                || new SerializedObject(presentation).FindProperty("attacks").objectReferenceValue != attack
                || target.Find("Visual").GetComponentsInChildren<Collider>(true).Length != 0)
                throw new InvalidOperationException("敌人攻击参数、灰盒表现或显示碰撞分离检查失败。");
            var data = new SerializedObject(attack);
            var controller = animator.runtimeAnimatorController as AnimatorController;
            if (data.FindProperty("player").objectReferenceValue != player.GetComponent<DamageReceiver>()
                || data.FindProperty("playerInput").objectReferenceValue != player.GetComponent<PlayerInputReader>()
                || data.FindProperty("obstructionMask").intValue == 0 || controller == null || controller.layers.Length == 0
                || !controller.layers[0].stateMachine.states.Any(item => item.state.name == "Idle" && item.state.motion != null)
                || !controller.layers[0].stateMachine.states.Any(item => item.state.name == "EnemyAttack" && item.state.motion != null)
                || target.parent.GetComponentsInChildren<EnemyAttackController>(true).Length != 1)
                throw new InvalidOperationException("玩家引用、障碍掩码、动画状态或敌人数量检查失败。");
            Debug.Log("[EnemyAttack] PASS: scene reloaded; central enemy, player damage/input, weapon animation and static side targets verified.");
        }

        private static Transform Center(Scene scene) => scene.GetRootGameObjects().Single(item => item.name == "Targets")
            .transform.Find("TargetCenter");
    }
}
