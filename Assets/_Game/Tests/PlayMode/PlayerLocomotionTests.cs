using System.Collections;
using NUnit.Framework;
using Unity.Cinemachine;
using UnityARPG.Cameras;
using UnityARPG.Input;
using UnityARPG.Player;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
#if UNITY_EDITOR
using UnityEditor;
using UnityEditor.SceneManagement;
#endif

namespace UnityARPG.Tests
{
    public partial class PlayerLocomotionTests
    {
        private Keyboard keyboard;
        private Mouse mouse;
        private PlayerInputReader reader;
        private PlayerMotor motor;
        private CharacterController controller;
        private Transform player;
        private float previousCaptureDelta;
        private InputSettings originalSettings;
        private InputSettings testSettings;
        private bool previousRunInBackground;
        private HideFlags previousSettingsFlags;
        private BindingPreferenceScope bindingPreferences;

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            bindingPreferences = new BindingPreferenceScope();
            previousCaptureDelta = Time.captureDeltaTime;
            Time.captureDeltaTime = 1f / 60;
            // 批处理没有获得焦点的 Game 窗口，临时允许模拟设备输入；不修改工程配置资产。
            originalSettings = InputSystem.settings;
            // Input System 会销毁 HideAndDontSave 默认设置，先保护原对象以便测试后还原。
            previousSettingsFlags = originalSettings.hideFlags;
            originalSettings.hideFlags = HideFlags.DontUnloadUnusedAsset;
            testSettings = Object.Instantiate(originalSettings);
            testSettings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
            testSettings.updateMode = InputSettings.UpdateMode.ProcessEventsInDynamicUpdate;
#if UNITY_EDITOR
            testSettings.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
#endif
            InputSystem.settings = testSettings;
            previousRunInBackground = Application.runInBackground;
            Application.runInBackground = true;
            keyboard = InputSystem.AddDevice<Keyboard>();
            mouse = InputSystem.AddDevice<Mouse>();
#if UNITY_EDITOR
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode("Assets/_Game/Scenes/CombatSandbox.unity",
                new LoadSceneParameters(LoadSceneMode.Single));
#else
            Assert.Ignore("本组测试需在 Unity Editor Play Mode 中加载工程场景。");
#endif
            player = GameObject.Find("Player").transform;
            // 原有回归保留静止靶子的测试前提；敌人联测会显式启用场景中的真实组件。
            var enemy = GameObject.Find("TargetCenter").GetComponent<UnityARPG.Enemy.EnemyAttackController>();
            if (enemy != null)
                enemy.enabled = false;
            reader = player.GetComponent<PlayerInputReader>();
            motor = player.GetComponent<PlayerMotor>();
            controller = player.GetComponent<CharacterController>();
            yield return null;
            reader.SendMessage("OnApplicationFocus", true);
            yield return Capture();
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            if (reader != null)
                reader.enabled = false;
            if (keyboard != null)
                InputSystem.RemoveDevice(keyboard);
            if (mouse != null)
                InputSystem.RemoveDevice(mouse);
            Time.captureDeltaTime = previousCaptureDelta;
            Application.runInBackground = previousRunInBackground;
            InputSystem.settings = originalSettings;
            originalSettings.hideFlags = previousSettingsFlags;
            Object.Destroy(testSettings);
            bindingPreferences.Dispose();
            yield return null;
        }

        [UnityTest]
        public IEnumerator WalkSprintAndDiagonalHaveExpectedSpeeds()
        {
            Teleport(new Vector3(-6, 0, -6));
            SetKeys(Key.W);
            yield return Frames(30);
            var start = player.position;
            yield return Frames(60);
            Assert.That(HorizontalDistance(start, player.position), Is.EqualTo(3.5f).Within(0.12f));

            Teleport(new Vector3(-6, 0, -6));
            SetKeys(Key.W, Key.D);
            yield return Frames(30);
            start = player.position;
            yield return Frames(60);
            Assert.That(HorizontalDistance(start, player.position), Is.EqualTo(3.5f).Within(0.12f));

            Teleport(new Vector3(-6, 0, -6));
            SetKeys(Key.W, Key.LeftCtrl);
            yield return Frames(30);
            start = player.position;
            yield return Frames(60);
            Assert.That(HorizontalDistance(start, player.position), Is.EqualTo(5.5f).Within(0.15f));
            SetKeys(Key.W);
            yield return Frames(30);
            Assert.That(motor.PlanarVelocity.magnitude, Is.EqualTo(3.5f).Within(0.02f));
        }

