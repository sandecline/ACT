using UnityARPG.Combat;
using UnityEngine;
using UnityEngine.UI;

namespace UnityARPG.UI
{
    // 当前刀数只取已经发动的轻击，下一刀与续势剩余时间仍由原续势面板显示。
    internal sealed class LightSequenceView
    {
        private static readonly string[] Labels = { "1 / 4   斜斩", "2 / 4   横扫", "3 / 4   上撩", "4 / 4   重劈" };
        private static readonly Color Gold = new Color32(255, 202, 106, 255);
        private readonly RectTransform panel;
        private readonly Text label;
        private readonly Image[] marks = new Image[4];
        private int shown = -1;
        private bool connected;
        private double flashAt;

        internal LightSequenceView(Transform parent, Text sample)
        {
            panel = new GameObject("LightSequence", typeof(RectTransform), typeof(Image)).GetComponent<RectTransform>();
            panel.SetParent(parent, false);
            panel.anchorMin = panel.anchorMax = new Vector2(0.65f, 0.29f);
            panel.sizeDelta = new Vector2(216, 78);
            var background = panel.GetComponent<Image>();
            InkSurface.Apply(background, InkSurface.Style.Ribbon, new Color32(9, 16, 23, 225));
            background.raycastTarget = false;
            label = Object.Instantiate(sample, panel);
            label.name = "CurrentLight";
            label.rectTransform.anchorMin = label.rectTransform.anchorMax = label.rectTransform.pivot = Vector2.one * 0.5f;
            label.rectTransform.anchoredPosition = Vector2.up * 9;
            label.rectTransform.sizeDelta = new Vector2(191, 48);
            label.alignment = TextAnchor.MiddleCenter;
            label.fontSize = 30;
            label.raycastTarget = false;
            for (var i = 0; i < marks.Length; i++)
            {
                var mark = new GameObject("Step" + (i + 1), typeof(Image)).GetComponent<Image>();
                mark.rectTransform.SetParent(panel, false);
                mark.rectTransform.sizeDelta = new Vector2(35, 7);
                mark.rectTransform.anchoredPosition = new Vector2((i - 1.5f) * 43, -21);
                mark.rectTransform.localRotation = Quaternion.Euler(0, 0, 4);
                mark.raycastTarget = false;
                marks[i] = mark;
            }
            panel.gameObject.SetActive(false);
        }

        internal void Refresh(PlayerAttackController action, bool hit)
        {
            int stage = action && action.IsAttacking && action.CurrentKind == AttackKind.Light ? action.CurrentAttackIndex : -1;
            if (stage < 0 || stage >= marks.Length)
            {
                if (shown >= 0) panel.gameObject.SetActive(false);
                shown = -1;
                return;
            }
            if (shown != stage || connected != hit)
            {
                shown = stage;
                connected = hit;
                flashAt = Time.timeAsDouble;
                panel.gameObject.SetActive(true);
                label.text = Labels[stage];
                label.color = hit ? Gold : Color.white;
                for (var i = 0; i < marks.Length; i++)
                {
                    marks[i].rectTransform.localScale = Vector3.one;
                    marks[i].color = i > stage ? new Color32(87, 97, 105, 255) :
                        i < stage || hit ? Gold : Color.white;
                }
            }
            var remaining = 1 - Mathf.Clamp01((float)(Time.timeAsDouble - flashAt) / 0.16f);
            var eased = remaining * remaining;
            panel.localScale = Vector3.one * (1 + (hit ? 0.14f : -0.09f) * eased);
            marks[stage].rectTransform.localScale = new Vector3(1, 1.35f + eased, 1);
        }
    }
}
