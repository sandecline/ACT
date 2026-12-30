# 资源来源与使用记录

## 2026-11-16：UI1 主菜单

| 内容 | 来源与作者 | 使用方式与位置 | 授权/分发边界与修改 |
|---|---|---|---|
| 中文正文字体 | 运行机器 Windows 已安装的 Microsoft YaHei，备选 Microsoft YaHei UI / SimHei | MainMenuController 使用 Font.GetOSInstalledFontNames 与 CreateDynamicFontFromOSFont 运行时加载；本机字体目录 `C:\Windows\Fonts` | 没有复制、修改或打包字体文件，没有取得或主张额外再分发授权；其他机器需安装可用字体，正式内嵌字体另行核对来源和许可 |
| 中文标题字体 | 运行机器 Windows 已安装的 SimSun，备选 Microsoft YaHei | 同上，应用于主菜单与操作说明标题 | 同上；不把系统字体列为项目原创资源 |
| 菜单背景、按钮与刀刃轮廓 | 本项目 UI1 代码生成；AI 辅助实现 | MainMenuSetup 通过 uGUI Image/RectTransform 创建并存入 MainMenu 场景 | 未使用第三方图片或生成图片冒充实拍；后续可替换表现，保留交互逻辑 |
| 主菜单、操作说明证据图 | 本工程 Editor Play Mode 实际 URP 相机渲染 | `Evidence/MainMenu-UI1-Editor-2026-11-16` | 离屏 PNG，不是独立 Windows Player 或实体键鼠运行的证据 |

本段没有新增字体资产、第三方美术包或 UI 插件。现有 uGUI 与 Input System 依赖及版本保持。字体在目标机器是否可用需要验证，缺字或加载失败不能记为跨机器适配通过。

## 2026-11-17：UI2 暂停与 UI3 设置

暂停面板、设置滑条、按钮、确认遮罩均由 PauseMenuSetup / SettingsMenuSetup 通过 uGUI Editor API 创建，属于项目代码生成界面（AI 辅助实现），没有新增图片、字体文件或第三方插件。原字体加载逻辑收敛到 MenuResources，来源和分发边界与 UI1 相同。

当前界面证据保存在 `Evidence/Settings-UI3-Editor-2026-11-17`，来自 Editor Play Mode 的真实相机离屏渲染。UI2 目录中的暂停图也在 UI3 首轮回归时刷新过，含新增设置入口，不作为 UI2 单独版本的截图；各轮行为结果以相应 XML 为准。图像不是 Windows Player、实体键鼠或性能证据。

## 2026-11-17：UI4 基础战斗 HUD

HUD 面板、条形填充和四角锁定标记由 CombatHudSetup 通过 uGUI 矩形创建，属于项目代码生成界面（AI 辅助实现）；未新增第三方素材、字体文件或插件。正文沿用本机 Microsoft YaHei 等已安装字体，由 HUD 持有动态字体并在卸载时释放，分发边界与 UI1 相同。

`Evidence/CombatHUD-UI4-Editor-2026-11-17` 中生命/锁定、蓄力和续势图来自真实 Editor Play Mode 离屏渲染。截图工具临时调整相机目标、Canvas 像素密度并刷新标记投影，完成后恢复；未合成、补画或生成模拟证据。全量回归也会重新生成旧菜单测试固定路径下的界面 PNG，相关目录用于界面流程证据，不作为冻结的版本快照；历史 XML 和构建产物保留。

## 2026-11-17：UI5 死亡界面

死亡页的遮罩、面板、细线和按钮由 DeathMenuSetup 使用已有 uGUI 工具创建，属于项目代码生成界面（AI 辅助实现）；未新增第三方美术、字体文件或插件。标题和正文共用既有 MenuResources 系统字体加载，来源/分发边界同 UI1。

`Evidence/DeathMenu-UI5-Editor-2026-11-17/DeathMenu.png` 来自真实敌人致死后的 Editor Play Mode 相机离屏渲染，未合成 UI 或补画。画面中玩家 Visual 已按生命系统隐藏，背景是实际灰盒场景。它不代表独立 Windows Player、实体输入或性能证据。

## 2026-11-17：UI6 多尺寸验证证据

未新增美术、字体文件或第三方插件。`Evidence/Menu-UI6-Editor-2026-11-17/Layout` 下 27 张 PNG 来自当前场景在 720p、1080p、1440p 的真实 Editor Play Mode 离屏渲染；包含九种菜单/HUD 状态，没有合成、补画或生成模拟界面。布局测试通过统一伤害接口触发死亡页，其他历史测试仍保留真实敌人致死验证。截图只证明该次 Editor 条件，不代表独立 Player 或人工操作。

