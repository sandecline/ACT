using System;
using UnityARPG.Enemy;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using static UnityARPG.UI.EncounterMenuWidgets;

namespace UnityARPG.UI
{
    internal sealed class ChallengeMenu
    {
        private readonly GameObject main, choices;
        private readonly EventSystem events;
        private readonly Button entry, normal;
        private readonly BattleHistoryPanel history;
        internal bool Visible => choices.activeSelf;

        internal ChallengeMenu(GameObject panel, Button template, EventSystem eventSystem,
            Func<bool> available, Action<BossDifficulty> start)
        {
            main = panel;
            events = eventSystem;
            var root = panel.transform;
            entry = EncounterMenuWidgets.Action(template, root, "OpenChallenge", "挑战首领", 112, 419,
                () => { if (available()) Show(true); });
            choices = new GameObject("DifficultyPanel", typeof(RectTransform));
            var page = (RectTransform)choices.transform;
            page.SetParent(root.parent, false);
            page.anchorMin = Vector2.zero;
            page.anchorMax = Vector2.one;
            page.offsetMin = page.offsetMax = Vector2.zero;
            Copy(root.Find("Title").GetComponent<Text>(), page, "DifficultyTitle", 106, 225).text = "蚀刃将军";
            Copy(root.Find("Subtitle").GetComponent<Text>(), page, "DifficultyHint", 112, 355).text =
                "选择难度，进入警戒范围后开始计时。";
            Button Add(BossDifficulty mode, string label, float y) =>
                EncounterMenuWidgets.Action(template, page, "Challenge" + mode, label, 112, y,
                    () => { if (Visible && available()) start(mode); });
            Add(BossDifficulty.Easy, "简单    熟悉剑招", 470);
            normal = Add(BossDifficulty.Normal, "普通    标准对决", 574);
            Add(BossDifficulty.Hard, "困难    连击加长", 678);
            EncounterMenuWidgets.Action(template, page, "BackFromDifficulty", "返回", 112, 782,
                () => { if (available()) Show(false); });
            history = new BattleHistoryPanel(page, template, root.Find("Subtitle").GetComponent<Text>(),
                () => Visible && available());
            choices.SetActive(false);
        }

        internal void Show(bool visible)
        {
            main.SetActive(!visible);
            choices.SetActive(visible);
            if (visible) history.Refresh();
            events.SetSelectedGameObject((visible ? normal : entry).gameObject);
        }

        internal void Disable()
        {
            entry.interactable = false;
            foreach (var button in choices.GetComponentsInChildren<Button>(true)) button.interactable = false;
        }
    }
}