        [UnityTest]
        public IEnumerator AccelerationBrakingAndTurningAreGradual()
        {
            Teleport(new Vector3(-6, 0, -6));
            SetKeys(Key.D);
            yield return Frames(2);
            Assert.That(motor.PlanarVelocity.magnitude, Is.GreaterThan(0).And.LessThan(3.5f));
            Assert.That(Quaternion.Angle(Quaternion.identity, player.rotation), Is.GreaterThan(0).And.LessThan(30));
            yield return Frames(30);
            Assert.That(Vector3.Dot(player.forward, Vector3.right), Is.GreaterThan(0.99f));
            SetKeys();
            yield return Frames(2);
            Assert.That(motor.PlanarVelocity.magnitude, Is.GreaterThan(0).And.LessThan(3.5f));
            yield return Frames(30);
            Assert.That(motor.PlanarVelocity.magnitude, Is.LessThan(0.001f));
            var stopped = player.position;
            yield return Frames(30);
            Assert.That(HorizontalDistance(stopped, player.position), Is.LessThan(0.001f));
        }

        [UnityTest]
        public IEnumerator MovementUsesProjectedCameraDirection()
        {
            Teleport(new Vector3(-6, 0, -6));
            var rig = GameObject.Find("PlayerCameraRig");
            rig.GetComponent<PlayerCameraController>().enabled = false;
            rig.transform.rotation = Quaternion.Euler(70, 90, 0);
            var start = player.position;
            SetKeys(Key.W);
            yield return Frames(60);
            Assert.That(player.position.x - start.x, Is.GreaterThan(2.8f));
            Assert.That(Mathf.Abs(player.position.z - start.z), Is.LessThan(0.03f));
            Assert.That(Mathf.Abs(player.position.y), Is.LessThan(0.1f));
        }

        [UnityTest]
        public IEnumerator GravityGroundWallAndTargetCollisionsWork()
        {
            Teleport(new Vector3(2, 3, -3));
            SetKeys();
            yield return Frames(90);
            Assert.That(player.position.y, Is.EqualTo(0).Within(0.08f));
            Assert.That(motor.IsGrounded, Is.True);
            SetKeys(Key.D, Key.LeftCtrl);
            yield return Frames(180);
            Assert.That(player.position.x, Is.InRange(9.5f, 9.75f));
            Assert.That(player.position.y, Is.EqualTo(0).Within(0.08f));

            Teleport(Vector3.zero);
            SetKeys(Key.W, Key.LeftCtrl);
            yield return Frames(120);
            Assert.That(player.position.z, Is.InRange(4.1f, 4.5f));
            Assert.That(motor.IsGrounded, Is.True);
        }

        [UnityTest]
        public IEnumerator FocusLossAndDisableClearMotionAndRecaptureConsumesClick()
        {
            Teleport(new Vector3(-6, 0, -6));
            SetKeys(Key.W, Key.LeftCtrl);
            yield return Frames(30);
            reader.SendMessage("OnApplicationFocus", false);
            Assert.That(reader.Move, Is.EqualTo(Vector2.zero));
            Assert.That(reader.SprintHeld, Is.False);
            Assert.That(motor.PlanarVelocity, Is.EqualTo(Vector3.zero));
            var stopped = player.position;
            yield return Frames(20);
            Assert.That(HorizontalDistance(stopped, player.position), Is.LessThan(0.001f));

            SetKeys();
            reader.SendMessage("OnApplicationFocus", true);
            yield return Frames(2);
            Assert.That(reader.IsGameplayActive, Is.False);
            yield return ResumeAfterFocus();
            Assert.That(reader.LightAttackPressed, Is.False);
            InputSystem.QueueStateEvent(mouse, new MouseState().WithButton(MouseButton.Left));
            var nextClickObserved = false;
            for (var i = 0; i < 3; i++)
            {
                yield return null;
                nextClickObserved |= reader.LightAttackPressed;
            }
            Assert.That(nextClickObserved, Is.True, "恢复控制后，下一次普通点击仍应正常读取。");
            InputSystem.QueueStateEvent(mouse, new MouseState());
            SetKeys(Key.D, Key.LeftCtrl);
            yield return Frames(20);
            reader.enabled = false;
            stopped = player.position;
            yield return Frames(20);
            Assert.That(motor.PlanarVelocity, Is.EqualTo(Vector3.zero));
            Assert.That(HorizontalDistance(stopped, player.position), Is.LessThan(0.001f));
            reader.enabled = true;
            reader.SendMessage("OnApplicationFocus", true);
            Assert.That(reader.IsGameplayActive, Is.False);
            yield return Capture();
            yield return Frames(20);
            Assert.That(HorizontalDistance(stopped, player.position), Is.LessThan(0.001f));
            SetKeys();
            yield return Frames(2);
            SetKeys(Key.D, Key.LeftCtrl);
            yield return Frames(20);
            Assert.That(HorizontalDistance(stopped, player.position), Is.GreaterThan(0.5f));
        }

