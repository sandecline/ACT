using UnityEngine;
using UnityEngine.UI;

namespace UnityARPG.UI
{
    // 左侧沿用可改键的十一行，右侧用动作名描述派生，避免把默认按键写进说明。
    internal static class CombatHelpLayout
    {
        internal static Text Install(Text keys)
        {
            var root = keys.transform.parent;
            var descriptions = root.Find("Descriptions").GetComponent<Text>();
            descriptions.rectTransform.anchoredPosition = new Vector2(650, -315);
            descriptions.rectTransform.sizeDelta = new Vector2(478, 505);
            descriptions.lineSpacing = keys.lineSpacing = 1.2f;
            descriptions.text = string.Join("\n", new[]
            {
                "移动", "按住奔跑", "转动镜头，锁定时横拨切换目标", "锁定或解除锁定",
                "轻击，按节奏点击可连斩四刀", "重击，松开突刺，蓄满自动强化",
                "方向闪避，无方向输入时后撤", "喝药，生效后可闪避取消", "暂停、继续或从菜单重开",
                "法术（尚未开放）", "来袭时点按弹反，按住正面格挡"
            });

            void Section(string name, int y, string title, string body)
            {
                var caption = EncounterMenuWidgets.Copy(keys, root, name + "Title", 1160, y);
                caption.rectTransform.sizeDelta = new Vector2(640, 40);
                caption.text = title;
                caption.lineSpacing = 1;
                caption.fontSize = 26;
                var detail = EncounterMenuWidgets.Copy(descriptions, root, name, 1160, y + 39);
                detail.rectTransform.sizeDelta = new Vector2(640, 80);
                detail.fontSize = 24;
                detail.lineSpacing = 1.04f;
                detail.text = body;
            }

            Section("SheatheInstructions", 312, "01   轻击接纳刀",
                "普通轻击中或收招后按轻重击，零战意可用。\n也可按住轻击补重击。居合后须重新轻击。");
            Section("IaiInstructions", 438, "02   拔刀斩与居合",
                "已收刀时，轻击拔刀，点重击识破攒战意。\n按住重击蓄势，松开迎击，每阶耗一格。");
            Section("BranchInstructions", 564, "03   战意派生",
                "有一格战意时，闪避后组合输入使出追风斩。\n弹反成功后组合输入使出断势斩。");
            Section("ExecutionInstructions", 690, "04   破势与处决",
                "攻击或弹反削减首领架势。破势后靠近正面，\n看到处决提示时点轻击。投技请闪避。");
            return root.Find("ContinuationHelp").GetComponent<Text>();
        }
    }
}
