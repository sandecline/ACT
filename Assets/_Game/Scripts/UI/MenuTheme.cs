using UnityEngine;
using UnityEngine.UI;
using static UnityARPG.UI.InkSurface;

namespace UnityARPG.UI
{
    // 两个场景在运行时装配完挑战、训练和设置后统一上色，保留序列化引用与原导航顺序。
    internal static class MenuTheme
    {
        internal static readonly Color32 Gold = new(255, 213, 143, 255);
        internal static readonly Color32 Paper = new(248, 241, 218, 255);
        internal static readonly Color32 Muted = new(177, 199, 200, 255);
        private static readonly Color32 Panel = new(13, 30, 40, 253);
        private static readonly Color32 Divider = new(120, 163, 166, 96);
        private static readonly Color32 SheetColor = new(16, 36, 48, 255);

        internal static void Install(Transform root, Font display)
        {
            root.GetComponent<CanvasScaler>().screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
            foreach (var label in root.GetComponentsInChildren<Text>(true))
            {
                if (label.name.EndsWith("Title"))
                {
                    label.font = display;
                    label.color = Paper;
                    MenuReveal.Attach(label, Mathf.Min(156, label.rectTransform.sizeDelta.x * 0.36f));
                }
                else if (label.name.EndsWith("Hint") || label.name == "DeathDescription")
                    label.color = Muted;
                else if (label.name.Contains("Status") || label.name == "Eyebrow" || label.name == "Bindings")
                    label.color = Gold;
            }
            foreach (var button in root.GetComponentsInChildren<Button>(true)) StyleButton(button);
            foreach (var slider in root.GetComponentsInChildren<Slider>(true))
            {
                slider.GetComponent<Image>().color = new Color32(24, 47, 57, 255);
                slider.fillRect.GetComponent<Image>().color = new Color32(97, 172, 175, 255);
                slider.handleRect.GetComponent<Image>().color = Gold;
                var colors = slider.colors;
                colors.selectedColor = new Color(1, 0.73f, 0.42f);
                slider.colors = colors;
            }

            void Surface(string path, Style style, Color32 tint)
            {
                var target = root.Find(path);
                if (target && target.TryGetComponent<Image>(out var image)) Apply(image, style, tint);
            }
            Surface("SettingsPanel", Style.Sheet, SheetColor);
            Surface("SettingsPanel/BindingSettingsPanel", Style.Sheet, SheetColor);
            Surface("SettingsPanel/DisplayConfirmation", Style.Sheet, new Color32(10, 22, 33, 251));
            Surface("HelpPanel/HelpBackground", Style.Frame, Panel);
            Surface("DifficultyPanel/BattleHistory", Style.Frame, Panel);
            Surface("PausePanel/Panel", Style.Frame, Panel);
            Surface("PausePanel/Training", Style.Frame, Panel);
            Surface("DeathPanel/Panel", Style.Frame, Panel);
            Surface("DeathPanel/ChallengeSummary", Style.Frame, Panel);

            var settings = root.Find("SettingsPanel");
            if (settings)
            {
                Rule(settings, 140, 872, 1640, Divider).SetAsFirstSibling();
                var binding = settings.Find("BindingSettingsPanel");
                if (binding) Rule(binding, 140, 890, 1640, Divider);
                var confirm = settings.Find("DisplayConfirmation");
                Rule(confirm, 405, 281, 1110, Divider);
                Rule(confirm, 405, 793, 1110, Divider);
            }
            if (root.Find("MainPanel")) Main(root);
            else Pause(root);
        }