        [UnityTest]
        public IEnumerator ReservedKeysDoNotMovePauseOrUnlock()
        {
            var start = player.position;
            // Esc 已由 UI2 实现暂停，另由暂停测试覆盖；其余预留输入继续验证无副作用。
            SetKeys(Key.Tab, Key.Q, Key.E);
            yield return Frames(15);
            Assert.That(Time.timeScale, Is.EqualTo(1));
            Assert.That(reader.IsGameplayActive, Is.True);
            Assert.That(HorizontalDistance(start, player.position), Is.LessThan(0.001f));
#if UNITY_EDITOR
            var asset = AssetDatabase.LoadAssetAtPath<InputActionAsset>("Assets/_Game/Input/PlayerControls.inputactions");
            Assert.That(asset.FindAction("Gameplay/LockTarget").bindings[0].path, Is.EqualTo("<Mouse>/middleButton"));
            Assert.That(asset.FindAction("Gameplay/Sprint").bindings[0].path, Is.EqualTo("<Keyboard>/leftCtrl"));
            Assert.That(asset.FindAction("Gameplay/Dodge").bindings[0].path, Is.EqualTo("<Keyboard>/leftShift"));
            Assert.That(asset.FindAction("Gameplay/Menu").bindings[0].path, Is.EqualTo("<Keyboard>/escape"));
#endif
        }

        [UnityTest]
        public IEnumerator FreeCameraFollowsWithoutTurningIdlePlayer()
        {
            var rig = GameObject.Find("PlayerCameraRig").transform;
            var camera = UnityEngine.Camera.main.transform;
            var initialFacing = player.rotation;
            var initialYaw = rig.eulerAngles.y;
            InputSystem.QueueDeltaStateEvent(mouse.delta, new Vector2(100, 0));
            yield return Frames(3);
            Assert.That(Mathf.DeltaAngle(initialYaw, rig.eulerAngles.y), Is.EqualTo(12).Within(0.1f));
            Assert.That(Quaternion.Angle(initialFacing, player.rotation), Is.LessThan(0.01f));
            SetKeys(Key.W);
            yield return Frames(50);
            SetKeys();
            yield return Frames(60);
            Assert.That(Vector3.Distance(rig.position, player.Find("CameraTarget").position), Is.LessThan(0.001f));
            Assert.That(Vector3.Distance(camera.position, rig.position), Is.EqualTo(3.5f).Within(0.05f));
            Assert.That(Vector3.Dot(camera.forward, rig.forward), Is.GreaterThan(0.999f));
        }

        [UnityTest]
        public IEnumerator CameraClampsPitchAndIgnoresLookWhileUnfocused()
        {
            var rig = GameObject.Find("PlayerCameraRig").transform;
            InputSystem.QueueDeltaStateEvent(mouse.delta, new Vector2(0, 10000));
            yield return Frames(3);
            Assert.That(Mathf.DeltaAngle(0, rig.eulerAngles.x), Is.EqualTo(-30).Within(0.1f));
            InputSystem.QueueDeltaStateEvent(mouse.delta, new Vector2(0, -10000));
            yield return Frames(3);
            Assert.That(Mathf.DeltaAngle(0, rig.eulerAngles.x), Is.EqualTo(65).Within(0.1f));
            reader.SendMessage("OnApplicationFocus", false);
            var rotation = rig.rotation;
            InputSystem.QueueDeltaStateEvent(mouse.delta, new Vector2(500, 500));
            yield return Frames(3);
            Assert.That(Quaternion.Angle(rotation, rig.rotation), Is.LessThan(0.01f));
        }

