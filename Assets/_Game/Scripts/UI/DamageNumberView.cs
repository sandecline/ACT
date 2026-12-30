using UnityARPG.Combat;
using UnityEngine;
using UnityEngine.UI;

namespace UnityARPG.UI
{
    // 每次实际扣血后发布一个数字。缓存世界坐标，目标倒地或隐藏时也能显示最后一击。
    internal sealed class DamageNumberView
    {
        private struct Entry
        {
            internal Text Label;
            internal Vector3 Point;
            internal float Started;
        }

        private const float Duration = 0.82f;
        private readonly Entry[] entries = new Entry[12];
        private readonly DamageReceiver[] subjects;
        private readonly Transform hero;
        private readonly Text template;
        private readonly Transform canvas;
        private int cursor;

        internal DamageNumberView(Transform player, Text style, Transform root)
        {
            hero = player;
            template = style;
            canvas = root;
            subjects = Object.FindObjectsByType<DamageReceiver>(FindObjectsSortMode.None);
            foreach (var subject in subjects) subject.DamageTaken += Record;
        }

        private static bool Visible => EncounterSelection.IsChallenge
            ? GamePreferences.Current.challengeDamageNumbers : GamePreferences.Current.trainingDamageNumbers;

        private void Record(DamageReceiver subject, float damage)
        {
            if (!Visible || damage <= 0) return;
            ref var entry = ref entries[cursor];
            var self = subject.transform == hero;
            if (entry.Label == null)
            {
                var label = Object.Instantiate(template, canvas);
                label.name = "DamageNumber";
                label.alignment = TextAnchor.MiddleCenter;
                label.fontSize = 36;
                label.rectTransform.pivot = new Vector2(0.5f, 0.5f);
                label.rectTransform.sizeDelta = new Vector2(240, 58);
                label.gameObject.AddComponent<Outline>().effectDistance = new Vector2(2, -2);
                entry.Label = label;
            }
            entry.Point = subject.transform.position + Vector3.up * (self ? 1.3f : 1.85f);
            entry.Started = Time.time;
            entry.Label.text = damage.ToString("0.##");
            entry.Label.color = self ? new Color32(255, 146, 124, 255) : new Color32(255, 229, 168, 255);
            entry.Label.gameObject.SetActive(true);
            cursor = (cursor + 1) % entries.Length;
        }

        internal void Refresh(Camera camera)
        {
            var visible = Visible;
            for (var i = 0; i < entries.Length; i++)
            {
                ref var entry = ref entries[i];
                var label = entry.Label;
                if (!label || !label.gameObject.activeSelf) continue;
                var t = (Time.time - entry.Started) / Duration;
                var point = camera.WorldToViewportPoint(entry.Point);
                if (t >= 1 || !visible || point.z <= 0 || point.x < 0 || point.x > 1 || point.y < 0 || point.y > 1)
                {
                    label.gameObject.SetActive(false);
                    continue;
                }
                var rect = label.rectTransform;
                rect.anchorMin = rect.anchorMax = new Vector2(point.x, point.y);
                rect.anchoredPosition = new Vector2(i % 2 == 0 ? -46 : 46, 18 + t * 84);
                label.canvasRenderer.SetAlpha(Mathf.Clamp01((1 - t) * 3));
            }
        }

        internal void Dispose()
        {
            foreach (var subject in subjects)
                if (subject) subject.DamageTaken -= Record;
        }
    }
}
