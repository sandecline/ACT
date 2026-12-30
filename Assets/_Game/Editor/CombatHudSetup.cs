using System;
using System.Linq;
using UnityARPG.Combat;
using UnityARPG.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using static UnityARPG.Editor.MainMenuSetup;

namespace UnityARPG.Editor
{
    public static class CombatHudSetup
    {
        [MenuItem("UnityARPG/UI/Install Combat HUD UI4")]
        public static void InstallAndValidate()
        {
            if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            var scene = EditorSceneManager.OpenScene(CombatSandboxBuilder.ScenePath, OpenSceneMode.Single);
            PauseMenuSetup.Validate(scene); SettingsMenuSetup.Validate(scene);
            if (scene.GetRootGameObjects().Any(o => o.name == "CombatHUD"))
            { Validate(scene); Debug.Log("[CombatHUD-UI4] PASS: existing HUD preserved without saving."); return; }
            var player = scene.GetRootGameObjects().Single(o => o.name == "Player");
            var camera = scene.GetRootGameObjects().Select(o => o.GetComponent<Camera>()).Single(c => c != null);
            var root = new GameObject("CombatHUD", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(CanvasGroup), typeof(CombatHudController));
            var canvas = root.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceCamera; canvas.worldCamera = camera;
            canvas.planeDistance = 0.55f; canvas.sortingOrder = 50;
            var scaler = root.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080); scaler.matchWidthOrHeight = 0.5f;
            var group = root.GetComponent<CanvasGroup>(); group.blocksRaycasts = group.interactable = false;
            var data = new SerializedObject(root.GetComponent<CombatHudController>());
            Set(data, "playerHealth", player.GetComponent<ActorHealth>());
            Set(data, "attacks", player.GetComponent<PlayerAttackController>());
            Set(data, "targetLock", player.GetComponent<TargetLockController>());
            Set(data, "pause", scene.GetRootGameObjects().Select(o => o.GetComponent<PauseMenuController>()).Single(c => c != null));
            Set(data, "viewCamera", camera); Set(data, "visibility", group);
            Set(data, "gameplayActions", AssetDatabase.LoadAssetAtPath<InputActionAsset>(PlayerLocomotionSetup.ActionsPath));

            var playerPanel = Panel(root.transform, "PlayerHealth", new Vector2(0, 1), new Vector2(64, -48), 440, 110);
            Label(playerPanel, "Title", "生命", 24, 16, 170, 42, 27, Hex("E5DFD0"));
            Set(data, "playerValue", Value(playerPanel, "PlayerValue", 208, 16, 208));
            Set(data, "playerFill", Bar(playerPanel, "PlayerFill", 24, 76, 392, Hex("9B5755")));

            var targetPanel = Panel(root.transform, "TargetHealth", new Vector2(0.5f, 1), new Vector2(0, -48), 500, 110);
            Set(data, "targetPanel", targetPanel.gameObject);
            Set(data, "targetName", Label(targetPanel, "TargetName", "", 24, 16, 280, 42, 27, Hex("E5DFD0")));
            Set(data, "targetValue", Value(targetPanel, "TargetValue", 316, 16, 160));
            Set(data, "targetFill", Bar(targetPanel, "TargetFill", 24, 76, 452, Hex("B0804F")));

            var charge = Panel(root.transform, "ChargePanel", Vector2.zero, new Vector2(64, 132), 440, 100);
            Set(data, "chargePanel", charge.gameObject);
            Label(charge, "Title", "重击蓄力", 24, 13, 230, 42, 27, Hex("E5DFD0"));
            Set(data, "chargeValue", Value(charge, "ChargeValue", 296, 13, 120));
            Set(data, "chargeFill", Bar(charge, "ChargeFill", 24, 68, 392, Hex("567987")));

            var continuation = Panel(root.transform, "ContinuationPanel", new Vector2(1, 0), new Vector2(-64, 132), 440, 100);
            Set(data, "continuationPanel", continuation.gameObject);
            Label(continuation, "Title", "续势", 24, 13, 100, 42, 27, Hex("C69751"));
            Set(data, "continuationValue", Value(continuation, "ContinuationValue", 114, 13, 302));
            Set(data, "continuationFill", Bar(continuation, "ContinuationFill", 24, 68, 392, Hex("C69751")));

