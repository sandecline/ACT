using System;
using UnityARPG.Combat;
using UnityARPG.Enemy;
using UnityEngine;
using UnityEngine.UI;
using static UnityARPG.UI.EncounterMenuWidgets;

namespace UnityARPG.UI
{
    internal sealed class BattleHistoryPanel
    {
        private readonly Text[,] cells = new Text[3, 4];
        private readonly Text status;
        private readonly Button retry, export;

        internal BattleHistoryPanel(Transform page, Button template, Text style, Func<bool> available)
        {
            var card = new GameObject("BattleHistory", typeof(RectTransform), typeof(Image));
            var panel = (RectTransform)card.transform;
            panel.SetParent(page, false);
            panel.anchorMin = panel.anchorMax = panel.pivot = new Vector2(0, 1);
            panel.anchoredPosition = new Vector2(866, -200);
            panel.sizeDelta = new Vector2(917, 680);
            var image = card.GetComponent<Image>();
            image.raycastTarget = false;
            image.color = new Color32(13, 28, 35, 248);
            Text Label(string name, string label, float x, float y, float width, int size = 27)
            {
                var text = Copy(style, panel, name, x, y);
                text.rectTransform.sizeDelta = new Vector2(width, size + 22);
                text.fontSize = size;
                text.text = label;
                text.alignment = TextAnchor.MiddleLeft;
                return text;
            }
            var title = Label("HistoryTitle", "挑战记录", 48, 39, 510, 42);
            title.color = new Color32(233, 224, 204, 255);
            Label("HistoryMode", BattleJournal.Mode switch
            {
                "Validation" => "验证模式",
                "Editor" => "编辑器试玩",
                _ => "本地战绩"
            }, 686, 52, 165, 24);
            var xs = new[] { 48, 192, 341, 492, 716 };
            var headers = new[] { "难度", "挑战", "胜利", "首次通关", "最快用时" };
            var modes = new[] { "简单", "普通", "困难" };
            for (var col = 0; col < headers.Length; col++)
                Label("Column" + col, headers[col], xs[col], 142, 150, 25).color = new Color32(211, 170, 100, 255);
            for (var row = 0; row < 3; row++)
            {
                var y = 208 + row * 73;
                Label("Mode" + row, modes[row], xs[0], y, 135);
                for (var col = 0; col < 4; col++)
                    cells[row, col] = Label($"Entry{row}_{col}", "—", xs[col + 1], y, col == 2 ? 217 : 147);
            }
            status = Label("HistoryStatus", "", 48, 435, 826, 23);
            status.rectTransform.sizeDelta = new Vector2(826, 82);
            Button Add(string name, string label, float x, System.Action act)
            {
                var button = EncounterMenuWidgets.Action(template, panel, name, label, x, 547,
                    () => { if (available()) act(); });
                ((RectTransform)button.transform).sizeDelta = new Vector2(257, 80);
                var caption = Caption(button);
                caption.rectTransform.sizeDelta = new Vector2(212, 80);
                caption.fontSize = 26;
                return button;
            }
            export = Add("ExportRecords", "导出 CSV", 48, Export);
            Add("CopyRecordsPath", "复制目录路径", 328, () =>
            {
                GUIUtility.systemCopyBuffer = BattleJournal.Current.Folder;
                status.text = "已复制记录目录，可粘贴到文件资源管理器地址栏。";
            });
            retry = Add("RetryRecords", "重试保存", 608, () =>
            {
                BattleJournal.Current.Retry();
                Refresh();
            });
        }

        internal void Refresh()
        {
            var archive = BattleJournal.Current;
            var history = archive.ReadHistory();
            for (var i = 0; i < 3; i++)
            {
                var stats = history.For((BossDifficulty)i);
                cells[i, 0].text = stats.Attempts.ToString();
                cells[i, 1].text = stats.Victories.ToString();
                cells[i, 2].text = stats.FirstWin?.LocalDateTime.ToString("yyyy-MM-dd") ?? "—";
                cells[i, 3].text = stats.BestSeconds is double t ? Clock(t) : "—";
            }
            retry.gameObject.SetActive(archive.Pending > 0);
            export.interactable = history.Readable && history.Count > 0;
            status.text = !history.Readable ? "读取失败，请检查记录目录。" :
                history.Invalid.Count > 0 ? $"已跳过 {history.Invalid.Count} 个异常文件。首个文件为 {history.Invalid[0]}" :
                history.Count == 0 ? "完成挑战后，战绩将显示在这里。" : "中途退出和重开不计入挑战次数。";
            if (archive.Pending > 0) status.text += $"  另有 {archive.Pending} 局待保存。";
        }

        internal static string Clock(double seconds)
        {
            var tenths = (long)Math.Floor(seconds * 10);
            return $"{tenths / 600:00}:{tenths / 10 % 60:00}.{tenths % 10}";
        }

        private void Export()
        {
            status.text = BattleJournal.Current.Export(out _)
                ? "CSV 已导出。点击“复制目录路径”查看文件。"
                : "导出失败，请检查磁盘空间与目录写入权限后重试。";
        }
    }
}