自 UI6 起，既有菜单/HUD/死亡测试也写入本次根目录，默认按时间另建目录，不再刷新旧阶段 PNG；UI4/UI5 关于固定路径刷新行为的描述是当时的历史记录。本次所有既有 Evidence 文件哈希保持不变。UI 继续使用机器已安装字体，跨机器字体可用性与分发限制同 UI1。

## 2026-11-18：UI7 独立 Player 图形证据

`Evidence/Menu-UI7-Player-Final-2026-11-18` 的 14 张图和 `Menu-UI7-Restart-2026-11-18` 的 1 张图来自最终 Windows Player 的实际相机离屏读回，GUID 与各自 PlayerRun、构建报告一致，没有生成或合成画面。主流程死亡页来自真实敌人致死；续势专门检查部分临时隔离敌人，实际受击中断另行验证。

本轮未新增美术、字体或插件。图片是批处理图形运行与模拟输入的证据，不是实体键鼠录像；系统字体和分发边界沿用 UI1。

## 2026-12-01：G3a 程序合成菜单提示音

| 内容 | 来源与实现 | 位置与格式 | 使用及边界 |
|---|---|---|---|
| 确认提示 | 本项目 MenuAudioSetup.CreateTone；AI 辅助编写生成代码，660→880 Hz 的连续频率变化、二次谐波、4 ms 淡入与平方衰减 | `Assets/_Game/Audio/MenuConfirm.wav`，PCM16 / 48 kHz / 单声道，4320 样本、90 ms | 有效按钮响应；不表示保存或加载必然成功 |
| 返回提示 | 同一生成器，440→330 Hz；相同包络与谐波结构 | `Assets/_Game/Audio/MenuBack.wav`，PCM16 / 48 kHz / 单声道，4800 样本、100 ms | 返回类按钮和实际执行返回的 Esc |

来源代码为 `Assets/_Game/Editor/MenuAudioSetup.cs`，没有使用外部录音、采样库或第三方音频素材。WAV 由 Editor 安装步骤创建并通过 AssetDatabase 导入；已有文件不覆盖。AudioClip 引用可以在菜单根 MenuAudioFeedback 中替换，第三方替换素材需另行核对来源与授权。

两段音频为基础合成素材，不是实际扬声器录音或运行证据。主菜单与暂停菜单的 MenuAudio 子对象 AudioSource 初值为 0.5；人工可听性、音色与舒适度仍待试玩反馈。

## 主角骨架与太刀动作候选

