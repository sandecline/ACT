# UnityARPG

本科毕业设计：《基于Unity的3D近战战斗系统的设计与实现》。目标 Windows PC，根命名空间 UnityARPG。

![C16c 月下主菜单实机画面](Docs/Evidence/Combat-C16c-9f90cb08bdeb42baa066326c48d0b721-20270102-151713-690/Modes.png)

## C12 至 C16 更新

| 阶段 | 主要变化 | 实机画面 |
|---|---|---|
| C12 | 改善轻重击组合输入的容错、首领起手提示和命中反馈 | [首领起手](Docs/Evidence/Combat-C16c-9f90cb08bdeb42baa066326c48d0b721-20270102-151713-690/BossCleave.png) |
| C13 | 调整双方武器触及距离，挥刀时随招式跟步，近身缩短位移 | [近身交锋](Docs/Evidence/Combat-C16c-9f90cb08bdeb42baa066326c48d0b721-20270102-151713-690/BossImpact.png) |
| C14 | 普通轻击后零战意也能收刀。点重击识破，按住重击蓄势，松开出刀 | [三阶居合](Docs/Evidence/Combat-C14c-Final-2027-01-02-Editor/Iai/Preview.png) |
| C15 | 降低体力消耗，四刀合计 42 点。强化引刀、刀轨、停刀和命中音效 | [四段轻击](Docs/Evidence/Combat-C15c-Check-2027-01-02-Editor/Light/Preview.png) |
| C16 | 重绘主菜单，统一训练、设置、战绩与结算。加入刀光、飘叶、锁定收拢和掉血残影 | [战斗界面](Docs/Evidence/Combat-C16c-9f90cb08bdeb42baa066326c48d0b721-20270102-151713-690/Light3.png) · [训练](Docs/Evidence/Combat-C16c-9f90cb08bdeb42baa066326c48d0b721-20270102-151713-690/Training.png) · [结算](Docs/Evidence/Combat-C16c-9f90cb08bdeb42baa066326c48d0b721-20270102-151713-690/Victory.png) |

