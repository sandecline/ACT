using System;
using System.Linq;
using UnityARPG.Combat;
using UnityARPG.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using static UnityARPG.Editor.MainMenuSetup;

namespace UnityARPG.Editor
{
    public static class DeathMenuSetup
    {
        [MenuItem("UnityARPG/UI/Install Death Menu UI5")]
        public static void InstallAndValidate()
        {
            if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            var scene = EditorSceneManager.OpenScene(CombatSandboxBuilder.ScenePath, OpenSceneMode.Single);
            CombatHudSetup.Validate(scene);
            var owner = scene.GetRootGameObjects().Select(o => o.GetComponent<PauseMenuController>()).Single(c => c != null);
            var data = new SerializedObject(owner);
            if (data.FindProperty("deathPanel").objectReferenceValue != null)
            { Validate(scene); Debug.Log("[DeathMenu-UI5] PASS: existing death page preserved without saving."); return; }
            if (owner.transform.Find("DeathPanel") != null) throw new InvalidOperationException("已存在未绑定的 DeathPanel，请先核对引用，未覆盖。");
            var panel = FullPanel(owner.transform, "DeathPanel");
            var shade = panel.AddComponent<Image>(); shade.color = new Color(0.025f, 0.04f, 0.055f, 0.88f);
            Box(panel.transform, "Panel", 80, 120, 760, 850, Hex("101B24"));
            Box(panel.transform, "Accent", 140, 190, 84, 5, Hex("9B5755"));
            Set(data, "deathTitle", Label(panel.transform, "DeathTitle", "你已倒下", 140, 230, 640, 100, 64, Hex("E5DFD0")));
            Label(panel.transform, "DeathDescription", "重新开始将恢复本次练习。", 140, 355, 640, 55, 26, Hex("8FA6AA"));
            Set(data, "deathRestartButton", MenuButton(panel.transform, "DeathRestart", "重新开始", 140, 460, true));
            Set(data, "deathMainButton", MenuButton(panel.transform, "DeathReturnMain", "返回主菜单", 140, 570));
            Set(data, "deathQuitButton", MenuButton(panel.transform, "DeathQuit", "退出游戏", 140, 680));
            Set(data, "deathHint", Label(panel.transform, "DeathHint", "", 140, 800, 640, 44, 23, Hex("8FA6AA")));
            Set(data, "deathStatus", Label(panel.transform, "DeathStatus", "", 140, 862, 640, 85, 23, Hex("C69751")));
            Set(data, "deathPanel", panel);
            Set(data, "health", scene.GetRootGameObjects().Single(o => o.name == "Player").GetComponent<ActorHealth>());
            data.ApplyModifiedPropertiesWithoutUndo(); panel.SetActive(false);
            Validate(scene); EditorSceneManager.MarkSceneDirty(scene); EditorSceneManager.SaveScene(scene);
            Validate(EditorSceneManager.OpenScene(CombatSandboxBuilder.ScenePath, OpenSceneMode.Single));
            Debug.Log("[DeathMenu-UI5] PASS: death page saved and reloaded; shared menu and combat references verified.");
        }

        public static void Validate(Scene scene)
        {
            CombatHudSetup.Validate(scene);
            var owner = scene.GetRootGameObjects().Select(o => o.GetComponent<PauseMenuController>()).Single(c => c != null);
            var data = new SerializedObject(owner);
            foreach (var field in new[] { "health", "deathPanel", "deathRestartButton", "deathMainButton", "deathQuitButton", "deathTitle", "deathStatus", "deathHint" })
                if (data.FindProperty(field).objectReferenceValue == null) throw new InvalidOperationException("死亡页缺少引用：" + field);
            var panel = (GameObject)data.FindProperty("deathPanel").objectReferenceValue;
            if (panel.activeSelf || panel.transform.parent != owner.transform
                || owner.GetComponentsInChildren<EventSystem>(true).Length != 1
                || panel.GetComponentsInChildren<Button>(true).Length != 3
                || panel.GetComponentsInChildren<Component>(true).Any(c => c == null))
                throw new InvalidOperationException("死亡页可见性、层级或控件结构不正确。");
        }
    }
}