        [UnityTest]
        public IEnumerator CameraMouseDeltaIsIndependentOfTimeStep()
        {
            var rig = GameObject.Find("PlayerCameraRig").transform;
            foreach (var step in new[] { 1f / 30, 1f / 120 })
            {
                Time.captureDeltaTime = step;
                var initialYaw = rig.eulerAngles.y;
                InputSystem.QueueDeltaStateEvent(mouse.delta, new Vector2(20, 0));
                yield return Frames(3);
                Assert.That(Mathf.DeltaAngle(initialYaw, rig.eulerAngles.y), Is.EqualTo(2.4f).Within(0.05f));
            }
        }

        [UnityTest]
        public IEnumerator CameraAvoidsWallAndRecoversGradually()
        {
            var camera = UnityEngine.Camera.main;
            camera.aspect = 16f / 9;
            var rig = GameObject.Find("PlayerCameraRig").transform;
            InputSystem.QueueDeltaStateEvent(mouse.delta, new Vector2(0, 125));
            yield return Frames(5);
            SetKeys(Key.S, Key.LeftCtrl);
            for (var i = 0; i < 100; i++)
            {
                yield return null;
                AssertCameraClear(camera);
            }
            SetKeys();
            yield return Frames(30);
            var compressedDistance = Vector3.Distance(camera.transform.position, rig.position);
            Assert.That(compressedDistance, Is.LessThan(1), "背靠南墙时镜头应缩到墙内侧。");

            // 转向空旷方向后观察实际镜头恢复过程，不直接修改 Cinemachine 内部状态。
            InputSystem.QueueDeltaStateEvent(mouse.delta, new Vector2(750, 0));
            yield return Frames(3);
            var recoveringDistance = Vector3.Distance(camera.transform.position, rig.position);
            Assert.That(recoveringDistance, Is.GreaterThan(compressedDistance + 0.05f).And.LessThan(3.4f));
            for (var i = 0; i < 60; i++)
            {
                yield return null;
                AssertCameraClear(camera);
                var distance = Vector3.Distance(camera.transform.position, rig.position);
                Assert.That(distance, Is.GreaterThanOrEqualTo(recoveringDistance - 0.005f));
                recoveringDistance = distance;
            }
            Assert.That(recoveringDistance, Is.EqualTo(3.5f).Within(0.05f));
        }

        [UnityTest]
        public IEnumerator CameraAvoidsCornerDuringFullOrbit()
        {
            Teleport(new Vector3(9.45f, 0, 9.45f));
            var camera = UnityEngine.Camera.main;
            camera.aspect = 16f / 9;
            var rig = GameObject.Find("PlayerCameraRig").transform;
            InputSystem.QueueDeltaStateEvent(mouse.delta, new Vector2(0, 125));
            yield return Frames(60);
            for (var step = 1; step <= 24; step++)
            {
                InputSystem.QueueDeltaStateEvent(mouse.delta, new Vector2(125, 0));
                for (var frame = 0; frame < 3; frame++)
                {
                    yield return null;
                    AssertCameraClear(camera);
                }
                if (step == 15)
                    Assert.That(Vector3.Distance(camera.transform.position, rig.position), Is.LessThan(1));
            }
        }

        [UnityTest]
        public IEnumerator CameraAvoidsGroundAndRestoresDistanceAtHighPitch()
        {
            var camera = UnityEngine.Camera.main;
            camera.aspect = 16f / 9;
            var rig = GameObject.Find("PlayerCameraRig").transform;
            InputSystem.QueueDeltaStateEvent(mouse.delta, new Vector2(0, 10000));
            yield return Frames(5);
            Assert.That(Mathf.DeltaAngle(0, rig.eulerAngles.x), Is.EqualTo(-30).Within(0.1f));
            Assert.That(Vector3.Distance(camera.transform.position, rig.position), Is.LessThan(3.4f));
            Assert.That(camera.transform.position.y, Is.GreaterThanOrEqualTo(0.24f));
            AssertCameraClear(camera);
            InputSystem.QueueDeltaStateEvent(mouse.delta, new Vector2(0, -10000));
            for (var i = 0; i < 60; i++)
            {
                yield return null;
                AssertCameraClear(camera);
            }
            Assert.That(Vector3.Distance(camera.transform.position, rig.position), Is.EqualTo(3.5f).Within(0.05f));
        }

