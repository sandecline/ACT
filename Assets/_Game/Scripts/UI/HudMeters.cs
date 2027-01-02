using UnityEngine;
using UnityEngine.UI;
using static UnityARPG.UI.InkSurface;

namespace UnityARPG.UI
{
    // 只读取已结算的填充比例。停顿、暂停与重新锁定不影响实际生命和架势。
    internal sealed class HudMeters
    {
        private static readonly Color32 Backing = new(6, 18, 26, 199);
        private static readonly Color32 Jade = new(102, 220, 184, 255);
        private static readonly Color32 Ember = new(240, 94, 76, 255);
        private static readonly Color32 Frost = new(119, 195, 242, 255);
        private readonly LossTrail player, enemy, guard;
        private readonly Text hint;
        private readonly RectTransform controls, marker;
        private readonly Image hintEdge;
        private string previous;
        private float hintAt, lockAt;
        private bool tracking;

        internal HudMeters(RectTransform health, RectTransform target, RectTransform posture,
            Text hint, RectTransform marker)
        {
            this.marker = marker;
            this.hint = hint;
            controls = (RectTransform)hint.transform.parent;
            Apply(controls.GetComponent<Image>(), Style.Veil, Backing);
            hintEdge = MenuTheme.Rule(controls, 0, 5, 4, MenuTheme.Gold, 48).GetComponent<Image>();
            foreach (var corner in marker.GetComponentsInChildren<Image>(true)) corner.color = MenuTheme.Gold;
            marker.localRotation = Quaternion.Euler(0, 0, 45);
            Panel(health, Ember);
            Panel(target, MenuTheme.Gold);
            player = new LossTrail(health, Ember);
            enemy = new LossTrail(target, new Color32(240, 130, 77, 255));
            guard = new LossTrail(posture, MenuTheme.Gold);
        }

        internal static void Resources(RectTransform stamina, RectTransform[] spirit,
            RectTransform healing, RectTransform charge, RectTransform continuation)
        {
            Meter(stamina, Jade);
            foreach (var fill in spirit) Meter(fill, Frost);
            Panel(healing, Jade);
            Panel(charge, Frost);
            Panel(continuation, MenuTheme.Gold);
            Meter(healing, Jade);
            Meter(charge, Frost);
            Meter(continuation, MenuTheme.Gold);
        }

        private static void Meter(RectTransform fill, Color tint)
        {
            var track = (RectTransform)fill.parent;
            track.sizeDelta = new Vector2(track.sizeDelta.x, 14);
            Apply(track.GetComponent<Image>(), Style.Meter, new Color32(38, 57, 70, 255));
            Apply(fill.GetComponent<Image>(), Style.Meter, tint);
        }

        private static void Panel(RectTransform fill, Color accent)
        {
            var panel = (RectTransform)fill.parent.parent;
            Apply(panel.GetComponent<Image>(), Style.Ribbon, Backing);
            var gem = MenuTheme.Rule(panel, 2, 25, 14, accent, 14);
            gem.localRotation = Quaternion.Euler(0, 0, -45);
            foreach (var label in panel.GetComponentsInChildren<Text>(true))
            {
                label.color = label.alignment == TextAnchor.UpperRight ? MenuTheme.Muted : MenuTheme.Paper;
                var shadow = label.gameObject.AddComponent<Shadow>();
                shadow.effectColor = new Color32(3, 8, 12, 240);
                shadow.effectDistance = new Vector2(1, -2);
            }
        }

        internal void ResetTarget()
        {
            enemy.Clear();
            guard.Clear();
            tracking = false;
        }

        internal void Refresh()
        {
            var now = Time.time;
            player.Sample(now);
            enemy.Sample(now);
            guard.Sample(now);
            if (marker.gameObject.activeSelf)
            {
                if (!tracking) lockAt = now;
                var remaining = 1 - Mathf.Clamp01((now - lockAt) / 0.18f);
                marker.localScale = Vector3.one * (1 + remaining * remaining * 0.62f);
            }
            tracking = marker.gameObject.activeSelf;
            if (previous != hint.text)
            {
                previous = hint.text;
                hintAt = now;
                controls.sizeDelta = new Vector2(Mathf.Clamp(hint.preferredWidth + 145, 520, 1450), 58);
            }
            var t = Mathf.Clamp01((now - hintAt) / 0.22f);
            hint.color = Color.Lerp(MenuTheme.Gold, MenuTheme.Paper, t);
            hintEdge.color = Color.Lerp(MenuTheme.Gold, Jade, t);
        }

        private sealed class LossTrail
        {
            private readonly RectTransform fill, trail;
            private float last = -1, start, changedAt;

            internal LossTrail(RectTransform fill, Color tint)
            {
                this.fill = fill;
                var ghost = Object.Instantiate(fill.GetComponent<Image>(), fill.parent);
                ghost.name = fill.name + "Loss";
                ghost.raycastTarget = false;
                trail = ghost.rectTransform;
                trail.SetAsFirstSibling();
                Apply(ghost, Style.Meter, new Color32(255, 232, 183, 244));
                Meter(fill, tint);
            }

            internal void Clear() => last = -1;

            internal void Sample(float now)
            {
                if (!fill.gameObject.activeInHierarchy) { Clear(); return; }
                var value = fill.anchorMax.x;
                if (last < 0 || value > last)
                {
                    // 切换目标、恢复生命或架势时不播放上一次损失。
                    start = value;
                    trail.anchorMax = fill.anchorMax;
                }
                else if (value < last)
                {
                    start = Mathf.Max(last, trail.anchorMax.x);
                    changedAt = now;
                }
                last = value;
                if (start <= value) return;
                var t = Mathf.Clamp01((now - changedAt - 0.10f) / 0.32f);
                trail.anchorMax = new Vector2(Mathf.SmoothStep(start, value, t), 1);
                if (t >= 1) start = value;
            }
        }
    }
}
