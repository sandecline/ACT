using System;
using UnityARPG.Combat;
using UnityARPG.Enemy;
using UnityEngine;
using UnityEngine.UI;
using static UnityARPG.UI.EncounterMenuWidgets;

namespace UnityARPG.UI
{
    internal sealed class TrainingPanel
    {
        private static readonly (BossStrike strike, string label)[] Drills =
        {
            (BossStrike.None, "原地单击"), (BossStrike.Sweep, "横断与回锋"),
            (BossStrike.Cleave, "裂地"), (BossStrike.DelayedCleave, "沉锋"),
            (BossStrike.Thrust, "贯阵"), (BossStrike.Spin, "回天"), (BossStrike.Shoulder, "崩肩"),
            (BossStrike.Leap, "坠山"), (BossStrike.Grab, "擒身摔击"), (BossStrike.Frenzy, "狂刃"),
            (BossStrike.Rift, "妖威裂地"), (BossStrike.BloodMoon, "血月"), (BossStrike.Meteor, "天陨")
        };

        private readonly TrainingOptions options;
        private readonly Text stamina, spirit, move;
        private readonly Image background;
        private int selection;

        internal TrainingPanel(Transform root, Button template, PlayerAttackController attacks,
            ActorHealth health, Func<bool> canUse, Action<BossStrike> restart)
        {
            options = new TrainingOptions(attacks, health);
            background = Copy(root.Find("Panel").GetComponent<Image>(), root, "Training", 910, 120);
            var parent = background.transform;
            Copy(root.Find("Title").GetComponent<Text>(), parent, "TrainingTitle", 60, 46).text = "训练选项";
            var hint = root.Find("Hint").GetComponent<Text>();
            Copy(hint, parent, "TrainingHint", 60, 142).text = "辅助仅在本局有效，重开后关闭。";
            selection = Mathf.Max(0, Array.FindIndex(Drills, x => x.strike == EncounterSelection.Drill));

            Button Add(string name, string label, float y, Action execute) =>
                EncounterMenuWidgets.Action(template, parent, name, label, 60, y, () =>
                {
                    if (!canUse()) return;
                    execute();
                    Refresh();
                });

            Add("HealPlayer", "恢复自身生命", 222, options.RestorePlayer);
            Add("HealOpponents", "恢复敌人与训练靶", 318, options.RestoreOpponents);
            stamina = Caption(Add("PracticeStamina", "", 414, () => options.Stamina = !options.Stamina));
            spirit = Caption(Add("PracticeSpirit", "", 510, () => options.Spirit = !options.Spirit));
            move = Caption(Add("CycleDrill", "", 622, () => selection = (selection + 1) % Drills.Length));
            Add("StartDrill", "按所选招式重新训练", 718, () => restart(Drills[selection].strike));
            Refresh();
        }

        private void Refresh()
        {
            stamina.text = options.Stamina ? "无限体力　　　开" : "无限体力　　　关";
            spirit.text = options.Spirit ? "无限战意　　　开" : "无限战意　　　关";
            move.text = "切换招式　　" + Drills[selection].label + "   ›";
            options.Refill();
        }

        internal void Refill() => options.Refill();
        internal void Hide() => background.gameObject.SetActive(false);
    }
}