        [UnityTest]
        public IEnumerator CameraIgnoresCharactersAndTriggerVolumes()
        {
            var camera = UnityEngine.Camera.main;
            var rig = GameObject.Find("PlayerCameraRig").transform;
            var follow = GameObject.Find("FreeCamera").GetComponent<CinemachineThirdPersonFollow>();
            InputSystem.QueueDeltaStateEvent(mouse.delta, new Vector2(0, 125));
            yield return Frames(5);
            var target = GameObject.Find("TargetCenter");
            target.transform.position = player.position - rig.forward * 1.7f;
            var volume = new GameObject("CameraTriggerTest");
            try
            {
                volume.layer = LayerMask.NameToLayer("CameraObstacle");
                volume.transform.position = rig.position - rig.forward;
                volume.AddComponent<BoxCollider>().isTrigger = true;
                Physics.SyncTransforms();
                Assert.That(Physics.Raycast(rig.position, -rig.forward, out var hit, 3.5f,
                    1 << target.layer, QueryTriggerInteraction.Ignore), Is.True);
                Assert.That(hit.collider.gameObject, Is.EqualTo(target));
                yield return Frames(60);
                Assert.That(follow.CurrentObstacle, Is.Null);
                Assert.That(Vector3.Distance(camera.transform.position, rig.position), Is.EqualTo(3.5f).Within(0.05f));
                AssertCameraClear(camera);
            }
            finally
            {
                Object.Destroy(volume);
            }
        }

        private static void AssertCameraClear(UnityEngine.Camera camera)
        {
            var mask = LayerMask.GetMask("CameraObstacle");
            Assert.That(mask, Is.Not.Zero);
            Assert.That(Physics.CheckSphere(camera.transform.position, 0.23f, mask, QueryTriggerInteraction.Ignore),
                Is.False, "相机周围应保留约 0.25 米的实体间距。");
            // 除相机中心外检查当前近裁剪面的四角，避免中心在外而画面边缘穿墙。
            var corners = new Vector3[4];
            camera.CalculateFrustumCorners(new Rect(0, 0, 1, 1), camera.nearClipPlane,
                UnityEngine.Camera.MonoOrStereoscopicEye.Mono, corners);
            foreach (var corner in corners)
                Assert.That(Physics.Linecast(camera.transform.position, camera.transform.TransformPoint(corner),
                    mask, QueryTriggerInteraction.Ignore), Is.False, "近裁剪面不得切入环境表面。");
        }

        private IEnumerator Capture()
        {
            if (reader.IsGameplayActive) { yield return Frames(2); yield break; }
            InputSystem.QueueStateEvent(mouse, new MouseState().WithButton(MouseButton.Left));
            for (var i = 0; i < 3; i++)
            {
                yield return null;
                Assert.That(reader.LightAttackPressed, Is.False);
            }
            Assert.That(reader.IsGameplayActive, Is.True);
            InputSystem.QueueStateEvent(mouse, new MouseState());
            yield return Frames(2);
        }

        private void Teleport(Vector3 position)
        {
            motor.enabled = false;
            controller.enabled = false;
            player.SetPositionAndRotation(position, Quaternion.identity);
            controller.enabled = true;
            motor.enabled = true;
            Physics.SyncTransforms();
        }

        private void SetKeys(params Key[] keys)
        {
            InputSystem.QueueStateEvent(keyboard, new KeyboardState(keys));
        }

        private static IEnumerator Frames(int count)
        {
            for (var i = 0; i < count; i++)
                yield return null;
        }

        private static float HorizontalDistance(Vector3 start, Vector3 end)
        {
            return Vector3.ProjectOnPlane(end - start, Vector3.up).magnitude;
        }
    }
}
