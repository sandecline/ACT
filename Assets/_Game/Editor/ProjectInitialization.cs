using System;
using System.Linq;
using UnityEditor;
using UnityEditor.Build;
using PackageInfo = UnityEditor.PackageManager.PackageInfo;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

namespace UnityARPG.Editor
{
    public static class ProjectInitialization
    {
        // 通过编辑器 API 保存配置，避免直接替换序列化资产及其引用。
        public static void ConfigureAndValidate()
        {
            if (Application.unityVersion != "6000.3.24f1")
                throw new InvalidOperationException("编辑器版本与固定基线不一致。");

            PlayerSettings.productName = "UnityARPG";
            PlayerSettings.defaultScreenWidth = 1920;
            PlayerSettings.defaultScreenHeight = 1080;
            PlayerSettings.SetScriptingBackend(NamedBuildTarget.Standalone, ScriptingImplementation.Mono2x);
            EditorSettings.projectGenerationRootNamespace = "UnityARPG";
            EditorSettings.serializationMode = SerializationMode.ForceText;
            VersionControlSettings.mode = "Visible Meta Files";

            if (EditorUserBuildSettings.activeBuildTarget != BuildTarget.StandaloneWindows64)
                throw new InvalidOperationException("请以 StandaloneWindows64 构建目标启动验证。");

            var packages = PackageInfo.GetAllRegisteredPackages();
            ValidatePackage(packages, "com.unity.render-pipelines.universal", "17.3.0");
            ValidatePackage(packages, "com.unity.inputsystem", "1.20.0");
            ValidatePackage(packages, "com.unity.cinemachine", "3.1.7");
            ValidatePackage(packages, "com.unity.test-framework", "1.6.0");

            if (GraphicsSettings.defaultRenderPipeline == null)
                throw new InvalidOperationException("未配置默认 URP 管线资产。");

            AssetDatabase.SaveAssets();
            // 这里只验证模板场景加载，不创建下一分段的灰盒场景。
            var scenes = AssetDatabase.FindAssets("t:Scene", new[] { "Assets" });
            if (scenes.Length == 0)
                throw new InvalidOperationException("模板没有可验证的场景。");

            foreach (var guid in scenes)
            {
                var path = AssetDatabase.GUIDToAssetPath(guid);
                var scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Single);
                foreach (var root in scene.GetRootGameObjects())
                foreach (var transform in root.GetComponentsInChildren<Transform>(true))
                {
                    if (GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(transform.gameObject) > 0)
                        throw new InvalidOperationException($"场景存在丢失脚本：{path} / {transform.name}");
                }
                Debug.Log($"[Initialization] Template scene loaded without missing scripts: {path}");
            }

            Debug.Log($"[Initialization] PASS: Unity {Application.unityVersion}; Windows64 Mono; UnityARPG; URP={GraphicsSettings.defaultRenderPipeline.name}");
        }

        private static void ValidatePackage(PackageInfo[] packages, string name, string version)
        {
            var package = packages.FirstOrDefault(item => item.name == name);
            if (package == null || package.version != version)
                throw new InvalidOperationException($"依赖版本不匹配：{name}，预期 {version}，实际 {package?.version ?? "未找到"}");

            Debug.Log($"[Initialization] Package verified: {name}@{version}");
        }
    }
}
