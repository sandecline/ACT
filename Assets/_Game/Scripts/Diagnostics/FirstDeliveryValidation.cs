#if UNITY_EDITOR || DEVELOPMENT_BUILD
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityARPG.Combat;
using UnityARPG.Input;
using UnityARPG.Player;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace UnityARPG.Diagnostics
{
    // 仅开发构建中显式传入参数才创建，不改变普通启动的控制和界面。
    public sealed partial class FirstDeliveryValidation : MonoBehaviour
    {
        [Serializable]
        private sealed class Sample
        {
            public string mode;
            public int requestedFps, frames;
            public double gameSeconds, realSeconds, measuredFps;
            public float distance, equivalentTwoSecondDistance, maximumFrameMilliseconds;
        }

        [Serializable]
        private sealed class Evidence
        {
            public string utc, unityVersion, buildGuid, scene, cpu, gpu, graphicsApi, quality;
            public int screenWidth, screenHeight, memoryMB, gpuMemoryMB;
            public bool passed, development, batchMode, syntheticInput = true;
            public bool combatRequested, combatValidated;
            public bool encounterRequested, encounterValidated;
            public bool configValidated;
            public bool menuRequested, menuValidated, continuationValidated, settingsRestartValidated, quitRequested;
            public int encounterResets;
            public string limitation = "批处理图形运行、模拟键鼠与焦点回调；不是实体键鼠验收或完整性能基准。";
            public List<Sample> samples = new();
            public List<CombatSample> combatSamples = new();
            public List<CombatFrameWindow> challengeFrames = new();
            public SustainedRun sustained;
            public List<EncounterSample> encounterSamples = new();
            public List<string> checks = new();
            public List<string> errors = new();
        }

        private readonly Evidence evidence = new();
        private string outputDirectory;
        private Keyboard keyboard;
        private Mouse mouse;
        private Transform player;
        private PlayerInputReader input;
        private PlayerMotor motor;
        private CharacterController controller;
        private TargetLockController targetLock;
        private InputSettings originalSettings;
        private InputSettings validationSettings;
        private HideFlags previousSettingsFlags;
        private bool finished;
        private bool validateCombat;
        private bool validateEncounter;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Bootstrap()
        {
            var arguments = Environment.GetCommandLineArgs();
            var config = Array.IndexOf(arguments, "-unityarpg-validate-config") >= 0;
            var menu = Array.IndexOf(arguments, "-unityarpg-validate-menu") >= 0;
            var encounter = menu || Array.IndexOf(arguments, "-unityarpg-validate-encounter") >= 0;
            var combat = encounter || Array.IndexOf(arguments, "-unityarpg-validate-combat") >= 0;
            if (!config && !combat && Array.IndexOf(arguments, "-unityarpg-validate") < 0)
                return;
            if (GameObject.Find("FirstDeliveryValidation") != null)
                return;
            var index = Array.IndexOf(arguments, "-validationOutput");
            var directory = index >= 0 && index + 1 < arguments.Length ? arguments[index + 1]
                : Path.Combine(Path.GetDirectoryName(Application.dataPath), $"Validation-{DateTime.UtcNow:yyyyMMdd-HHmmss}");
            var runner = new GameObject("FirstDeliveryValidation").AddComponent<FirstDeliveryValidation>();
            runner.outputDirectory = Path.GetFullPath(directory);
            runner.validateCombat = combat;
            runner.validateEncounter = encounter;
            runner.validateMenu = menu;
            runner.validateConfig = config;
            runner.measureSustained = config && Array.IndexOf(arguments, "-unityarpg-sustain") >= 0;
            if (encounter || config)
                DontDestroyOnLoad(runner.gameObject);
        }

        private IEnumerator Start()
        {
            Directory.CreateDirectory(outputDirectory);
            Application.logMessageReceived += OnLog;
            StartCoroutine(Watchdog());
            evidence.utc = DateTime.UtcNow.ToString("O");
            evidence.unityVersion = Application.unityVersion;
            evidence.buildGuid = Application.buildGUID;
            evidence.scene = SceneManager.GetActiveScene().name;
            evidence.screenWidth = Screen.width;
            evidence.screenHeight = Screen.height;
            evidence.cpu = SystemInfo.processorType;
            evidence.gpu = SystemInfo.graphicsDeviceName;
            evidence.graphicsApi = SystemInfo.graphicsDeviceType.ToString();
            evidence.memoryMB = SystemInfo.systemMemorySize;
            evidence.gpuMemoryMB = SystemInfo.graphicsMemorySize;
            evidence.quality = QualitySettings.names[QualitySettings.GetQualityLevel()];
            evidence.development = Debug.isDebugBuild;
            evidence.batchMode = Application.isBatchMode;
            evidence.combatRequested = validateCombat;
            evidence.encounterRequested = validateEncounter;
            Check(SystemInfo.graphicsDeviceType != GraphicsDeviceType.Null, "使用真实图形设备而非 Null 渲染器");
            if (measureSustained)
            {
                yield return MeasureSustainedCombat();
                yield break;
            }
            var measureMotion = validateConfig &&
                Array.IndexOf(Environment.GetCommandLineArgs(), "-unityarpg-measure-motion") >= 0;
            if (validateConfig && !measureMotion)
            {
                yield return ValidateConfig();
                yield break;
            }
            if (measureMotion)
            {
                // 沿用独立验证副本的隔离按键，真实进入训练场再执行直道测量。
                SetupValidationInput();
                yield return FocusMain();
                yield return UiClick("StartPractice");
                yield return WaitScene("CombatSandbox");
            }
            else if (validateMenu)
            {
                SetupValidationInput();
                yield return ValidateMenuStartup();
                if (restartProbe) yield break;
            }
            Check(SceneManager.GetActiveScene().name == "CombatSandbox", "测量场景为 CombatSandbox");
            BindPlayer();
            // 基础测量先隔离敌人；阶段 3 入口随后重载原场景，恢复敌人默认行为。
            var enemy = GameObject.Find("TargetCenter").GetComponent<UnityARPG.Enemy.EnemyAttackController>();
            if (enemy != null)
                enemy.enabled = false;
            Check(enemy == null || !enemy.enabled, "基础移动和攻击测量暂时隔离敌人自主攻击");

            if (!validateMenu && !measureMotion) SetupValidationInput();
            QualitySettings.vSyncCount = 0;
            Time.captureDeltaTime = 0;
            Time.timeScale = 1;
            input.SendMessage("OnApplicationFocus", true);
            yield return Capture();
            evidence.screenWidth = Screen.width;
            evidence.screenHeight = Screen.height;

            foreach (var rate in new[] { 30, 60, 120 })
            foreach (var sprint in new[] { false, true })
            {
                Application.targetFrameRate = rate;
                SetKeys();
                Teleport(new Vector3(-6, 0, -7));
                yield return new WaitForSecondsRealtime(2);
                SetKeys(sprint ? new[] { Key.W, Key.LeftCtrl } : new[] { Key.W });
                yield return new WaitForSecondsRealtime(0.6f);
                Check(Mathf.Abs(motor.PlanarVelocity.magnitude - (sprint ? 5.5f : 3.5f)) < 0.05f,
                    $"{rate} FPS 请求下 {(sprint ? "奔跑" : "步行")} 已进入匀速");
                var start = player.position;
                var gameStart = Time.timeAsDouble;
                var realStart = Time.realtimeSinceStartupAsDouble;
                var sample = new Sample { mode = sprint ? "Sprint" : "Walk", requestedFps = rate };
                var touchedWall = false;
                while (Time.timeAsDouble - gameStart < 2)
                {
                    yield return null;
                    sample.frames++;
                    sample.maximumFrameMilliseconds = Mathf.Max(sample.maximumFrameMilliseconds, Time.unscaledDeltaTime * 1000);
                    touchedWall |= (controller.collisionFlags & CollisionFlags.Sides) != 0;
                }
                sample.gameSeconds = Time.timeAsDouble - gameStart;
                sample.realSeconds = Time.realtimeSinceStartupAsDouble - realStart;
                sample.measuredFps = sample.frames / sample.realSeconds;
                sample.distance = Vector3.ProjectOnPlane(player.position - start, Vector3.up).magnitude;
                sample.equivalentTwoSecondDistance = sample.distance * (float)(2 / sample.gameSeconds);
                evidence.samples.Add(sample);
                Check(!touchedWall, $"{rate} FPS 请求下 {sample.mode} 测量段无水平碰撞");
                Check(Mathf.Abs(sample.equivalentTwoSecondDistance - (sprint ? 11 : 7)) < (sprint ? 11 : 7) * 0.05f,
                    $"{rate} FPS 请求下 {sample.mode} 的两秒等效距离误差小于 5%");
            }
            foreach (var mode in new[] { "Walk", "Sprint" })
            {
                var min = float.PositiveInfinity;
                var max = 0f;
                foreach (var sample in evidence.samples)
                    if (sample.mode == mode)
                    {
                        min = Mathf.Min(min, sample.equivalentTwoSecondDistance);
                        max = Mathf.Max(max, sample.equivalentTwoSecondDistance);
                    }
                Check((max - min) / min <= 0.05f, $"{mode} 跨帧率两秒等效位移差不超过 5%");
            }

            SetKeys();
            Teleport(new Vector3(0, 0, -5));
            Application.targetFrameRate = 60;
            yield return new WaitForSecondsRealtime(0.7f);
            yield return MiddleClick();
            Check(targetLock.IsLocked && targetLock.CurrentTarget.name == "TargetCenter", "独立程序中键锁定中间目标");
            yield return new WaitForSecondsRealtime(0.7f);
            CaptureImage("LockedView.png");
            InputSystem.QueueDeltaStateEvent(mouse.delta, new Vector2(80, 0));
            yield return null;
            yield return null;
            Check(targetLock.IsLocked && targetLock.CurrentTarget.name == "TargetRight", "独立程序横向拨动切换到右侧目标");
            SetKeys(Key.W, Key.LeftCtrl);
            yield return new WaitForSecondsRealtime(0.1f);
            input.SendMessage("OnApplicationFocus", false);
            Check(!targetLock.IsLocked && motor.PlanarVelocity == Vector3.zero, "失焦回调清空锁定与水平速度");
            SetKeys();
            yield return ResumeAfterFocus();
            Check(!targetLock.IsLocked, "手动继续不自动锁回目标");
            if (validateCombat)
                yield return ValidateCombat();
            if (validateEncounter)
                yield return ValidateEncounter();
            if (validateMenu)
            {
                yield return ValidateContinuation();
                yield return ValidateMenuFinish();
                yield break;
            }
            Finish(true);
        }

        private IEnumerator Capture()
        {
            if (input.IsGameplayActive) { yield return UiFrames(); yield break; }
            InputSystem.QueueStateEvent(mouse, new MouseState().WithButton(MouseButton.Left));
            yield return null;
            yield return null;
            Check(input.IsGameplayActive && !input.LightAttackPressed, "点击恢复控制且消费攻击输入");
            InputSystem.QueueStateEvent(mouse, new MouseState());
            yield return null;
        }

        private IEnumerator MiddleClick()
        {
            InputSystem.QueueStateEvent(mouse, new MouseState().WithButton(MouseButton.Middle));
            yield return null;
            yield return null;
            InputSystem.QueueStateEvent(mouse, new MouseState());
            yield return null;
        }

        private void SetKeys(params Key[] keys) => InputSystem.QueueStateEvent(keyboard, new KeyboardState(keys));

        private void Teleport(Vector3 position)
        {
            motor.enabled = false;
            controller.enabled = false;
            player.SetPositionAndRotation(position, Quaternion.identity);
            controller.enabled = true;
            motor.enabled = true;
            Physics.SyncTransforms();
        }

        private void CaptureImage(string name)
        {
            Canvas.ForceUpdateCanvases();
            foreach (var label in FindObjectsByType<UnityEngine.UI.Text>(FindObjectsSortMode.None)) label.SetAllDirty();
            Canvas.ForceUpdateCanvases();
            // 主菜单相机不使用 MainCamera 标签，沿用场景实际相机采集。
            var camera = UnityEngine.Camera.main != null ? UnityEngine.Camera.main : FindFirstObjectByType<UnityEngine.Camera>();
            var texture = new RenderTexture(1920, 1080, 24);
            var image = new Texture2D(1920, 1080, TextureFormat.RGB24, false);
            var previousActive = RenderTexture.active;
            var aspect = camera.aspect;
            try
            {
                texture.Create();
                camera.aspect = 1920f / 1080;
                RenderPipeline.SubmitRenderRequest(camera, new RenderPipeline.StandardRequest { destination = texture });
                RenderTexture.active = texture;
                image.ReadPixels(new Rect(0, 0, 1920, 1080), 0, 0);
                image.Apply();
                File.WriteAllBytes(Path.Combine(outputDirectory, name), image.EncodeToPNG());
            }
            finally
            {
                camera.aspect = aspect;
                RenderTexture.active = previousActive;
                texture.Release();
                Destroy(texture);
                Destroy(image);
            }
        }

        private void Check(bool condition, string description)
        {
            if (!condition)
                throw new InvalidOperationException(description);
            evidence.checks.Add(description);
            if (validateMenu) Debug.Log("[Menu-UI7] " + description);
        }

        private void OnLog(string message, string trace, LogType type)
        {
            if (finished || (type != LogType.Error && type != LogType.Exception && type != LogType.Assert))
                return;
            evidence.errors.Add(message + "\n" + trace);
            Finish(false);
        }

        private IEnumerator Watchdog()
        {
            var timeout = measureSustained ? 260 : validateMenu ? 420 : validateEncounter ? 300 : validateCombat ? 180 : 120;
            yield return new WaitForSecondsRealtime(timeout);
            if (!finished)
            {
                evidence.errors.Add($"验证超过 {timeout} 秒，未完成项目不记为通过。");
                Finish(false);
            }
        }

        private void Finish(bool passed, bool quit = true)
        {
            if (finished)
                return;
            finished = true;
            Application.logMessageReceived -= OnLog;
            evidence.passed = passed && evidence.errors.Count == 0;
            if (validateMenu) RestoreValidationPreferences(!evidence.passed || restartProbe);
            File.WriteAllText(Path.Combine(outputDirectory, "PlayerRun.json"), JsonUtility.ToJson(evidence, true), new UTF8Encoding(false));
            if (input != null)
                input.enabled = false;
            if (keyboard != null) InputSystem.RemoveDevice(keyboard);
            if (mouse != null) InputSystem.RemoveDevice(mouse);
            if (originalSettings != null)
            {
                InputSystem.settings = originalSettings;
                originalSettings.hideFlags = previousSettingsFlags;
                Destroy(validationSettings);
            }
            Debug.Log($"[FirstDelivery] PLAYER {(evidence.passed ? "PASS" : "FAIL")}: {outputDirectory}");
            if (quit) Application.Quit(evidence.passed ? 0 : 1);
        }

        private void SetupValidationInput()
        {
            originalSettings = InputSystem.settings;
            previousSettingsFlags = originalSettings.hideFlags;
            originalSettings.hideFlags = HideFlags.DontUnloadUnusedAsset;
            validationSettings = Instantiate(originalSettings);
            validationSettings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
            InputSystem.settings = validationSettings;
            keyboard = InputSystem.AddDevice<Keyboard>();
            mouse = InputSystem.AddDevice<Mouse>();
            Application.runInBackground = true;
        }
    }
}
#endif