合并检查通过 222/223 项。修正轻击中暂停改键后的闪避提示，专项复测 90/90 项通过。Windows 武士与骑士版、灰盒版的战斗样本一致。详见[检查记录与限制](Docs/TestRecords.md#c16-界面与动画)。


## 从 GitHub 克隆后运行

1. 在 Unity Hub 中添加仓库根目录，使用 **Unity 6000.3.24f1** 打开，等待依赖解析和首次资源导入完成。
2. 打开 [MainMenu.unity](Assets/_Game/Scenes/MainMenu.unity)，进入播放模式。从“操作说明”查看按键，选择“开始练习”或“挑战首领”。
3. 首领使用随工程提供的 KayKit 资源。武士原始模型按许可单独获取，缺少时玩家使用灰盒。需要武士外观时按[导入与恢复说明](Docs/AssetSources.md#试用武士的导入与恢复)还原。
4. 如需 Windows 开发版，安装 Windows Build Support（Mono），在编辑器中选择 `UnityARPG > Build > Build Combat Config Windows64`。当前调参文件位于 [StreamingAssets/Config](Assets/StreamingAssets/Config)。

仓库保留[测试汇总](Docs/PlayModeResults.md)、文档引用的运行截图和选定的实测数据。克隆后可在浏览器打开[四刀慢放](Docs/Evidence/Combat-C15c-Check-2027-01-02-Editor/Light/index.html)和[三阶居合对照](Docs/Evidence/Combat-C14c-Final-2027-01-02-Editor/Iai/index.html)。下方按阶段保留的 `Builds/`、`Logs/` 及原始测试 XML 链接指向开发机本地文件。学校任务书、个人设置和受限素材未随源码发布。

## 开发进度

**2027-01-02 进度**　[续做检查点](Docs/ProjectOverview.md#续做检查点)记录最新节点、证据和下一步。[核心战斗设计](Docs/CombatDesign.md)包含训练与三档首领挑战、[模块职责](Docs/CombatDesign.md#模块边界)、[配置和排错](Docs/CombatDesign.md#数值配置与调试)。练习场已接入四段太刀、普通居合和三阶蓄势居合，R 默认喝药。重开请从 Esc 暂停菜单或死亡页选择“重新开始”。

**实现图解**　[战斗模块关系](Docs/Architecture.md#战斗模块关系) · [太刀动作转换](Docs/Architecture.md#太刀动作转换) · [命中与结算](Docs/Architecture.md#命中与结算) · [Windows 实测数据](Docs/TestRecords.md#c14c-三分钟运行复测)

**C16c 自由训练和挑战**　打开 [UnityARPG.exe](Builds/Windows/Playtest-Combat-C16c-20270102-205136-740/UnityARPG.exe)，请保留整个目录。同目录有[试玩说明](Builds/Windows/Playtest-Combat-C16c-20270102-205136-740/试玩说明.txt)、[灰盒对照](Builds/Windows/Playtest-Combat-C16c-20270102-205136-740/Graybox.cmd)和首领预览。主菜单[操作说明](Docs/Evidence/Combat-C16c-9f90cb08bdeb42baa066326c48d0b721-20270102-151713-690/Controls.png)可查实际组合键和各招条件。点“挑战首领”选择难度，进入警戒圈后开始计时。点“开始练习”保留三名目标，按 Esc 可恢复生命、开启无限体力和战意、切换敌招。选好招式后点击“按所选招式重新训练”，重开会关闭辅助。[训练页](Docs/Evidence/Combat-C16c-9f90cb08bdeb42baa066326c48d0b721-20270102-151713-690/Training.png) · [难度](Docs/Evidence/Combat-C16c-9f90cb08bdeb42baa066326c48d0b721-20270102-151713-690/Difficulty.png) · [挑战](Docs/Evidence/Combat-C16c-9f90cb08bdeb42baa066326c48d0b721-20270102-151713-690/Challenge.png) · [结算](Docs/Evidence/Combat-C16c-9f90cb08bdeb42baa066326c48d0b721-20270102-151713-690/Victory.png)

**界面与动效**　[月下主菜单](Docs/Evidence/Combat-C16c-9f90cb08bdeb42baa066326c48d0b721-20270102-151713-690/Modes.png)支持方向键与鼠标导航。实色条给出当前值，浅金色[受击残影](Docs/Evidence/Combat-C16c-Check-2027-01-02-Editor/CombatHUD-UI4-Editor-2026-11-17/HealthLoss.png)标出刚刚损失的生命或架势。[界面验证](Docs/TestRecords.md#c16-界面与动画)

**四刀实机对照**　[逐帧看斜斩、横扫、上撩、重劈](Docs/Evidence/Combat-C15c-Check-2027-01-02-Editor/Light/index.html)。段数在角色右侧，白色表示当前刀次，造成伤害后转金。四刀体力总费用为 42，闪避每次 16，体力上限仍为 100。敌方正面剑招多够 0.12 米，保留原有起手时序。[交付记录](Docs/TestRecords.md#c15-四刀读段与命中反馈)

**C13 攻击距离**　松开方向键连出四刀，空挥最多向前 2.36 米。普通突刺跨 0.88 米，蓄满跨 1.42 米。贴身时自动缩短。对手的横断和回锋也会向前跟步，等其确定方向后可以侧闪。见[各招参数](Docs/CombatDesign.md#c13-攻击范围与脚步)和[首领举剑画面](Docs/Evidence/Combat-C16c-9f90cb08bdeb42baa066326c48d0b721-20270102-151713-690/BossDelayed.png)。

**收刀与读招**　零战意时也可按住轻击打出一刀，再补按重击。松开两键，等“已收刀”再点轻击拔刀，或点重击识破。至少一整格时按住重击蓄势，松开迎击。也可以在轻击中或收招后 0.6 秒内重新同时按两键。近身时看剑锋蓄力和手臂方向，屏幕边缘泛红表示已经扣血。[实际收刀提示](Docs/Evidence/Combat-C16c-9f90cb08bdeb42baa066326c48d0b721-20270102-151713-690/Ready.png) · [首领抬剑](Docs/Evidence/Combat-C16c-9f90cb08bdeb42baa066326c48d0b721-20270102-151713-690/BossCleave.png) · [受击画面](Docs/Evidence/Combat-C16c-9f90cb08bdeb42baa066326c48d0b721-20270102-151713-690/BossImpact.png) · [验证范围](Docs/TestRecords.md#c14-零战意收刀与居合)

**三阶动作对照**　[同步慢放与逐帧查看](Docs/Evidence/Combat-C14c-Final-2027-01-02-Editor/Iai/index.html) · [一闪](Docs/Evidence/Combat-C16c-9f90cb08bdeb42baa066326c48d0b721-20270102-151713-690/Flash.png) · [断月](Docs/Evidence/Combat-C16c-9f90cb08bdeb42baa066326c48d0b721-20270102-151713-690/Cross.png) · [无痕](Docs/Evidence/Combat-C16c-9f90cb08bdeb42baa066326c48d0b721-20270102-151713-690/Trace.png) · [回鞘](Docs/Evidence/Combat-C16c-9f90cb08bdeb42baa066326c48d0b721-20270102-151713-690/TraceReturn.png)。慢放和实机截图保存在开发机，生成步骤见[验证记录](Docs/TestRecords.md#c14-零战意收刀与居合)。

**建议试玩顺序**　先在训练中选“横断与回锋”，重开后用 F 对比长按格挡和松开重按连续弹反。再选择“天陨”，观察落点圈后侧闪。练习居合时可在训练页开启无限战意。最后用普通难度挑战，检查处决、第二阶段与结算。[连弹](Docs/Evidence/Combat-C11f-Delivery-2026-12-31-Editor/Modes/Parry.png) · [天陨](Docs/Evidence/Combat-C11d-Full-2026-12-30-Editor/Modes/Meteor.png) · [处决](Docs/Evidence/Combat-C11d-Full-2026-12-30-Editor/Boss/ExecutionContact.png) · [人工试玩清单](Docs/TestRecords.md#c11-人工试玩清单)

**近身与终局**　处决与投技时镜头会向侧面移动。战斗在致命一击时结算，倒地和结果页淡入期间不会误点重开。[首领倒地](Docs/Evidence/Combat-C11g-8274a8e634c547d6a277ba7b3b76a734-20261231-014520-028/KnightFall.png) · [同归于尽](Docs/Evidence/Combat-C11f-Delivery-2026-12-31-Editor/Modes/DoubleFall.png) · [三分钟帧间隔](Docs/Evidence/Combat-C11f-fd030972fe814520aa7a8bcb84e23022-20261231-011742-774-Sustained/FrameTiming.svg)

**战绩与导出**　进入“挑战首领”即可查看分难度的首胜、最快和挑战及胜利次数。点击“导出 CSV”，再点击“复制目录路径”，将路径粘贴到文件资源管理器地址栏。每局 JSON 与 CSV 保存在同一处。重开、中途退出会单独标注，训练与自动验证不计入正式成绩。[战绩页验证画面](Docs/Evidence/Combat-C11g-8274a8e634c547d6a277ba7b3b76a734-20261231-014520-028/History.png)中的时间为自动测试用时。

**双阶段首领预览**　运行 [BossPreview.cmd](Builds/Windows/Playtest-Combat-C16c-20270102-205136-740/BossPreview.cmd)，点“开始练习”，向中央敌人走约 3 米。正面先观察横断、回锋后是否举剑下劈。后仰停剑时等它真正发力再点 F。试着在回锋前摇绕侧或拉远，观察回天、贯阵或坠山。贴身崩肩时保持防御或闪避。抓取时闪开，破势后站正面按轻击处决。半血觉醒后，狂刃逐刀弹反，血月可以格挡，妖威的延迟爆发与天陨需要离圈或闪避。两侧静止靶保留。[裂地](Docs/Evidence/Combat-C11g-8274a8e634c547d6a277ba7b3b76a734-20261231-014520-028/BossCleave.png) · [沉锋](Docs/Evidence/Combat-C11g-8274a8e634c547d6a277ba7b3b76a734-20261231-014520-028/BossDelayed.png) · [验收记录](Docs/TestRecords.md#双阶段首领交付验证)

预览模式的默认难度在游戏目录的 `UnityARPG_Data/StreamingAssets/Config/EnemyAttack.json` 中调整。将 `bossTactics.mode` 改为 `easy`、`normal` 或 `hard` 后重开。正式挑战使用菜单所选档位。普通档 2500 生命、250 架势，狂刃最多五刀。[觉醒](Docs/Evidence/Combat-C11g-8274a8e634c547d6a277ba7b3b76a734-20261231-014520-028/BossAwakening.png) · [第二阶段](Docs/Evidence/Combat-C11g-8274a8e634c547d6a277ba7b3b76a734-20261231-014520-028/BossSecond.png) · [难度初值](Docs/CombatDesign.md#决策与公平性)

**C6b 失焦暂停**　战斗中切到其他窗口，游戏会自动暂停并解锁目标。切回后，松开原先按住的键，再按 Esc 或点“继续练习”。敌人的前摇、玩家的闪避和喝药会接着进行，未完成的蓄力取消。[实机暂停画面](Docs/Evidence/Combat-C6b-4e847530f4f142648559126683fa1689-20261229-062247-951/FocusPaused.png) · [人工验收步骤](Docs/TestRecords.md#失焦暂停与恢复验收)

**C6a 药剂**　受伤后按一次 R，每局 5 次，每次最多恢复 35 点生命。抬手 0.9 秒后扣药并恢复，随后可闪避取消，完整动作 1.5 秒。生效前受击不扣药，同刻先回血。可按步行速度的 40% 移动。满血或用完时拒绝，零体力可喝，喝药结束连段并保留战意。[正面动作](Docs/Evidence/Combat-C6a-Full-2026-12-29-Editor/Character/DrinkFront.png) · [实机药量](Docs/Evidence/Combat-C6a-30b03e8c82804dc4834145047b9fda76-20261229-030244-161/Healed.png)

旧重开自定义键不再生效。如果原有操作已占用 R 或 F，进入“设置 → 按键设置”，为显示“未绑定”的喝药或防御补配空闲键并应用。左下角显示实际绑定、剩余次数和喝药进度。可在 [Healing.json](Assets/StreamingAssets/Config/Healing.json) 中调整 `uses`、`amount`、`applyAt`、`duration` 和 `walkRatio`。次数为非负整数，恢复量大于零，生效时刻不得晚于结束，步行倍率为 0 到 1。修改后从菜单重开。

**G4d 主角骨架**　练习场默认显示[试用武士](Docs/AssetSources.md#试用武士的导入与恢复)。走跑、四段轻击、突刺、纳刀、拔刀斩、居合、派生、闪避、防御和倒地已接入，外观可换。Unity 运行时可在 Player/Visual 的 PlayerAttackPresentation 组件菜单选择“切换骨架与灰盒（运行时）”。Windows 附加 `-unityarpg-graybox` 可用灰盒启动。看[一闪实机图](Docs/Evidence/Combat-G4d-3aa85e3ba8044582bf26a4a08ece397a-20261229-015007-397/Flash.png)或[灰盒对照](Docs/Evidence/Combat-G4d-3aa85e3ba8044582bf26a4a08ece397a-20261229-015028-523/Flash.png)。

**C14 两种居合**　收刀完成后新按重击，前 0.12 秒内可普通识破，成功回 50 战意。未触发则继续按住蓄势，约 0.34 / 0.60 / 0.94 秒达到一闪、断月、无痕。松开才扣对应整格并另开 0.12 秒识破窗。未够一阶松开不扣费，不重开窗口。成功反击伤害为 18 / 40 / 85 / 150。普通失误无伤害，蓄势失误斩中按 40% 结算。可在 [FightingSpirit.json](Assets/StreamingAssets/Config/FightingSpirit.json) 的 `iai` 调整各级数值，在 [EnemyAttack.json](Assets/StreamingAssets/Config/EnemyAttack.json) 用 `canIaiCounter` 指定敌招能否识破，从菜单重开生效。详见[居合识破](Docs/CombatDesign.md#居合识破)。

**C14 纳刀与拔刀**　普通轻击中或自然收招后 0.6 秒内同时按轻重击，可在完整收招后纳刀。四刀均可，空挥也有效。入姿消耗 5 体力，需要留下正余额。准备 0.35 秒后可慢走、闪避退出或按轻击发动拔刀斩。准备期间不能行动，持刀待发时不能格挡或弹反。待发每秒耗 7 体力，耗完退出，拔刀斩另需 12 体力，普通命中增加 15 战意。可调整 FightingSpirit.json、Player.json 和 PlayerAttack.json 的 `drawSlash`。

**C5c 战意派生**　闪避结束 0.35 秒内同时按轻重击发动追风斩，耗 10 体力并突进 2.1 米，命中可接原下一刀。弹反成功后松开防御，在 0.45 秒内同时按轻重击发动断势斩，耗 12 体力并削减 40 架势，结束当前连段。两招都要求足额体力与一整格战意，出招扣费，未命中不退费。窗口在 FightingSpirit.json，体力在 Player.json，伤害、时序和位移在 PlayerAttack.json 的 `pursuit`、`breaker`。C5b 构建不含这两招。

**C5b 战意**　左上三格蓝条，每格默认 100 点。四刀分别获得 10、10、15、25 点，普通和蓄满突刺获得 20、35 点，弹反成功获得 30 点。闪避或弹反保留的下一刀命中额外获得 10 点。同一刀扫中多人只给一份，空挥没有收益。战意不会随时间减少，受击与破防保留，死亡或重开清零。收益、每格点数和格挡倍率可在 [FightingSpirit.json](Assets/StreamingAssets/Config/FightingSpirit.json) 中修改。

**C4c 敌人架势**　锁定中央敌人可看到金色架势条。默认上限 250，弹反削减 20。持续施压可打断敌人并使其破势，0.5 秒踉跄后进入 2.5 秒可处决阶段，再用 1 秒起身。破势时正面贴近按轻击处决。5 秒未受架势伤害时开始恢复，敌人生命越低恢复越慢。[EnemyAttack.json](Assets/StreamingAssets/Config/EnemyAttack.json) 的 `posture` 调整上限、恢复和各阶段秒数。攻击的 `impactLevel` 必须超过目标当前抗打断等级才造成普通硬直，破势可强制中断。

**C3c 弹反**　正面攻击到来前点按 F，默认 0.16 秒内命中可弹反，回 10 点体力并把仍有效的续势延长至至少 1.8 秒。连续弹反要松开再按，错过后冷却 0.4 秒。保持按住可格挡。

**C3b 防御**　默认按住 F 格挡正面 120° 内的普通近战攻击。原地敌人每刀消耗 20 体力，刚好耗尽仍能挡住，体力不足会破防、承受一半伤害并硬直 1.2 秒。举刀期间不能奔跑，体力恢复每秒 8。可在 [Defense.json](Assets/StreamingAssets/Config/Defense.json) 调整。旧改键若占用 F，保留原操作，请在主菜单或暂停页的按键设置中为防御选择空闲键并应用。

**C15a 玩家体力**　[Player.json](Assets/StreamingAssets/Config/Player.json) 控制体力上限 100、轻击 8 / 8 / 11 / 15、普通和蓄满突刺 18 / 24、闪避 16、奔跑每秒 6。体力为正可透支一次，余额不大于零时无法攻击、闪避或奔跑。左上角最低显示 0，恢复先偿还欠额。耗尽后停止奔跑输入再重新按下即可在恢复后奔跑。普通恢复延迟 0.65 秒，耗尽延迟 1.05 秒，空闲和普通移动时每秒恢复 30。

**C2b 组合输入**　[轻重击组合输入](Docs/Architecture.md#轻重击组合输入)已通过[完整回归 298/298](Docs/Evidence/Combat-C2b-Full-2026-12-27.xml)。只有派生窗口开放时才等待组合。轻重顺序不限，两键需重叠按住，按下间隔默认最多 70 毫秒。可在 [PlayerAttack.json](Assets/StreamingAssets/Config/PlayerAttack.json) 根字段 `chordWindowMs` 填非负整数毫秒，省略或填 `null` 恢复默认。派生窗口外按[原动作优先级](Docs/Architecture.md#动作许可与中断基线)处理，合法闪避优先，轻重同按优先重击。可查看 `PlayerDodgeController.StartBlockReason` 排查闪避。

**C2c 方向与闪避**　[前摇修正与闪避缓存](Docs/Architecture.md#攻击方向与闪避缓存)已接入。攻击时用 WASD 微调，锁定时追踪原目标。逐招 `windupTurnDegrees` 取 0～180°，轻击默认 35°，突刺默认 20°。在 [PlayerDodge.json](Assets/StreamingAssets/Config/PlayerDodge.json) 调整 `inputBufferDuration`，单位秒，默认 0.12，填 0 关闭提前输入。

**C11 历史验证**　C11g [菜单与结算 28/28](Docs/TestRecords.md#c11g-操作说明与试玩包)，C11f [合并回归 68/68](Docs/Evidence/Combat-C11f-Delivery-2026-12-31.xml)，C11d [PlayMode 461/461](Docs/Evidence/Combat-C11d-Full-2026-12-30.xml)。Windows [骨架](Docs/Evidence/Combat-C11g-8274a8e634c547d6a277ba7b3b76a734-20261231-014520-028/PlayerRun.json)和[灰盒](Docs/Evidence/Combat-C11g-8274a8e634c547d6a277ba7b3b76a734-20261231-014648-396/PlayerRun.json)各通过主流程 140 条、[首领与跨进程验证](Docs/Evidence/Combat-C11g-8274a8e634c547d6a277ba7b3b76a734-20261231-014520-028/Relaunch.json) 104 条，[战斗取样相同](Docs/Evidence/Combat-C11g-8274a8e634c547d6a277ba7b3b76a734-20261231-014648-396/FileChecks.json)。[直道验证](Docs/Evidence/Combat-C11g-8274a8e634c547d6a277ba7b3b76a734-20261231-014520-028/Movement.json)另通过 32 条，C11f [普通挑战三分钟连续采样](Docs/TestRecords.md#三分钟连续战斗)在本机 1080p 下平均 59.96 FPS，含模拟输入和验证补血。真实按键手感、切窗和 1440p 死亡页操作待人工验收。

复测时先在 Unity 菜单运行 `UnityARPG > Build > Build Combat Config Windows64`，再从工程根目录执行 `./Tools/Verify-CombatConfig.ps1`。复制 PASS 输出中的证据目录，将其作为 `-CompareTo` 参数，运行 `./Tools/Verify-CombatConfig.ps1 -Graybox -CompareTo '上次的证据目录'`。两次分别用 Logs 下的独立副本模拟输入、重开四次并复原配置。脚本会检查构建标识、文件摘要及十组主角动作和三组首领记录。每个独立副本都在隔离的按键存档中改键、重启验证并恢复默认。

**C1c 调整玩家招式**　打开 [PlayerAttack.json](Assets/StreamingAssets/Config/PlayerAttack.json)，按下表找到目标招式，改动需要调整的字段，以 UTF-8 保存。进入练习或从菜单重开后生效，本局保持开局时的取值。

| 招式 | 一·斜风 | 二·逆月 | 三·横云 | 四·断岳 | 普通突刺 | 蓄满突刺 |
|---|---:|---:|---:|---:|---:|---:|
| 配置键 | `light1` | `light2` | `light3` | `light4` | `heavy` | `chargedHeavy` |
| 基础伤害 `damage` | 10 | 12 | 16 | 28 | 22 | 36 |
| 前摇 `windup`（秒） | 0.18 | 0.16 | 0.24 | 0.38 | 0.32 | 0.24 |
| 生效 `active`（秒） | 0.12 | 0.14 | 0.18 | 0.16 | 0.14 | 0.18 |
| 后摇 `recovery`（秒） | 0.30 | 0.28 | 0.34 | 0.52 | 0.46 | 0.58 |
| 踏步 `stepDistance`（米） | 0.50 | 0.42 | 0.64 | 0.80 | 0.88 | 1.42 |
| 判定前端 `reach`（米） | 2.02 | 2.04 | 2.12 | 2.20 | 2.12 | 2.26 |
| 横向半宽 `halfWidth`（米） | 1.10 | 1.28 | 1.42 | 0.84 | 0.40 | 0.43 |
| 可取消起点 `dodgeCancelRecoveryStart` | 0.4 | 0.4 | 0.5 | 0.7 | 0.5 | 0.5 |
| 架势伤害 `postureDamage` | 5 | 6 | 10 | 22 | 12 | 20 |

上表为当前默认值。单招踏步可设为 0～3 米，0 关闭。落地时从前摇末段开始蹬步，在生效段内落脚，碰墙或受击中断时不补走剩余距离。伤害可为零，三个阶段各至少 0.01 秒。突刺的蓄力等待时间单独计算。六招默认都开启后摇闪避取消（`dodgeCancelEnabled` 为 `true`），设为 `false` 可关闭。`dodgeCancelRecoveryStart` 是已过后摇的比例，取 0 可从后摇开始取消，取 1 时窗口为空。

根字段 `bladeExtension` 同步加长太刀和鞘（默认 0.36 米），`stopGap` 限制普通进攻贴近正前方活目标的距离（默认 1.12 米）。`reach` 从每帧角色根位置沿朝向量到判定盒的远端，显式指定后不叠加刀长。四刀在平地空挥共前进 2.36 米。遇近身对手、碰撞或中断时会缩短。另见[分招距离表](Docs/CombatDesign.md#c13-攻击范围与脚步)。

例如将 `light1` 的 `windup` 改为 0.30，`dodgeCancelRecoveryStart` 改为 0.75，其余留为 `null`。首刀在 0.30 秒开始判定，0.42 秒进入后摇，0.645 秒起可取消，0.72 秒结束。在取消窗口前 0.12 秒内按下闪避可以缓存。按得太早，即使持续按住也不会自动续期。

招式数值缺省或为 `null` 时沿用该招资产值。原先只配置伤害的 v1 文件仍可用。跑完整基线回归前请恢复所有参数为 `null` 的默认文件，保留 `schemaVersion` 为 1。

**C1d 调整闪避与续势**　编辑 [PlayerDodge.json](Assets/StreamingAssets/Config/PlayerDodge.json)，从菜单重开。所有时间单位为秒，字段缺省或为 `null` 时继承场景值。下表是当前灰盒的默认参数。

| 字段 | 默认值 | 含义 |
|---|---:|---|
| `distance` | 3 | 无阻挡时的位移米数，至少 0.01 |
| `moveDuration` | 0.30 | 位移时间，至少 0.01 |
| `recoveryDuration` | 0.15 | 位移结束后的恢复时间 |
| `cooldown` | 0.35 | 闪避结束后至下次可用的冷却 |
| `invulnerabilityStart` | 0.05 | 从闪避开始计时，包含此时刻 |
| `invulnerabilityEnd` | 0.25 | 免伤结束，不含此时刻 |
| `comboContinuationWindow` | 0.35 | 轻击自然收招后保留下一段的时间 |
| `dodgeContinuationWindow` | 1 | 首次有效闪避提供的续势时间，包含位移和恢复 |

时间不能为负。免伤必须满足 `0 ≤ 起点 ≤ 终点 ≤ 位移时间`，起点等于终点可关闭免伤。例如把移动时间缩短至 0.20 时，也要将免伤结束点改到 0.20 以内。闪避续势与自然续段取较晚的截止点，连续闪避不续期。将闪避续势设为 0 可仅保留自然期限。

**C7d 调整第一阶段**　[EnemyAttack.json](Assets/StreamingAssets/Config/EnemyAttack.json) 中的 `bossBranches` 随接近和连招启用。独立版修改同目录下 `UnityARPG_Data/StreamingAssets/Config/EnemyAttack.json` 后从菜单重开。关闭 `bossBranches.enabled` 或缺省整段可回到 C7c。仅将 `maxChain` 从 3 改为 2 会保留独立起手，取消第三击。

| 招式与配置键 | 默认条件 | 前摇 / 生效 / 收招（秒） | 伤害 | 权重 / 冷却秒 |
|---|---|---|---:|---|
| 裂地 cleave | 正面 1.3～2.65 米，直接下劈 | 0.56 / 0.14 / 0.90 | 18 | 1 / 0 |
| 沉锋 delayed | 同距离，后仰停剑再劈 | 1.05 / 0.16 / 1.10 | 24 | 1 / 0 |
| 回天 spin | 侧后方 2.65 米以内，旋身扫击 | 0.60 / 0.22 / 0.95 | 15 | 3 / 2 |
| 贯阵 thrust | 正面 2.65～4.1 米，踏步直刺 | 0.70 / 0.16 / 0.95 | 16 | 3 / 3 |
| 崩肩 shoulder | 正面 1.3 米以内，可防可闪，禁弹反和识破 | 0.46 / 0.12 / 0.80 | 9 | 3 / 4 |
| 坠山 leap | 正面 4.1～5.8 米，锁向跳劈 | 1.15 / 0.18 / 1.35 | 26 | 3 / 8 |

- `close / near / mid / far` 依次为四个距离上限，边界归较近一档。`frontHalfAngle` 为正面半角 32°。`linkDelay` 是回锋生效结束到第三招判断的间隔，初值 0.16 秒。
- `seed` 初值 76。重开并复现相同站位与决策次数可复测出招。`stopWeight` 初值 1，上次分支再次入选时权重乘 `repeatScale`（初值 0.25）。将某招 `weight` 调成 0 可关掉该招。各招下的 `attack` 可独立调整时序、伤害和判定盒。
- `landingGap` 设定贯阵、坠山沿锁定方向预留的 1.45 米，`jumpHeight` 为跳劈高度 0.85 米。`shoulderStep` 为崩肩踏步 0.28 米，`pushDistance` 为受击打断后最多退 0.8 米。

**C7c 调整首领防守**　[EnemyAttack.json](Assets/StreamingAssets/Config/EnemyAttack.json) 的 `bossDefense` 仅在首领试玩并开启连招时生效。关闭 `bossDefense.enabled` 或省略整段可取消防守。再关闭第一阶段分支可回到 C7b 二连击。修改后从菜单重开。独立版请改构建目录下 `UnityARPG_Data/StreamingAssets/Config` 中的同名文件。

| 参数 | 初值 | 作用 |
|---|---|---|
| range、guardHalfAngle | 2.62 米、60° | 收招后尝试举剑的距离和正面半角，格挡时沿用此角度 |
| raise、hold、recoil | 0.18、0.70、0.18 秒 | 举剑、有效格挡、挡住后受力 |
| counterRange、counterHalfAngle | 2.50 米、35° | 受力结束时再次检查，反击不转身 |
| counter | 12 伤害，0.42、0.14、0.75 秒 | 独立前摇、生效和收招，判定盒字段同回锋 |
| retreatDistance、retreatTime、settle | 0.90 米、0.30 秒、0.25 秒 | 后撤距离、移动和停步时长，遇阻提前停 |

**C7b 调整首领连招**　修改 [EnemyAttack.json](Assets/StreamingAssets/Config/EnemyAttack.json) 的 `bossCombo`，从菜单重开后生效。首领接近逻辑启用且 `bossCombo.enabled` 为 `true` 时，中央敌人会尝试接回锋。关闭此开关或省略整个 `bossCombo`，首领会接近后单击。原地练习不使用这组参数。

| 段落 | 伤害 | 前摇 | 生效 | 完整收招 |
|---|---:|---:|---:|---:|
| 横断 `sweep` | 10 | 0.55 秒 | 0.12 秒 | 0.58 秒 |
| 回锋 `returnCut` | 12 | 0.32 秒 | 0.14 秒 | 0.75 秒 |

- 每一刀可调 `damage`、`windup`、`active`、`recovery`、`stepDistance`、`hitCenter` 与 `hitHalfExtents`。两刀沿用敌人根配置的冲击、抗打断和可识破开关。
- 横断生效结束后过 `linkDelay` 秒检查一次，默认 0.12 秒，必须短于横断完整收招。在 `linkRange` 2.56 米以内、正面左右各 `linkHalfAngle` 35 度且无遮挡，才会接回锋。未满足时按原时间收完横断，走回来不会补发。
- 横断跟步最多 0.38 米，回锋再进最多 0.22 米，均沿已锁定的方向出刀。原有 `attackInterval` 从整套结束时起算。可分别点两次 F 弹反，或提前按住 F 格挡。这里描述关闭分支的两刀对照。开启分支后可能接第三招，首领试玩默认使用骑士骨架。

**C7a 调整首领接近**　[EnemyAttack.json](Assets/StreamingAssets/Config/EnemyAttack.json) 中的 `bossApproach` 可整体省略。默认练习的对手只在攻击时跟步。编辑器中将 `enabled` 改为 `true`，从暂停菜单重新开始，即可让中央敌人接近。恢复为 `false` 后再重开即可还原。Windows 的 `BossPreview.cmd` 用 `-unityarpg-boss` 为本次进程启用首领，不会写回配置。重开仍是试玩，退出并正常启动可回到默认练习。

| bossApproach 字段 | 试玩初值 | 作用 |
|---|---|---|
| `enabled` | false | 未加启动参数时是否启用首领接近。只接受布尔值或 null |
| `alertRadius` | 7 米 | 范围内视线畅通才开始计时。退到圈外仍会追击 |
| `speed` | 2.4 米/秒 | 朝向对齐后直线接近。挡路、没有平地落点时停止 |
| `turnSpeed` | 270 度/秒 | 限制转向速度。首刀前摇开始后至收招结束不再转向和追击 |
| `stopDistance` | 2.24 米 | 主动接近的停步距离，出刀后按各招跟步 |
| `resumeDistance` | 2.50 米 | 停稳后超过该距离才重新接近，避免小步后退导致反复走停 |

停步距离须小于再接近距离，再接近距离须小于警戒半径。开启配置时，若同时设置 `detectionRange`，再接近距离不能超过它。实际出刀仍受有效攻击范围、攻击间隔和遮挡限制。调整距离不会自动加长判定盒。

**C1d 调整练习敌人**　编辑 [EnemyAttack.json](Assets/StreamingAssets/Config/EnemyAttack.json)。想让中央敌人出手更频繁，可以先将 `attackInterval` 从默认的 0.8 改成 0.5，从菜单重开后在敌人身前观察。攻击间隔从上一招结束开始计算，前摇时长不受影响。

| 字段 | 默认值 | 含义 |
|---|---|---|
| `detectionRange` | 2.80 | 触发攻击的距离，单位米，至少 0.1。命中还要通过判定盒与遮挡检查 |
| `attackInterval` | 0.8 | 开始行动或收招后的等待秒数，可为 0 |
| `damage` | 10 | 每招伤害，设为 0 时不会扣血或引起受击 |
| `windup`、`active`、`recovery` | 0.65、0.15、0.65 | 前摇、生效、后摇，各至少 0.01 秒 |
| `hitCenter` | `{"x":0,"y":1,"z":1.12}` | 判定盒在敌人局部坐标中的中心，正 Z 为前方 |
| `hitHalfExtents` | `{"x":0.94,"y":0.64,"z":0.98}` | 判定盒各轴半长，单位米，各至少 0.01 |
| `bladeExtension` | 0.32 | 剑身延长米数。判定范围由上方两个向量确定 |
| `stopGap` | 1.40 | 跟步时预留的正面距离，已经贴身时不向外弹开 |
| `stepDistance` | 0.36 | 默认练习单击的最大跟步米数。首领在各招配置中单独填写 |

判定盒每个向量可留为 `null`，覆盖时需写全三个轴。

**C1e 整组调参与排错**　工程中编辑 `Assets/StreamingAssets/Config`，Windows 包中编辑 `UnityARPG_Data/StreamingAssets/Config`。七个 JSON 都要保留并以 UTF-8 保存。进入练习或从菜单重开时一起读取，本局中途改文件不会改变正在执行的招式。

1. 单独调一个参数时，直接改值并保存即可。需要成套切换时，可在七份文件根部都增加相同的 `"revision": 1`。下次成套更新时用新的正整数，七份均省略也兼容。只填一部分或版本不一致会触发整组回退。
2. 查看 Console 或 Player 日志的“战斗配置整组生效”。版本由格式版本、可选修订号和内容摘要组成。摘要忽略空白，字段顺序变化也可能改变摘要。复现问题时同时保留构建 GUID 和七份文件。
3. 任一文件缺失、损坏、字段越界或修订号不一致时，七份一起沿用本次运行最近有效的配置。首次失败用场景和资产默认值，标记为 `v1/defaults`。根据“配置读取失败”的路径和原因修复，再从暂停菜单重开。退出程序后不保留上次有效配置。

**菜单与基础战斗 HUD 已完成 UI1–UI7 开发及自动化交付验证**。Editor 完整回归 193/193 通过；最终 Windows Player 主流程 311 条、独立重启 6 条检查通过，两个进程均由菜单退出、退出码 0。UI6 完成三种尺寸布局检查，UI7 补齐原 4E2 取消/续势验证。这是截至 2026-11-18 的历史验证结果。真实画面见 [主菜单](Docs/Evidence/Menu-UI7-Player-Final-2026-11-18/MainMenu.png)、[续势](Docs/Evidence/Menu-UI7-Player-Final-2026-11-18/Continuation.png) 和 [死亡页](Docs/Evidence/Menu-UI7-Player-Final-2026-11-18/DeathMenu.png)。

UI7 历史 [Windows 菜单版](Builds/Windows/UnityARPG-20261117-160233-285/UnityARPG.exe) 已实际运行。窗口/无边框切换、15 秒回退、分辨率预览及跨进程灵敏度保存已通过诊断，测试前设置已恢复。主流程使用模拟输入和焦点回调，实体键鼠、系统切窗、DPI、跨机器字体及长时间性能仍待人工验收；结果见 [TestRecords](Docs/TestRecords.md)。

## 通用功能进度（截至 G3b）

G1a 已统一操作说明、HUD 和死亡重开提示的格式，C6a 起 HUD 读取实际喝药键，死亡页通过按钮重开。[通用功能分段计划](Docs/ProjectOverview.md#通用功能优先分段计划)

G1a 和 G1b1 的提示、草稿与保存基础已接入 **G1b2 游戏内改键页面**。主菜单或暂停菜单进入“设置 → 按键设置”，选择操作、松开旧键后按新键，点击“应用”生效并保存；“返回设置”丢弃未应用草稿，“恢复默认”也需应用。捕获中 Esc、失焦或 10 秒超时取消本次改键，结束后先松开按键再继续操作。默认键位和战斗规则未改，Esc、鼠标旋转与左键捕获保持固定。

G1b2 完整 PlayMode **236/236 通过、退出 0**，含改键交互、三种分辨率与较长键名布局；[测试结果](Docs/Evidence/Common-G1b2-Final-PlayMode-2026-12-01.xml)、[页面](Docs/Evidence/Common-G1b2-Final-Editor-2026-12-01/BindingLongLayout/1920x1080/Page.png) 和 [冲突提示](Docs/Evidence/Common-G1b2-Final-Editor-2026-12-01/BindingLayout/1280x720/Conflict.png) 已留档。菜单重复载入后静止鼠标无法点击的问题已定位并修复。测试恢复本机原按键偏好。

**G2 场景流程已完成开发与 Editor 自动化验证**：开始练习、重开和返回主菜单共用加载入口，加载中显示提示并拦截重复操作。加载请求未能发起时保留可操作界面；重开失败时可留在暂停页，可继续、重试或返回。该段完整复测 **247/247 通过、退出 0**，见 [结果](Docs/Evidence/Common-G2-Final-PlayMode-2026-12-01.xml) 与 [重开加载画面](Docs/Evidence/Common-G2-Final-Editor-2026-12-01/SceneFlow/RestartLoading.png)。底层异步加载挂起的取消恢复未实现。

**G3a/G3b 菜单提示音与音量设置已接入。** 主菜单、暂停、死亡及设置页面的有效按钮有短提示音，返回按钮和实际执行返回的 Esc 使用返回音。两段音频由项目代码合成。[素材来源与替换方法](Docs/AssetSources.md)

在主菜单或暂停菜单打开「设置」，拖动主音量滑块后点「试听」。静音保留滑块数值，「应用」保存到本机，「返回」放弃未应用的修改。完整 PlayMode 回归 **256/256 通过**。请在 Editor 使用耳机或扬声器验收，现有 Windows 包停留在 UI7。[测试记录](Docs/TestRecords.md) · [回归结果](Docs/Evidence/Audio-G3b-PlayMode-2026-12-19.xml)

## 打开工程

在 Unity Hub 中添加当前目录 `E:\UnityProjects\ACT`，使用 Unity `6000.3.24f1` 打开。工程创建和验证状态见 [项目概览](Docs/ProjectOverview.md) 与 [测试记录](Docs/TestRecords.md)。

试玩菜单：打开 `Assets/_Game/Scenes/MainMenu.unity`，进入 Play Mode 后点击“开始练习”。战斗中按 Esc 暂停，再按继续；暂停中可重新开始、设置或返回主菜单。菜单支持方向键选择、Enter 确认；设置/操作说明页 Esc 返回上一层，显示确认中 Esc 先回退预览，主菜单根页 Esc 不退出。暂停保留已开始动作和续势，取消蓄力并清空未执行攻击；失焦自动暂停，回焦后手动继续。退出按钮在 Editor 停止 Play Mode，UI7 已验证主菜单退出，其他退出入口的人工点选待验收。中文使用机器已安装字体，来源与限制见 [AssetSources](Docs/AssetSources.md)。

设置中鼠标倍率为 0.25–3，默认 1；调整后“应用”才保存，“恢复默认”仅改草稿。显示模式为窗口/无边框全屏，分辨率从当前桌面支持范围内的常用尺寸循环选择。显示改变后有 15 秒确认，未确认、失焦或返回则恢复原设置。UI7 已验证 Player 的显示模式、尺寸变化与超时回退，仍需人工核对系统 DPI 和真实切窗操作。

`UnityARPG > UI` 下 UI1–UI5 安装已执行，已有安装重复执行只验证。Build Settings 为 MainMenu、CombatSandbox 启用，模板场景仍禁用。`UnityARPG > Build > Build Menu Windows64` 已在 UI6 执行成功：校验菜单、设置、HUD、死亡页及续势配置，按上述顺序打包两场景，将 GUID 和场景清单写入构建报告。早期构建入口保留原场景清单。G4d 复测使用上文的战斗配置构建入口。

HUD 左上显示玩家生命；中键锁定后顶部显示目标名称与生命，小框标记其瞄准点。右键蓄力时左下显示进度，松开或蓄满自动出招后隐藏；闪避保留连段时右下显示下一轻击和剩余时间，再次闪避不刷新期限。暂停/设置及死亡页中 HUD 隐藏，恢复战斗后重新显示；HUD 只读取战斗数据，不增加治疗或其他战斗规则。

死亡时自动释放光标并显示“你已倒下”，可重新开始、返回主菜单或退出。请点击按钮或使用菜单确认键。Esc 不关闭死亡页。死亡前按住的鼠标/Enter 要释放后重新按下，避免误触；失焦不接受操作，回焦仍留在死亡页。死亡不会另设暂停倍率，若从暂停/设置进入死亡页则恢复此前倍率，并回退未确认的显示设置。试玩时靠近中央敌人等待生命归零即可验收。

首期六段实现、自动化验证与 Windows 构建已完成，实体键鼠验收待用户反馈。打开 `Assets/_Game/Scenes/CombatSandbox.unity` 并进入 Play Mode，点击 Game 视图后使用 WASD 移动、按住 Left Ctrl 奔跑、移动鼠标旋转自由镜头。鼠标中键锁定／解锁；锁定时左右拨动鼠标切换目标，角色面向目标，仍可侧移、后退和奔跑。相机在约 3.5 米距离跟随玩家，并限制俯仰角。

左键按节奏打出斜风、逆月、横云、断岳，四刀合计 3 秒、42 点体力、66 点伤害、43 点架势伤害。未收刀时右键按下蓄力，提前松开执行普通突刺，蓄满 0.75 秒自动执行强化突刺。继续按住或松开都不会补发。攻击时停止自由移动，前摇可有限转向，前摇末段开始踏步，重力继续。灰盒表现与实机手感仍需人工验收。

**3A 生命、死亡与重置已完成**：四个角色默认各 100 点生命，致命命中后隐藏、关闭碰撞，玩家死亡取消操作，目标死亡退出锁定。从菜单重开会重载整场，恢复角色、位置、生命、药量、相机与计数。

**练习场敌人**　中央目标在玩家进入 2.80 米且无遮挡时出手，前摇末段最多跟步 0.36 米，左右仍为静态靶子。前摇开始后敌人方向固定，可用移动躲开。单击扣玩家 10 点生命，前摇/生效/后摇为 0.65/0.15/0.65 秒，收招后间隔 0.8 秒，均为待调初值。敌人不会追击，失焦会冻结攻击，死亡和菜单重开会取消攻击。

**3B2 玩家受击与短硬直已接入**：非致命受击时胶囊闪红约 0.15 秒，进入默认 0.3 秒硬直，取消攻击、蓄力、缓存和连段。硬直中停止水平运动和转向，重力继续；相机、锁定、敌人行动和菜单重开保持可用。期间按攻击键不会缓存，结束后须重新按下；重复受击刷新至 0.3 秒，不叠加时长且没有无敌帧。失焦保留硬直剩余时间，死亡、角色禁用和重置清除残留状态。敌人受到非致命伤害仍不硬直，尚无击退；玩家与锁定目标血条由 UI4 提供。

**3C1 地面方向闪避已接入**：按 Left Shift 发动；有 WASD 时沿相机相对方向，无方向时沿角色朝向后撤并保留面向，锁定时继续面向目标。初值为 3 米位移、0.3 秒移动、0.15 秒恢复，结束后冷却 0.35 秒，碰墙或目标会受阻。只在地面且不处于蓄力、硬直或冷却时接受；攻击中只在 4B 合法后摇窗口接受。长按不连发，非法按下不缓存；合法闪避和攻击同帧时闪避优先。闪避中攻击丢弃，窗口外受击仍扣血并打断，失焦暂停，死亡或禁用取消，重开后恢复。当前使用基础闪避姿态，尚未制作翻滚动作；真实手感待人工验收。

4B 已执行 `UnityARPG > Combat > Install Dodge Cancel 4B`。在六个玩家 AttackDefinition 资产中调整 Dodge Cancel Enabled 和 Dodge Cancel Recovery Start（0 为整个后摇、0.5 为后半段、1 为空窗口）；重复安装不会恢复这些数值。成功取消清空旧攻击缓存和武器姿态，已结算伤害保留。窗口前最多 0.12 秒可缓存一次新按下，持续按住不刷新；空中或冷却中按 Shift 不会提前终止攻击。前摇、生效和蓄力期间不能闪避取消。

4C 已执行 `UnityARPG > Combat > Install Dodge Continuation 4C`，在场景 Player 的 PlayerAttackController 中调整 Dodge Continuation Window，默认 1 秒，设为 0 关闭额外保留。轻击 1/2/3 在合法后摇取消，或自然收招后原 0.35 秒期限内成功闪避，均可保留下一段；空挥有效。期限包含闪避移动和恢复，结束后约剩半秒，需重新点击攻击才续接；再次闪避不续期，过期回首段。下一轻击实际开始后才有新机会，第四击和重击不保留下一轻段，蓄力开始清连段。被打断、死亡、失焦、输入/攻击禁用、闪避关联控制失效及重开清除；碰墙和锁定目标失效不直接清除。数值尚待人工调节。

当前新增 **3C2 闪避无敌窗口**：闪避开始后默认 0.05～0.25 秒免伤，包含开始、不包含结束，起步及收尾仍可受击。免伤期间不扣血、不增加命中计数，不闪红或进入硬直，也不关闭碰撞体。若敌人的生效段持续到窗口结束且仍接触玩家，可以重新判定并扣血一次；整段被窗口覆盖则落空。无敌不会延长闪避或冷却，取消/禁用/重置后不残留；参数是待人工调节的初值。

轻重攻击共用一个 0.20 秒缓存槽，接近收招时点击可衔接，最新合法输入替换旧输入；同帧左右键同时按下时重击优先。重击会结束原轻击连段，再接轻击从第一段开始。第四轻击不缓存新一轮轻击，但可以接重击；前三刀收招后仍有 0.35 秒续段时间。空挥也能衔接，过早输入会失效。

后摇期间的重击缓存以按下时刻计时，松开不刷新期限。完整收招消费缓存时，若已松开则执行普通突刺，若仍按住则从零开始蓄力；后摇时间不计入蓄力。过早按住导致请求过期时，必须松开再按下，不能靠一直按住延迟出招。蓄力中左键忽略且不缓存，蓄力阶段不能闪避取消；出招后可按原规则衔接轻重攻击，或在 4B 后摇窗口闪避。

从 C6b 起，失焦时保留敌我动作阶段、已命中记录、连段、续势与派生机会，清空待执行请求，取消未完成的蓄力并放下格挡。切回窗口后先松开原先按住的鼠标左键、Enter 或 Esc，再点“继续”或按 Esc。按住的战斗键需松开后重新按下。

联合测试确认当前同帧顺序：先结算玩家攻击；若敌人被杀死，其待生效攻击取消，否则双方可同帧命中，随后玩家进入硬直或死亡。这是当前执行顺序，不是同时提交双方伤害。普通和强化突刺在生效前被打断不会补判伤害；连续受击后的反击、退开、失焦恢复及多次 R 重载已通过自动化验证。本段没有调整玩法参数。

UI7 历史开发版见 [UnityARPG.exe](Builds/Windows/UnityARPG-20261117-160233-285/UnityARPG.exe)。**UI7 构建及独立运行通过**：Windows x86-64／Mono，GUID `7d757d93bebd42d48c708d8fcf595894`，0 错误、1 条未关联 Unity 云项目 ID 的构建警告。[构建报告](Docs/Evidence/Menu-UI7-Build-2026-11-18.json)、boot.config 与两次 PlayerRun 的 GUID 一致。普通试玩直接打开 EXE，不加诊断参数，从主菜单开始练习；分发须复制整个同级目录，包括 UnityARPG_Data、UnityPlayer.dll 和 MonoBleedingEdge。历史 UI6、4E1 与失败复测包全部保留。

历史 [3D2 阶段 3 开发版](Builds/Windows/UnityARPG-20261109-203808-871/UnityARPG.exe) 已完成构建与独立程序自动化运行：包含基础攻击、生命、死亡/R 重置、中央敌人攻击、受击硬直、方向闪避及无敌窗口，不含 4B/4C。该旧 Player 在 1920×1080、D3D11 下正常退出，184 条流程检查通过；实体键鼠与操作系统焦点仍待人工验收。

3D2 当时实际攻防采样平均约 29.99／59.95／119.74 FPS，三组均免伤敌人首击、反击扣敌人 10、后撤 3 米并保持玩家满血。连续十次真实敌人命中致死、靶子被实际强化攻击击杀、六次 R 重载和模拟焦点恢复均通过；[受击画面](Docs/Evidence/CombatLoop-3D2-Run-2026-11-10/PlayerHit.png)、[重置画面](Docs/Evidence/CombatLoop-3D2-Run-2026-11-10/RestoredEncounter.png) 来自该次实际相机渲染。短时自动化和真实图形输出不能代替人工手感或长期性能。旧 [3D1 构建](Builds/Windows/UnityARPG-20261109-183649-733/UnityARPG.exe) 保留；这些运行数据只对应 3D2 GUID `ac29f171514b4adc991ab8fadfd77f3e`，不适用于 4E1。

历史 [2D 基础攻击开发版](Builds/Windows/UnityARPG-20261107-183101-342/UnityARPG.exe) 保留，仅含移动、相机、锁定和轻重/蓄力攻击，不含阶段 3；以下独立运行数据仅属于该旧版本。

2D EXE 已在 1920×1080、D3D11 下实际运行，通过模拟键鼠检查。三种帧率请求下，三轻击加普通与强化重击均为 5 次命中、98 点；最终攻击采样实际平均约 29.99／59.98／119.93 FPS，蓄力自动出招约 0.767／0.750／0.751 秒，移动等效匀速位移差小于 5%。截图在计时结束后采集；这是旧版的本机短时开发版验证，不是新 3D1 包或实体键鼠试玩的结论。[真实突刺图](Docs/Evidence/BasicCombat-2D-Run-Final-2026-11-08/ChargedThrust.png)、原始数据与未验证项见 [测试记录](Docs/TestRecords.md)。2026-10-30 首期 EXE 仍保留，仅作历史版本。

第 4 段分为 4A 基础跟随和视角、4B 避障与恢复平滑。4B 已启用地面和围墙避障：遇障立即收缩，离开后平滑回到正常距离；实体键鼠手感仍待人工验收。玩家和三个占位目标不参与相机避障，目标显示模型近距离穿镜尚未处理。

失焦后角色停止水平移动、解除锁定并释放光标；返回 Game 视图并手动继续后恢复控制，菜单点击不会触发攻击。Esc 控制暂停菜单，Q/E 预留，Shift 已接入地面闪避。Tab 不锁定。编辑器自身的快捷键和光标释放行为由 Unity 控制。

按键修改入口为 `Assets/_Game/Input/PlayerControls.inputactions`；速度、加减速、转向与重力在 Player 的 PlayerMotor Inspector 中调整。无需重新执行安装工具来调整这些参数。

鼠标灵敏度与俯仰范围在 PlayerCameraRig 的 PlayerCameraController 中调整；距离和跟随阻尼在 FreeCamera 的 CinemachineThirdPersonFollow 中调整。安装入口为 `UnityARPG > Camera > Install Free Camera 4A`，已有相机配置只校验、不重写参数。

避障参数位于同一 ThirdPersonFollow 的 Avoid Obstacles：半径 0.25 米、进入障碍阻尼 0、离开障碍阻尼 0.5。地面和四面围墙使用 CameraObstacle 层；以后新增需要避障的实体应分配该层。安装入口 `UnityARPG > Camera > Install Camera Obstacles 4B` 已运行，无需重复安装；再次运行只验证已有配置，不恢复默认值。

锁定参数在场景 Player 的 TargetLockController 中调整：获取／切换距离 15 米、保持距离 20 米、横向累计 80 像素、冷却 0.25 秒。停止输入、换向及触发会清空累计，冷却期间不积压；没有对应方向候选时保持当前目标。短暂遮挡不会自动换目标，失效或超距会解锁。锁定镜头平滑时间和俯仰偏移在 PlayerCameraRig 中调整；解锁保留当前角度。当前没有锁定标记 UI，可通过镜头与角色朝向检查目标。

安装入口 `UnityARPG > Combat > Install Target Lock` 已运行，给场景玩家添加锁定组件、给三个目标添加 LockableTarget 并连接 AimPoint；重复运行只验证。原 Player.prefab 未添加锁定组件，场景中的新增组件是实例覆盖。

四段太刀安装入口 `UnityARPG > Combat > Install Four Katana Strikes C5a` 已运行，重复执行只验证。参数资产 `Assets/_Game/Data/Combat/LightAttack1.asset` 至 `LightAttack4.asset` 控制默认时长、伤害与判定盒。日常调参优先修改 JSON，缓存有效期在场景 Player 的 PlayerAttackController 中调整。

普通重击安装入口 `UnityARPG > Combat > Install Normal Heavy Attack 2C1` 已运行，重复执行只验证。参数在 `Assets/_Game/Data/Combat/HeavyAttack.asset`：前摇 0.32 秒、生效 0.14 秒、后摇 0.46 秒、伤害 22。突刺仅移动武器显示，角色不前冲；收招或中断时武器位置复原。

蓄力安装入口 `UnityARPG > Combat > Install Charged Heavy Attack 2C2` 已运行，重复执行只验证。蓄满时间在场景 Player 的 PlayerAttackController 中调整；强化参数在 `Assets/_Game/Data/Combat/ChargedHeavyAttack.asset`：出招后前摇 0.24 秒、生效 0.18 秒、后摇 0.58 秒、伤害 36。没有部分蓄力伤害倍率，也没有蓄力进度 UI；武器回拉表现蓄力，蓄满自动进入突刺前摇。

PlayerAttackController 统一管理轻重与蓄力规则，独立 ComboContext 维护轻击连段进度，Visual 上的 PlayerAttackPresentation 同步骨架表现与灰盒 Animator。DamageReceiver Inspector 显示命中次数和实际扣除生命的累计伤害；满血靶子完整四轻击为 4 次、66 点，轻击 1 → 普通重击 → 轻击 1 为 3 次、42 点，轻击 1 → 强化重击 → 轻击 1 为 3 次、56 点。过量伤害只计到剩余生命，死亡后不再接受伤害。ActorHealth Inspector 显示 Maximum 和运行时 Current；中央敌人架势单独计算。

生命安装入口 `UnityARPG > Combat > Install Health And Reset 3A` 已执行，重复执行仅校验、不恢复默认值。最大生命在玩家或靶子根对象的 ActorHealth 中调整；菜单重开会丢弃未保存的运行时场景改动。

敌人安装入口 `UnityARPG > Combat > Install Stationary Enemy Attack 3B1` 已执行，重复运行只验证。伤害、时长和判定盒在 `Assets/_Game/Data/Combat/EnemyAttack.asset`，侦测距离与收招后间隔在中央目标的 EnemyAttackController 中调整；Scene 视图选中它可查看攻击盒。玩家生命与命中计数暂在 Inspector 查看。

玩家受击入口 `UnityARPG > Combat > Install Player Hit Reaction 3B2` 已执行；硬直时长在场景 Player 的 PlayerHitReaction 中调整，闪色及持续时间在同对象的 TargetHitFeedback 中调整。该反馈类复用于玩家，保留原类名和靶子资源引用，无需重跑安装器调参。

闪避入口 `UnityARPG > Combat > Install Ground Dodge 3C1` 已执行；距离、移动时长、恢复时长和冷却在场景 Player 的 PlayerDodgeController 调整，已有组件时该入口只验证。未获得续势或将其关闭时仍沿用原 0.35 秒自然期限；4C 的合格闪避按上方规则一次性保留，后续计时不会因闪避暂停。

3C1 完整复测为 108 项通过，覆盖原回归与新增 11 项闪避测试；首次空中用例的传送准备问题及修正留在测试记录。30／60／120 FPS 对应模拟步长和一次 1 秒大步长的无碰撞后撤均测得 3 米，不等同于真实 FPS 或性能结论。场景已经接入，可直接在 Editor 试玩，无需重新安装。

无敌窗口入口 `UnityARPG > Combat > Install Dodge Invulnerability 3C2` 已执行，通过 Editor API 保存窗口字段并重载验证，重复运行保留现值。调整场景 Player/PlayerDodgeController 的 Invulnerability Start、Invulnerability End，单位为闪避开始后的秒数，窗口不得超出 Move Duration；两值相等可关闭窗口。无需重新运行安装器来调参。

3C2 首轮完整 Play Mode **116/116 通过**，新增 8 项覆盖免伤边界、计数/闪色/硬直隔离、真实敌人持续判定、取消和重置，以及不同模拟步长。

**3C3 的历史攻防联合验证为 122/122 首轮通过**：六组连续操作覆盖锁定闪避后反击和后撤、闪避中切换/销毁目标、真实受击后重新闪避、交战失焦及混合按键捕获、无敌/恢复期连续 R 重置，以及窗口结束后的真实致命命中。3D2 补足该版本的独立图形运行；4B/4C 扩展至 143 项，4D 再增八组连续交战测试，完整 151 项通过，不把旧程序运行数据当作续势验证。

4D 的 1/30、1/60、1/120 秒模拟步长均完成轻击 1→取消闪避→2→取消闪避→3→取消后撤；玩家保持 100 血，敌人受击三次、累计扣 40，最后后撤 3 米。日志是 Editor 模拟输入结果，不是真实 FPS 或人工手感；4E1 已完成 Windows 构建，独立运行仍待 4E2。

场景入口：菜单 `UnityARPG > Graybox > Create CombatSandbox` 仅在资产不存在时创建，已有场景会跳过创建并验证。`Validate CombatSandbox` 从磁盘加载并检查场景，首次保存实际 URP 渲染图到 `Docs/Evidence/CombatSandbox-Stage2.png`，已有图片不会覆盖。验证器针对第 2 段基线；未来调整结构后需同步更新检查，不应用旧检查恢复用户场景。

图形界面验收步骤见 [测试记录](Docs/TestRecords.md)。当前菜单版以 MainMenu 为首场景。历史 4E1 灰盒包以 CombatSandbox 为入口，菜单为 `UnityARPG > Build > Build Continuation Windows64`，批处理入口为 `UnityARPG.Editor.FirstDeliveryBuild.BuildContinuationWindows`。构建前只读校验后摇取消、续势及原完整战斗配置，不执行安装器；固定 Mono／Windows64 开发版，输出到新的 UTC 时间戳目录。报告保存为 `Logs/Continuation-4E1-BuildResult.json`，validationScope 为 Continuation。旧 First Delivery、Basic Combat 和 Combat Loop 菜单保留，均构建执行时的工程内容，不会还原历史版本。未发布到外部平台。

历史 3D2 验证重建入口为 `UnityARPG.Editor.FirstDeliveryBuild.BuildCombatLoopValidationWindows`，报告名为 CombatLoop-3D2。现有 `-unityarpg-validate-encounter -validationOutput <新的证据目录>` 会自动操作、菜单重开、截图、写 JSON 并退出，验证范围仍是阶段 3；4E2 需补足取消与续势后再核对运行版本。普通试玩不要加该参数。诊断使用模拟输入及焦点回调，不能当作实体键鼠验收。

第 3 段安装入口为 `UnityARPG > Player > Install Input and Movement`，通过编辑器 API 给现有预制体补充组件和缺失引用，保留已有参数和绑定。自动化测试位于 `Assets/_Game/Tests/PlayMode`，在 Test Runner 的 PlayMode 页运行 PlayerLocomotionTests。

## 协作与版本管理

开始开发前阅读 [AGENTS.md](AGENTS.md)。六段任务逐段验收，不自动继续下一段或创建 Git 提交。提交资源时须包含 `.meta`、Packages 和 ProjectSettings；Library、Logs 等本机生成内容不纳入版本控制。

输入约定和开发路线见 [项目概览](Docs/ProjectOverview.md)。