        private static void Main(Transform root)
        {
            var backdrop = root.Find("Backdrop");
            foreach (Transform piece in backdrop)
                if (piece.TryGetComponent<Image>(out _)) piece.gameObject.SetActive(false);
            var scene = SceneLayer<MoonlitPass>(backdrop, "MoonlitPass");
            scene.transform.SetAsFirstSibling();
            var leaves = SceneLayer<WindLeaves>(backdrop, "Wind");
            leaves.transform.SetSiblingIndex(1);

            Text Label(string path) => root.Find(path).GetComponent<Text>();
            var brand = Label("Backdrop/Brand");
            brand.text = "U N I T Y   A R P G";
            brand.color = Gold;
            Rule(backdrop, 112, 114, 56, Gold, 3);
            var footer = Label("Backdrop/Footer");
            footer.text = "方向键  选择       Enter  确认       Esc  返回";
            footer.color = Muted;
            var title = Label("MainPanel/Title");
            title.fontSize = 106;
            title.text = "近 战 演 练";
            title.rectTransform.sizeDelta = new Vector2(800, 146);
            var subtitle = Label("MainPanel/Subtitle");
            subtitle.text = "轻击起势，纳刀迎敌。";
            subtitle.color = Muted;
            subtitle.rectTransform.anchoredPosition = new Vector2(112, -369);
            var seal = Label("MainPanel/CombatRhythm");
            var stamp = Rule(seal.transform.parent, 724, 249, 48, new Color32(174, 57, 40, 255), 94);
            stamp.SetAsFirstSibling();
            seal.text = "太\n刀";
            seal.font = title.font;
            seal.fontSize = 32;
            seal.alignment = TextAnchor.MiddleCenter;
            seal.color = Paper;
            seal.rectTransform.anchoredPosition = new Vector2(724, -249);
            seal.rectTransform.sizeDelta = new Vector2(48, 94);
            var help = root.Find("HelpPanel");
            Rule(help, 112, 288, 1680, Divider);
            Rule(help, 1127, 312, 2, Divider, 480);
            var history = root.Find("DifficultyPanel/BattleHistory");
            for (var i = 0; i < 4; i++) Rule(history, 48, 200 + 73 * i, 820, Divider);
        }

        private static void Pause(Transform root)
        {
            var shade = root.Find("PausePanel/Shade").GetComponent<Image>();
            var rect = shade.rectTransform;
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = rect.offsetMax = Vector2.zero;
            shade.color = new Color32(5, 15, 23, 155);
            var accent = root.Find("DeathPanel/Accent");
            if (accent) accent.gameObject.SetActive(false);
            var summary = root.Find("DeathPanel/ChallengeSummary");
            if (summary) Rule(summary, 60, 365, 636, Divider);
        }

        private static void StyleButton(Button button)
        {
            var rect = (RectTransform)button.transform;
            var page = rect.parent.name;
            var tab = page == "MainPanel" || page == "DifficultyPanel" || page == "PausePanel" || page == "DeathPanel";
            var tint = tab ? new Color32(16, 39, 52, 110) : new Color32(36, 63, 74, 245);
            Apply(button.image, tab ? Style.Tab : Style.Row, tint);
            // 略放宽刀锋两端的点击区域，最密集的改键行仍留出间隙。
            button.image.raycastPadding = new Vector4(-3, -2, -1, -2);
            var colors = button.colors;
            colors.normalColor = colors.selectedColor = colors.highlightedColor = Color.white;
            colors.pressedColor = new Color(1.3f, 1.15f, 0.85f);
            colors.disabledColor = new Color(0.68f, 0.72f, 0.75f, 0.75f);
            colors.fadeDuration = 0.065f;
            button.colors = colors;
            var mark = (RectTransform)rect.Find("Accent");
            mark.anchorMin = mark.anchorMax = new Vector2(0, 0.5f);
            mark.pivot = Vector2.one * 0.5f;
            mark.anchoredPosition = Vector2.right * 24;
            mark.localEulerAngles = Vector3.forward * 45;
            var caption = EncounterMenuWidgets.Caption(button);
            caption.rectTransform.anchoredPosition = Vector2.right * 49;
            caption.rectTransform.sizeDelta = new Vector2(rect.sizeDelta.x - 64, rect.sizeDelta.y);
            if (tab) caption.fontSize = 34;
            button.gameObject.AddComponent<MenuFocus>();
        }

        private static T SceneLayer<T>(Transform parent, string name) where T : Graphic
        {
            var rect = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer)).GetComponent<RectTransform>();
            rect.SetParent(parent, false);
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = rect.offsetMax = Vector2.zero;
            var graphic = rect.gameObject.AddComponent<T>();
            graphic.raycastTarget = false;
            return graphic;
        }

        internal static RectTransform Rule(Transform parent, float x, float y, float width, Color color, float height = 2)
        {
            var image = new GameObject("Rule", typeof(Image)).GetComponent<Image>();
            image.raycastTarget = false;
            image.color = color;
            var rect = image.rectTransform;
            rect.SetParent(parent, false);
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0, 1);
            rect.anchoredPosition = new Vector2(x, -y);
            rect.sizeDelta = new Vector2(width, height);
            return rect;
        }
    }
}
