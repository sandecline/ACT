using System;
using System.Linq;
using UnityARPG.Combat;
using UnityARPG.Input;
using UnityARPG.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using static UnityARPG.Editor.MainMenuSetup;

namespace UnityARPG.Editor
{
    public static class PauseMenuSetup
    {
        [MenuItem("UnityARPG/UI/Install Pause Menu UI2")]
        public static void InstallAndValidate()
        {
            if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            ValidateBuildScenes();
            var scene = EditorSceneManager.OpenScene(CombatSandboxBuilder.ScenePath, OpenSceneMode.Single);
            DodgeContinuationSetup.Validate(scene);
            if (scene.GetRootGameObjects().Any(o => o.name == "PauseMenu"))
            {
                Validate(scene);
                Debug.Log("[PauseMenu-UI2] PASS: existing scene preserved without saving.");
                return;
            }
            var player = scene.GetRootGameObjects().Single(o => o.name == "Player");
            var root = new GameObject("PauseMenu", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster), typeof(PauseMenuController));
            var canvas = root.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceCamera;
            canvas.worldCamera = scene.GetRootGameObjects().Select(o => o.GetComponent<Camera>()).Single(c => c != null);
            canvas.planeDistance = 0.5f;
            canvas.sortingOrder = 100;
            var scaler = root.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080); scaler.matchWidthOrHeight = 0.5f;
            var panel = FullPanel(root.transform, "PausePanel");
            var shade = Hex("101B24"); shade.a = 0.78f;
            Box(panel.transform, "Shade", 0, 0, 1920, 1080, shade).GetComponent<Image>().raycastTarget = true;
            Box(panel.transform, "Panel", 80, 120, 700, 850, Hex("101B24"));
            var title = Label(panel.transform, "Title", "练习暂停", 140, 190, 590, 95, 58, Hex("E5DFD0"));
            Label(panel.transform, "Hint", "继续时返回当前战斗。", 140, 300, 590, 60, 25, Hex("8FA6AA"));
            var resume = MenuButton(panel.transform, "ResumePractice", "继续练习", 140, 400, true);
            var restart = MenuButton(panel.transform, "RestartPractice", "重新开始", 140, 500);
            var main = MenuButton(panel.transform, "ReturnMainMenu", "返回主菜单", 140, 600);
            var quit = MenuButton(panel.transform, "QuitGame", "退出游戏", 140, 700);
            var status = Label(panel.transform, "Status", "", 140, 815, 590, 120, 23, Hex("C69751"));
            var events = new GameObject("Pause EventSystem", typeof(EventSystem), typeof(InputSystemUIInputModule));
            events.transform.SetParent(panel.transform, false);
            var module = events.GetComponent<InputSystemUIInputModule>();
            module.enabled = false; module.UnassignActions(); module.deselectOnBackgroundClick = false;
            var data = new SerializedObject(root.GetComponent<PauseMenuController>());
            Set(data, "input", player.GetComponent<PlayerInputReader>()); Set(data, "attacks", player.GetComponent<PlayerAttackController>());
            Set(data, "reset", scene.GetRootGameObjects().Select(o => o.GetComponent<CombatSandboxReset>()).Single(c => c != null));
            Set(data, "menuActions", AssetDatabase.LoadAssetAtPath<InputActionAsset>(ActionsPath));
            Set(data, "inputModule", module); Set(data, "eventSystem", events.GetComponent<EventSystem>()); Set(data, "panel", panel);
            Set(data, "resumeButton", resume); Set(data, "restartButton", restart); Set(data, "mainButton", main); Set(data, "quitButton", quit);
            Set(data, "title", title); Set(data, "status", status); data.ApplyModifiedPropertiesWithoutUndo();
            panel.SetActive(false);
            Validate(scene);
            EditorSceneManager.MarkSceneDirty(scene); EditorSceneManager.SaveScene(scene);
            Validate(EditorSceneManager.OpenScene(CombatSandboxBuilder.ScenePath, OpenSceneMode.Single));
            var menu = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            var help = menu.GetRootGameObjects().SelectMany(o => o.GetComponentsInChildren<Text>(true)).Single(t => t.name == "Descriptions");
            if (help.text.Contains("战斗菜单（尚未开放）"))
            {
                help.text = help.text.Replace("战斗菜单（尚未开放）", "暂停 / 继续练习");
                EditorSceneManager.MarkSceneDirty(menu); EditorSceneManager.SaveScene(menu);
            }
            MainMenuSetup.Validate(menu);
            Debug.Log("[PauseMenu-UI2] PASS: scene saved and reloaded; main menu instructions updated.");
        }

        public static void Validate(Scene scene)
        {
            DodgeContinuationSetup.Validate(scene);
            var root = scene.GetRootGameObjects().Single(o => o.name == "PauseMenu");
            var data = new SerializedObject(root.GetComponent<PauseMenuController>());
            foreach (var field in new[] { "input", "attacks", "reset", "menuActions", "inputModule", "eventSystem", "panel", "resumeButton", "restartButton", "mainButton", "quitButton", "title", "status" })
                if (data.FindProperty(field).objectReferenceValue == null) throw new InvalidOperationException("暂停菜单缺少引用：" + field);
            if (root.GetComponentsInChildren<Component>(true).Any(c => c == null) || root.GetComponent<Canvas>().worldCamera == null
                || root.GetComponentsInChildren<EventSystem>(true).Length != 1)
                throw new InvalidOperationException("暂停菜单结构不完整。");
        }
    }
}