2026-12-28 核对作者公开页面。其中 Oedo TIME! 试用武士已由用户提供并导入，见[实际记录](#试用武士的导入与恢复)。其余候选尚未导入。C5e 的三段刀路由 [IaiSetup](../Assets/_Game/Editor/IaiSetup.cs) 创建，沿用现有灰盒太刀。最终选定后需另记实际版本、随包条款、位置、修改与署名。

| 用途 | 作者与资源 | 已核对的内容和限制 |
|---|---|---|
| 优先试验握刀、出鞘和手部挂点 | Oedo TIME! 的 [Low-Poly Samurai Trial Pack](https://oedo-time.itch.io/free-3d-model-low-poly-samurai-trial-pack-with-run-animation)，另有 [BOOTH 免费版](https://booth.pm/ja/items/8915891) | v1.1.1 约 2.1 MB，56 骨含刀鞘，提供 Humanoid、Unity 6 URP、FBX、原地跑和拔刀。允许修改和用于游戏，不得单独再分发模型，署名可选。作者测试 Unity 6.6。三头身、宽袖，跑步隐藏刀鞘，搭配外部动作时作者建议用无刀版本。没有完整居合或全套太刀招式 |
| 常规人体比例与易交付的基础骨架 | Quaternius 的 [Universal Base Characters](https://quaternius.itch.io/universal-base-characters) 与 [Universal Animation Library](https://quaternius.itch.io/universal-animation-library) | 选 Standard 包。CC0，提供常规比例 Humanoid 角色和可重定向的基础动作。仍需服装、手指握柄、太刀刀鞘和专用刀路 |
| 备选武士造型 | Abderrahim-brs 的 [Low Poly Samurai](https://abderrahim-brs.itch.io/low-poly-samurai-rigged-fbx-character) | FBX 已绑定，刀鞘独立。限非商用，须署名并附原链接。人体映射和手指配置待核对 |
| 一闪和拔刀斩的动作起点 | Cosindra 的 [Katana quick draw](https://cosindra.ai/motionsmith/motions/katana-quickdraw) 与[基础剑术](https://cosindra.ai/motionsmith/free-animations/swords-melee-weapons) | 免费账户可取快速拔刀的 Take 1，页面标为原地版。带左胯拔刀、跨步横斩。使用 Manny 骨架，需检查重定向、手指与根节点曲线。按[资源库许可第 6.2 节](https://cosindra.ai/terms)，可修改并集成到成品，禁止把原始或修改后的素材作为独立文件或放入公开仓库。作者声明使用 AI 辅助制作，毕设使用前确认学校要求 |
| 普通攻击与刀鞘动作补充 | KinemIQ 的 [Sword heavy slash D](https://kinemiq.app/animations/sword-heavy-slash-d/) 与 Arch ISO 的 [Katana Low Poly](https://archiso64.itch.io/katana-low-poly) | 前者为 CC0 剑击，有根位移，需处理。后者提供武器拔刀和收刀，须署名，允许整合修改，未确认含人体动画 |
| 仅作候选，授权待核对 | BowlRoll 的 [拔刀与纳刀](https://bowlroll.net/file/21205)、[抛物居合](https://bowlroll.net/file/283125)，あっとまーく人形館的 [BOOTH 居合十字斩](https://booth.pm/ja/items/2105390) | 第一项为 t0r0 的 PMX / VMD，不能直接当作已验证的 Humanoid 动作。第二项场景为斩击抛起的物体。两个公开页面都未核实改编、转格式与游戏分发许可。BOOTH 免费十字斩是 Unity AnimationClip，条款 PDF 需登录，武器和人模另配 |

**建议先验证一条完整动作。** 在隔离场景中保持 Player 根节点、碰撞、镜头与战斗时钟不变，先验证站姿、左手扶鞘、右手出刀、命中、收刀、受击中断。手部对位通过后再适配断月第二刀与无痕收刀。对需要提交完整源工程的场合优先选 CC0 基础角色与自行制作的专用动作，限制源文件再分发的素材单独管理。

## 试用武士的导入与恢复

2026-12-28 收到用户提供的 Oedo TIME!《Low-Poly Samurai Trial Pack》v1.1.1。[作者主页](https://oedo-time.itch.io/free-3d-model-low-poly-samurai-trial-pack-with-run-animation)与 [BOOTH](https://booth.pm/ja/items/8915891)均可核对版本。原包 `LowPolySamuraiTrialPack_v1.1.1.zip` 的 SHA-256 为 `2fddb4e83ddfb0a72068f852be4d59cde4ec7ab021b312e87a1eaf1e198f2909`。

随包 `TERMS OF USE.txt` 允许用于游戏及修改网格、贴图、骨架。禁止再分发、转售或公开提供模型数据下载，含修改版。署名可选，项目记录作者 Oedo TIME!。原包、暂存文件、`Assets/Oedo TIME!/SamuraiFreeModel/` 及其元数据均排除在 Git 之外。交付源工程时保留恢复步骤，勿将原始资源随源码公开。

1. 原 ZIP 放在 `UserSettings/G4a/`。在工程根目录运行 `python -X utf8 Tools/Prepare-SamuraiTrial.py`，仅取原 Unity 包的角色、材质、贴图、相关预制体、动画和说明，跳过演示场景。保留原始 .meta。
2. 从 Unity 菜单运行 `UnityARPG > Character > Install And Validate Samurai Trial G4a`。首次检查暂存摘要和 GUID 后导入，已有目录只验证。版本不符时先核实文件，工具不会覆盖现有资源。
3. 用 `Validate Samurai Trial G4a` 复核，PlayMode 筛选 `SamuraiRigTests` 实播。未导入时两个试用包用例明确标为跳过，不能记为已通过。

Unity 6000.3.24f1 导入 11 个文件和 18 个原始 .meta，复核均与原包一致。G4a 完成独立验证，G4b 起作为可替换的练习场角色。角色共用一个 URP Lit 材质，颜色图结合调色板和局部纹理，法线与颜色图均为 1024×1024。保留造型时应按该模型的 UV 布局重绘或另做材质变体。换常规身材时优先重定向人体动画，重新校准手、刀和腰鞘。

## 练习场武士与太刀

2026-12-29，G4b–G4d 在练习场引用上节 Oedo TIME! v1.1.1 的 `SamuraiFreeModel_Katana.prefab`、原始蒙皮、材质和拔刀姿态。运行中停用原武器配件，未改写原包。独立刀、鞘的网格和四种 URP Lit 材质由工程内 [KatanaRigSetup](../Assets/_Game/Editor/KatanaRigSetup.cs) 生成，保存在 [KatanaPractice.asset](../Assets/_Game/Resources/KatanaPractice.asset)。走跑、踏步斩、纳刀、拔刀斩和一闪采用项目内程序姿态，未引入其他资源包。

恢复 G4a 后在 Unity 运行 `UnityARPG > Character > Install Practice Katana G4b`，已有配置只检查引用。运行 PlayMode 的 `GripsFollow` 和 `RigMotion` 测试检查挂点和练习场。缺少试用预制体时练习场回到灰盒，相关测试会跳过。正式交付前复核原包条款，并将源资源与可运行包分开管理。

## C6a 药瓶

2026-12-29，手持 [HealingFlask.asset](../Assets/_Game/Resources/HealingFlask.asset) 由 [KatanaRigSetup](../Assets/_Game/Editor/KatanaRigSetup.cs) 生成。瓶身、瓶口、箍环沿用 G4b 的项目材质。HUD 小瓶由 UI 图元组成。抬手姿态使用原试用武士及工程内关节求解，未新增外部模型、贴图或动画。

## 首领骨架与双手大剑动作候选

2026-12-29，用户已将两个原始 ZIP 放入本机 `UserSettings/BossRig/`。G4e 采用前两项，供“蚀刃将军”验证双手大剑、首领攻防与后续双人对位。保留其他候选的筛选记录。

### 优先验证的免费组合

| 用途 | 来源与选择 | 适用性与限制 |
|---|---|---|
| 骨架与带蒙皮角色 | Kay Lousberg 的 [KayKit Adventurers](https://kaylousberg.itch.io/kaykit-adventurers)，[Free 2.0，12 MB](https://kaylousberg.itch.io/kaykit-adventurers/purchase) | 选 Knight。作者提供 FBX 和 glTF，角色用渐变图集。按 [PlayCanvas 的文件示例](https://developer.playcanvas.com/tutorials/importing-first-model-and-animation/)，免费版骑士使用 Rig_Medium，身体和头盔有独立网格，便于先试造型 |
| 同套骨架动作 | Kay Lousberg 的 [KayKit Character Animations](https://kaylousberg.itch.io/kaykit-character-animations)，[Free 1.1，14 MB](https://kaylousberg.itch.io/kaykit-character-animations/purchase) | 优先选 Rig_Medium 的近战、通用和移动组。双手剑动作比仅含基础移动的角色包更适合本项目。没有核实到完整的崩肩、双人抓摔或处决动作 |
| Unity 导入备选 | Kay Lousberg 的 [KayKit Free Sample Pack](https://assetstore.unity.com/packages/3d/environments/kaykit-free-sample-pack-for-unity-290681) | [作者答复](https://kaylousberg.itch.io/kaykit-character-animations/devlog/1139588/character-animations-update-11)说明可复用样例的 Rig_Medium_Avatar。该商店页标为标准 Unity Asset Store EULA，与前两项 itch.io 下载的授权分开记录 |
| 和风外观备选 | 07_MYsT_00 的 [Lowpoly_samurai_rigged](https://sketchfab.com/3d-models/lowpoly-samurai-rigged-1c4ccd5c4ba0490f8c126977a77d7eee) | 页面标示约 5800 三角面、已绑定、CC Attribution。使用前复核原包与具体许可，记录作者、链接、许可和修改。骨骼映射、手臂活动范围、动画重定向与武器拆分待验 |
| 已排除的主骨架 | [Samurai Commander](https://3dassets.dev/assets/legendary-warriors-kit-samurai-commander-c5b5aa5e) | 资源说明标注没有蒙皮，腿脚固定，仅有节点动画，无法直接承担本项目的步法与跳劈 |

两份包内许可均为 [CC0](https://creativecommons.org/publicdomain/zero/1.0/)。模型、贴图和原动作由 Kay Lousberg 创作。仅将以下文件复制到 [Art/KayKit](../Assets/_Game/Art/KayKit/)，保留 FBX 和 PNG 的原始内容，给两份同名许可加来源前缀。完整 ZIP 未放入 Assets。

- `KayKit_Adventurers_2.0_FREE.zip` 的 SHA-256 为 `abe48f4763fba0896bab486ee9e6d08ca6b5b3884b9601f235c8847ae94dc479`。采用 Knight.fbx、sword_2handed.fbx、knight_texture.png 和 [Adventurers-License.txt](../Assets/_Game/Art/KayKit/Adventurers-License.txt)。
- `KayKit_Character_Animations_1.1.zip` 的 SHA-256 为 `65882f31f905ad2e953819648a59287cdeab8f623908d5ef701971d3758be20f`。采用 Rig_Medium 的 General、MovementBasic、MovementAdvanced、CombatMelee 四个 FBX 和 [Animations-License.txt](../Assets/_Game/Art/KayKit/Animations-License.txt)。
- [BossRigSetup](../Assets/_Game/Editor/BossRigSetup.cs) 创建 [BossPractice.asset](../Assets/_Game/Resources/BossPractice.asset)。角色与大剑分别使用 URP Lit 子材质，共用原图集。游戏内另行实现分段采样、姿态过渡、握点校正与灰盒开关。

### 招式适配与替换边界

下表根据[作者的动作分类](https://www.kaylousberg.com/game-assets/character-animations)和[第三方整理的 1.1 版 GLB 片段清单](https://tangled.org/tunaxor.me/Kimo/blob/6f71ec4401431792d1ff900247cd86153bd0a876/Content/KayKit_Character_Animations_1_1/Animations.md)拟定。FBX 中的名称、方向、双手握点和实际效果以导入检查为准。以 [EnemyAttack.json](../Assets/StreamingAssets/Config/EnemyAttack.json) 的前摇、生效与收招驱动动画，保留当前伤害、锁向、命中去重和移动逻辑。

| 现有动作 | 可试片段 | 需补的工作 |
|---|---|---|
| 横断、回锋、反击 | 双手横斩 Slice | 横断先试原动作。回锋和反击需另调反向起势、低位反撩与衔接 |
| 裂地、沉锋 | 双手劈砍 Chop | 分别配合 0.56 秒和 1.05 秒前摇，沉锋补后仰与停剑，保留下劈发力速度 |
| 贯阵、回天 | 双手突刺 Stab、旋斩 Spin | 校正剑尖方向、脚步和旋转，避免根运动叠加 |
| 格挡、受力、后撤 | 格挡、挡击反应、倒走 | 核对近身镜头遮挡、举剑角度与 0.9 米退步 |
| 崩肩、坠山 | 崩肩单独编排，坠山试跳起、双手下劈、落地的组合 | 保留 BossMotor 的实际升降和碰撞。清单内的跳斩为单手版本，不能视为现成的双手跳劈 |
| 破势、处决、投技 | 受击与倒地只作过渡候选 | 双人对位、抓握、落地、受击中断和复位需单独制作与验证 |

**G4e 实际接入。** 采用 Rig_Medium 原生路径和 Generic 片段。横断与回锋反向使用双手 Slice，反击沿用回锋。回天截取 Spinning 的一圈。裂地、沉锋和坠山使用 Chop，崩肩暂借 Block_Attack，破势暂借 Hit_A。未验证 Humanoid 跨骨架重定向。后续仍需近景复核肩甲穿插、步法、剑刃方向和实际判定的吻合程度。

同一网格可复制材质和图集修改暗铁、旧金边、赤色裂纹。面具、角盔、肩甲和大剑需要独立网格，先尝试挂在现有骨骼上。整套新身体要重新蒙皮到原骨架，或使用新身体自己的有效 [Unity Humanoid Avatar](https://docs.unity3d.com/6000.3/Documentation/Manual/Retargeting.html) 重定向动作。换模型后须复核双手握剑和武器长度，不能假定不同模型共用 UV 或骨骼。

## 战斗反馈与太刀动作

2026-12-30，项目内 [CombatSounds](../Assets/_Game/Scripts/Combat/CombatSounds.cs) 按固定种子噪声和衰减振荡合成 8 种短音效，24 kHz 单声道，首次使用后缓存。火花用程序生成的线段和工程现有刀身材质显示。[太刀姿态](../Assets/_Game/Scripts/Player/KatanaCombatPoses.cs) 为项目内编写的关节与握点目标，作用于已有试用武士。未引入额外第三方录音、动作文件或插件。替换演员后仍需检查手臂长度、武器挂点与动作范围，原模型许可不变。

## C11e 死亡动作

2026-12-31，首领的 Death_A 来自已登记的 Kay Lousberg / KayKit 角色动画包 [Rig_Medium_General.fbx](../Assets/_Game/Art/KayKit/Rig_Medium_General.fbx)，沿用上文 CC0 许可。原文件未改动。使用 [BossRigSetup](../Assets/_Game/Editor/BossRigSetup.cs) 通过 Editor API 补入 [BossPractice](../Assets/_Game/Resources/BossPractice.asset) 的 collapse 引用，片段长 0.8 秒。原有 11 项引用保留。武士的后仰、失衡和倒地姿态以及大剑脱手轨迹由项目代码生成，沿用已有试用角色及武器。替换模型后需复核背部、头部离地间隙、摔击衔接和掉剑方向。
