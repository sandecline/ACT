using System;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace UnityARPG.Editor
{
    public static class FirstDeliveryBuild
    {
        [Serializable]
        private sealed class BuildEvidence
        {
            public string utc, unityVersion, outputPath, result, backend, target, buildGuid, milestone, validationScope;
            public string[] scenes;
            public bool development;
            public ulong totalBytes;
            public int errors, warnings;
            public double durationSeconds;
        }

        [MenuItem("UnityARPG/Build/Build First Delivery Windows64")]
        public static void BuildWindows() => BuildWindowsForMilestone("FirstDelivery", false);

        [MenuItem("UnityARPG/Build/Build Basic Combat Windows64")]
        public static void BuildBasicCombatWindows() => BuildWindowsForMilestone("BasicCombat-2D", true);

        [MenuItem("UnityARPG/Build/Build Combat Loop Windows64")]
        public static void BuildCombatLoopWindows() => BuildWindowsForMilestone("CombatLoop-3D1", true, true);

        // 独立运行验证重建时使用独立报告名，保留 3D1 的构建证据。
        public static void BuildCombatLoopValidationWindows() => BuildWindowsForMilestone("CombatLoop-3D2", true, true);

        [MenuItem("UnityARPG/Build/Build Continuation Windows64")]
        public static void BuildContinuationWindows() => BuildWindowsForMilestone("Continuation-4E1", true, true, true);

        [MenuItem("UnityARPG/Build/Build Menu Windows64")]
        public static void BuildMenuWindows() => BuildWindowsForMilestone("Menu-UI6", true, true, true, true);

        public static void BuildMenuValidationWindows() => BuildWindowsForMilestone("Menu-UI7", true, true, true, true);

        [MenuItem("UnityARPG/Build/Build Combat Config Windows64")]
        public static void BuildCombatConfigWindows() =>
            BuildWindowsForMilestone("Combat-C16c", true, true, true, true);

        private static void BuildWindowsForMilestone(string milestone, bool validateCombat,
            bool validateEncounter = false, bool validateContinuation = false, bool includeMenu = false)
        {
            if (Application.unityVersion != "6000.3.24f1"
                || PlayerSettings.GetScriptingBackend(NamedBuildTarget.Standalone) != ScriptingImplementation.Mono2x)
                throw new InvalidOperationException("Windows 构建需要既定 Unity 版本与 Mono 后端，不自动升级或迁移。");
            if (!BuildPipeline.IsBuildTargetSupported(BuildTargetGroup.Standalone, BuildTarget.StandaloneWindows64))
                throw new InvalidOperationException("本机缺少 Windows x86-64 构建支持。");
            if (!File.Exists(CombatSandboxBuilder.ScenePath))
                throw new InvalidOperationException("缺少 CombatSandbox 场景。");
            if (validateCombat)
            {
                if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
                    return;
                var scene = EditorSceneManager.OpenScene(CombatSandboxBuilder.ScenePath, OpenSceneMode.Single);
                if (includeMenu) { DeathMenuSetup.Validate(scene); BindingSettingsSetup.Validate(scene); MenuAudioSetup.Validate(scene); AudioSettingsSetup.Validate(scene); }
                // 仅复用校验链，不调用安装器，避免构建时恢复用户已调整的配置。
                if (validateContinuation)
                {
                    DodgeContinuationSetup.Validate(scene);
                    Debug.Log($"[{milestone}] VALIDATION PASS: cancellation and continuation configuration verified.");
                }
                else if (validateEncounter)
                    PlayerDodgeSetup.Validate(scene);
                else
                    ChargedHeavySetup.Validate(scene);
            }

            if (includeMenu)
            {
                MainMenuSetup.ValidateBuildScenes();
                MainMenuSetup.Validate(EditorSceneManager.OpenScene(MainMenuSetup.ScenePath, OpenSceneMode.Single));
                SettingsMenuSetup.Validate(SceneManager.GetActiveScene());
                BindingSettingsSetup.Validate(SceneManager.GetActiveScene());
                MenuAudioSetup.Validate(SceneManager.GetActiveScene());
                AudioSettingsSetup.Validate(SceneManager.GetActiveScene());
            }
            else if (!File.Exists(MainMenuSetup.ScenePath))
            {
                // 菜单安装前沿用旧灰盒入口；安装后旧构建仍只打灰盒，不再改动菜单启动顺序。
                var scenes = EditorBuildSettings.scenes.Where(item => item.path != CombatSandboxBuilder.ScenePath)
                    .Select(item => new EditorBuildSettingsScene(item.path,
                        item.path == "Assets/Scenes/SampleScene.unity" ? false : item.enabled)).ToList();
                scenes.Insert(0, new EditorBuildSettingsScene(CombatSandboxBuilder.ScenePath, true));
                EditorBuildSettings.scenes = scenes.ToArray();
            }
            var folder = Path.GetFullPath($"Builds/Windows/UnityARPG-{DateTime.UtcNow:yyyyMMdd-HHmmss-fff}");
            if (Directory.Exists(folder))
                throw new IOException("构建输出目录已存在，未覆盖。");
            Directory.CreateDirectory(folder);
            var scenePaths = includeMenu ? new[] { MainMenuSetup.ScenePath, CombatSandboxBuilder.ScenePath }
                : new[] { CombatSandboxBuilder.ScenePath };
            var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
            {
                scenes = scenePaths,
                locationPathName = Path.Combine(folder, "UnityARPG.exe"),
                target = BuildTarget.StandaloneWindows64,
                options = BuildOptions.Development
            });
            var summary = report.summary;
            var evidence = new BuildEvidence
            {
                utc = DateTime.UtcNow.ToString("O"), unityVersion = Application.unityVersion,
                outputPath = summary.outputPath, result = summary.result.ToString(), backend = "Mono",
                target = summary.platform.ToString(), buildGuid = summary.guid.ToString(), development = true,
                totalBytes = summary.totalSize, errors = (int)summary.totalErrors, warnings = (int)summary.totalWarnings,
                durationSeconds = summary.totalTime.TotalSeconds, milestone = milestone,
                scenes = scenePaths,
                validationScope = includeMenu ? "MenuSettingsHudDeathAndContinuation" : validateContinuation ? "Continuation"
                    : validateEncounter ? "CombatLoop" : validateCombat ? "BasicCombat" : "SceneExists"
            };
            Directory.CreateDirectory("Logs");
            File.WriteAllText($"Logs/{milestone}-BuildResult.json", JsonUtility.ToJson(evidence, true), new UTF8Encoding(false));
            if (summary.result != BuildResult.Succeeded)
                throw new InvalidOperationException($"构建未成功：{summary.result}，错误 {summary.totalErrors}。");
            if (milestone == "Combat-C16c")
                File.WriteAllText(Path.Combine(folder, "BossPreview.cmd"),
                    "@echo off\r\nstart \"\" \"%~dp0UnityARPG.exe\" -unityarpg-boss\r\n", new UTF8Encoding(false));
            Debug.Log($"[{milestone}] BUILD PASS: {summary.outputPath}; bytes={summary.totalSize}; warnings={summary.totalWarnings}");
        }
    }
}