            var hintPanel = Panel(root.transform, "Controls", Vector2.zero, new Vector2(64, 44), 1380, 58);
            Set(data, "hint", Label(hintPanel, "Hint", "", 20, 10, 1340, 42, 23, Hex("B5C3C4")));
            var marker = FullPanel(root.transform, "LockMarker").GetComponent<RectTransform>();
            marker.anchorMin = marker.anchorMax = marker.pivot = new Vector2(0.5f, 0.5f);
            marker.anchoredPosition = Vector2.zero; marker.sizeDelta = new Vector2(38, 38);
            foreach (var x in new[] { 0f, 26f }) foreach (var y in new[] { 0f, 26f })
            {
                Box(marker, "CornerHorizontal", x, y == 0 ? 0 : 35, 12, 3, Hex("E7C484"));
                Box(marker, "CornerVertical", x == 0 ? 0 : 35, y, 3, 12, Hex("E7C484"));
            }
            Set(data, "lockMarker", marker);
            data.ApplyModifiedPropertiesWithoutUndo();
            targetPanel.gameObject.SetActive(false); charge.gameObject.SetActive(false);
            continuation.gameObject.SetActive(false); marker.gameObject.SetActive(false);

            foreach (var target in scene.GetRootGameObjects().SelectMany(o => o.GetComponentsInChildren<LockableTarget>(true)))
            {
                var targetData = new SerializedObject(target);
                if (targetData.FindProperty("displayName").stringValue != "锁定目标") continue;
                targetData.FindProperty("displayName").stringValue = target.name switch
                { "TargetLeft" => "左侧练习靶", "TargetCenter" => "中央对手", "TargetRight" => "右侧练习靶", _ => "锁定目标" };
                targetData.ApplyModifiedPropertiesWithoutUndo();
            }
            Validate(scene); EditorSceneManager.MarkSceneDirty(scene); EditorSceneManager.SaveScene(scene);
            Validate(EditorSceneManager.OpenScene(CombatSandboxBuilder.ScenePath, OpenSceneMode.Single));
            Debug.Log("[CombatHUD-UI4] PASS: HUD created, saved and reloaded; combat/menu references validated.");
        }

        private static RectTransform Panel(Transform parent, string name, Vector2 anchor, Vector2 position, float width, float height)
        {
            var color = Hex("101B24"); color.a = 0.88f;
            var rect = Box(parent, name, 0, 0, width, height, color);
            rect.anchorMin = rect.anchorMax = rect.pivot = anchor; rect.anchoredPosition = position;
            return rect;
        }
        private static Text Value(Transform parent, string name, float x, float y, float width)
        {
            var value = Label(parent, name, "", x, y, width, 42, 25, Hex("E5DFD0"));
            value.alignment = TextAnchor.UpperRight; return value;
        }
        private static RectTransform Bar(Transform parent, string name, float x, float y, float width, Color color)
        {
            var track = Box(parent, name + "Track", x, y, width, 10, Hex("2A414C"));
            var fill = FullPanel(track, name).GetComponent<RectTransform>();
            var image = fill.gameObject.AddComponent<Image>(); image.color = color; image.raycastTarget = false;
            return fill;
        }
        public static void Validate(Scene scene)
        {
            PauseMenuSetup.Validate(scene); SettingsMenuSetup.Validate(scene);
            var root = scene.GetRootGameObjects().Single(o => o.name == "CombatHUD");
            var data = new SerializedObject(root.GetComponent<CombatHudController>());
            foreach (var field in new[] { "playerHealth", "attacks", "targetLock", "pause", "viewCamera", "visibility", "gameplayActions",
                "playerValue", "targetName", "targetValue", "chargeValue", "continuationValue", "hint", "playerFill", "targetFill", "chargeFill",
                "continuationFill", "lockMarker", "targetPanel", "chargePanel", "continuationPanel" })
                if (data.FindProperty(field).objectReferenceValue == null) throw new InvalidOperationException("HUD 缺少引用：" + field);
            if (root.GetComponentsInChildren<Component>(true).Any(c => c == null)
                || root.GetComponentsInChildren<Graphic>(true).Any(g => g.raycastTarget)
                || root.GetComponent<GraphicRaycaster>() != null || root.GetComponent<Canvas>().worldCamera == null)
                throw new InvalidOperationException("HUD 存在缺失引用或可能截获输入。");
        }
    }
}
