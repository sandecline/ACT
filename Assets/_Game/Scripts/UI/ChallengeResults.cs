using System;
using UnityARPG.Combat;
using UnityARPG.Enemy;
using UnityEngine;
using UnityEngine.UI;
using static UnityARPG.UI.EncounterMenuWidgets;

namespace UnityARPG.UI
{
    internal sealed class ChallengeResults
    {
        private readonly Text description, summary, outcome;
        private readonly Text details, saveState;
        private readonly Button retry;

        internal ChallengeResults(Transform root, Button template, Text title, Text hint,
            Action<BossDifficulty> launch, Func<bool> available)
        {
            outcome = title;
            description = root.Find("DeathDescription").GetComponent<Text>();
            var card = Copy(root.Find("Panel").GetComponent<Image>(), root, "ChallengeSummary", 934, 120).transform;
            Copy(title, card, "SummaryTitle", 60, 54).text = "本局记录";
            summary = Copy(description, card, "SummaryValues", 60, 177);
            details = Copy(description, card, "SummaryRates", 387, 177);
            summary.rectTransform.sizeDelta = details.rectTransform.sizeDelta = new Vector2(327, 208);
            summary.lineSpacing = details.lineSpacing = 1.45f;
            saveState = hint;
            retry = EncounterMenuWidgets.Action(template, root, "RetrySave", "重试保存本局记录", 140, 774, () =>
            {
                if (!available()) return;
                BattleJournal.Current.Retry();
                SetSaveState("记录已保存");
            });
            Copy(description, card, "ChangeDifficulty", 60, 393).text = "更换难度并开始新挑战";
            void Add(BossDifficulty mode, string text, float y) =>
                EncounterMenuWidgets.Action(template, card, "Retry" + mode, text, 60, y, () => launch(mode));
            Add(BossDifficulty.Easy, "简单", 468);
            Add(BossDifficulty.Normal, "普通", 566);
            Add(BossDifficulty.Hard, "困难", 664);
        }

        internal void Show(PlayerAttackController player, ActorHealth opponent, bool playerAlive)
        {
            var boss = opponent.GetComponent<EnemyAttackController>();
            var difficulty = EncounterSelection.Challenge switch
            {
                BossDifficulty.Easy => "简单",
                BossDifficulty.Hard => "困难",
                _ => "普通"
            };
            outcome.text = playerAlive ? "挑战胜利" : opponent.IsAlive ? "挑战失败" : "同归于尽";
            var seconds = boss.Approach.Elapsed;
            var record = player.Exchange.Statistics?.Record;
            var duration = boss.Approach.HasStarted ? BattleHistoryPanel.Clock(record?.seconds ?? seconds) : "尚未接战";
            description.text = $"蚀刃将军    /    {difficulty}    /    {duration}";
            summary.text = record == null ? "尚无对局数据" :
                $"造成伤害    {record.damageDealt:0.#}\n承受伤害    {record.damageTaken:0.#}\n" +
                $"成功弹反    {record.parries} 次\n实际治疗    {record.restored:0.#}";
            details.text = record == null ? "未进入警戒范围" :
                $"命中率    {record.Accuracy}\n弹反率    {BattleRecord.Ratio(record.parries, record.parryAttempts)}\n" +
                $"破势    {record.breaks} 次\n处决    {record.executions} 次";
            SetSaveState(record == null ? "未接战，不计入历史" : record.mode switch
            {
                "Validation" => "验证对局，不计入历史",
                "Fallback" => "使用备用配置，不计入历史",
                "Editor" => "已保存到编辑器战绩",
                _ => "本局记录已保存"
            });
        }

        private void SetSaveState(string message)
        {
            var pending = BattleJournal.Current.Pending > 0;
            retry.gameObject.SetActive(pending);
            saveState.gameObject.SetActive(!pending);
            saveState.text = message;
        }
    }
}
