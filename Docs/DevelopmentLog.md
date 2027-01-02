# 开发日志

## 2026-10-29：第 1 段工程初始化

- 使用本机 Unity 6000.3.24f1 和随附 URP 模板创建工程，编辑器将模板中的旧包声明解析到本版本基线，随后增加 Cinemachine 3.1.7。
- 主要文件：Packages/manifest.json、packages-lock.json、ProjectSettings、Assets/_Game/Editor/ProjectInitialization.cs、.gitignore、AGENTS.md、README.md 和 Docs 初始记录。
- 编辑器工具通过 API 设置产品名与根命名空间 UnityARPG、1920×1080 默认分辨率、Standalone Mono、Force Text、Visible Meta Files；New Input System 已由模板启用并核对。Windows64 作为批处理构建目标验证，未实际构建 Player。
- 工具验证四项包版本、默认 URP 资产和模板场景丢失脚本情况，不创建 CombatSandbox 或任何运行时玩法。
- 初次沙盒启动遭遇 Licensing Client IPC 超时，停止该进程后在获得工具批准的环境中重新连接，本机许可证解析成功。
- 验证工具首次编译出现 CS0104：两个 Unity 命名空间均提供 PackageInfo；改用明确类型别名后复测成功。
- 最终 Unity 批处理返回 0，模板场景加载成功，无 C# 编译错误。存在许可证访问令牌更新诊断，但许可证授权已解析且未阻止验证。详见 TestRecords.md。
- 初始化 main 分支，不创建提交，不修改全局 Git 设置。
- 待用户图形界面验收；第 2–6 段尚未开始。没有实际键鼠玩法测试、性能测量或 Windows Player 构建，不将这些项目记为通过。

## 2026-10-29：第 2 段灰盒场景

- 用户安排继续下一段；未提供第 1 段人工测试反馈，因此不补写人工验收通过结论。
- 新增 CombatSandboxBuilder、CombatSandboxValidation 编辑器工具，通过 Unity API 创建 CombatSandbox 场景、Player 预制体及五个 URP/Lit 材质。
- 场地 20×20 米、四面 2 米高围墙；玩家位于 (0,0,-5)，三个静止目标位于 (-4,0,3)、(0,0,5)、(4,0,3)。玩家只有一个 CharacterController，Visual 不带碰撞体，另设 CameraTarget。目标根对象承担碰撞，AimPoint 用于后续锁定。
- 新增固定观察相机、方向光和场景环境光。尚未实现输入、移动、相机控制、锁定或敌人行为。
- 两次 Unity 批处理均退出 0：首次创建后连续重新加载两次，检查引用、材质、预制体、唯一碰撞体及 8 项物理射线；重复执行跳过创建，88 个资产和配置文件的哈希保持不变。
- 创建前已有的 65 个资源与配置文件哈希均未变化。Unity 首次新建场景自动生成 ProjectSettings/SceneTemplateSettings.json，记录默认场景模板依赖实例化设置；未修改已有 ProjectSettings、Package 或 Build Settings。
- 使用实际 URP 相机渲染保存 1920×1080 图片 Docs/Evidence/CombatSandbox-Stage2.png，并检查可见布局。这是编辑器场景渲染证据，不是人工 Play Mode 测试或性能测试。
- 元数据缺失数 0；场景、预制体和截图可纳入 Git，未创建提交。许可证访问令牌更新诊断仍存在，但许可证解析、编译和场景验证正常。
- 本段完成后停止，等待用户查看场景，再安排第 3 段输入与移动。

## 2026-10-30：第 3 段输入与移动

- 用户安排继续第 3 段，未补写此前未反馈的人工验收结论。
- 新增 PlayerInputReader、PlayerMotor 和 UnityARPG.Runtime 程序集。输入通过独立动作实例提供帧快照，运动统一通过 CharacterController.Move 执行；实现相机相对移动、斜向限速、按住 Ctrl 奔跑、加减速、平滑转向、重力和碰撞。
- 新增 PlayerControls.inputactions，绑定中键锁定请求、Esc 菜单、Shift 闪避等预留动作；这些动作未接入后续行为。移除 EditorBuildSettings 中模板全局动作注册，模板输入文件保留原样。
- PlayerLocomotionSetup 通过编辑器 API 修改原 Player.prefab、CombatSandbox 场景的组件与引用，不重新创建场地。重复安装后对 110 个资源和配置文件比对 SHA-256，无变化。
- 首次 Play Mode 测试的模拟点击受后台焦点策略影响，6 项均在准备阶段失败；参照本机 Input System 测试实现，改为临时配置允许模拟输入并在结束时恢复。随后发现 Input System 会销毁 HideAndDontSave 默认设置对象，保护原对象后完成恢复；没有为测试修改正式输入规则。
- 最终 Play Mode 6 项通过、0 失败、0 跳过，Unity 退出码 0。覆盖速度、加减速、转向、相机方向投影、实际地面/围墙/目标碰撞、失焦/禁用清理、点击恢复和预留键无行为。保留最终 XML 作为证据。
- Unity 首次进入 Play Mode 将 PC_RPAsset 的内部资产版本从 12 自动更新为 13，并补充反射探针图集及 Shader 预筛选等当前版本字段。比对旧 SHA-256 确认原文件与本机模板相同；保留 Unity 的序列化输出以稳定后续导入。编辑器和包版本未变，用户配置未被其他工具覆盖。
- 本段已有文件变化限于 Player.prefab、CombatSandbox.unity、EditorBuildSettings.asset 和上述 PC_RPAsset.asset，以及相关文档。未创建 Git 提交。
- 尚未人工验证实体键鼠、操作手感和真实窗口切换；未做 30/60/120 实际帧率比较或 Windows 构建。相机仍固定，本段完成后停止，下一段为自由相机。

## 2026-10-30：第 4A 小段自由相机

- 根据用户额度考虑，将第 4 段拆为 4A 基础自由相机、4B 避障与镜头细调。本轮仅完成 4A。
- 新增 PlayerCameraController、FreeCameraSetup；运行时程序集引用既有 Cinemachine，未升级或新增 Package。原场景新增独立相机 Rig、CinemachineCamera 和 ThirdPersonFollow，为 Main Camera 添加 Brain；玩家移动参考改为 Rig，原玩家预制体不变。
- 通过独立世界朝向防止玩家转身带动镜头；输入后、角色运动前更新 yaw/pitch，角色运动后的 LateUpdate 手动求值 Brain。实现约 3.5 米跟随、鼠标转角和 -30～65 度俯仰限制。
- 新增 3 项相机测试，并将原有相机相对移动测试改为操纵新的 Rig 参考；原有移动、碰撞、焦点和预留键回归继续通过。最终 Play Mode 9 项通过、0 失败，进程退出码 0；报告保存到 Evidence。
- 编译与场景重载引用检查通过。未生成新截图，保留第 2 段历史证据。没有创建 Git 提交。
- 当前避障关闭，墙体/地面穿镜、近墙恢复和人工手感尚待 4B；本轮完成后停止。

## 2026-10-30：第 4B 小段相机避障

- 用户安排继续下一步，本轮完成 4B，不接入第 5 段锁定。此前人工验收没有反馈，仍标记待验证。
- 扩展 FreeCameraSetup，新增独立的 InstallObstaclesAndValidate 入口。通过 Editor API 在 TagManager 注册 CameraObstacle 层（索引 8），仅为地面和四面围墙分配该层；启用 ThirdPersonFollow 内置避障，半径 0.25 米、进入阻尼 0、恢复阻尼 0.5。玩家/目标保持原层，物理层碰撞矩阵、包版本和玩家预制体不变。
- 保留原 PlayerCameraController 更新顺序和跟随阻尼，没有新增相机位置修正脚本；避障在同一次 Brain 手动更新内求值。设置参数前检查已有层和避障配置，重复执行只验证，不重设参数。
- 新增 4 项 Play Mode 测试：背靠墙收缩与转离后的渐进恢复、墙角完整环绕、最低俯仰角地面避障、玩家/目标/Trigger 过滤；碰撞检查同时覆盖相机周围间距与近裁剪面四角。原 9 项回归继续通过。
- 首次安装、13 项 Play Mode 测试和重复安装均退出 0，测试 13 通过、0 失败、0 跳过。保存后重载引用和障碍层检查通过；重复安装前后 115 个资产/配置文件 SHA-256 一致。
- 已有资产/配置变更只涉及 FreeCameraSetup.cs、CombatSandbox.unity、TagManager.asset、PlayerLocomotionTests.cs 及测试程序集的 Cinemachine 引用；另更新现有文档并保存真实 XML 证据。未创建 Git 提交。
- 没有新截图、实体键鼠手感、实际 OS 焦点测试、性能测量或 Windows 构建。极贴墙可能进入玩家显示模型，未实现模型淡出；Default 层目标不参与相机避障。完成后停止，等待人工验收或下一段安排。

## 2026-10-30：第 5 段锁定与目标切换

- 用户安排继续第 5 段；实现中键锁定／解锁、横向鼠标切换、目标失效与超距释放。保留 Esc、Shift、攻击和法术的预留状态，不实现战斗或菜单。
- 新增 Combat/LockableTarget.cs、TargetLockController.cs。活动目标登记与输入行为分离；获取按 15 米、屏幕内、无遮挡、距屏幕中心最近筛选，并列按距离。切换按当前目标对应方向最近屏幕位置，不循环；80 像素累计、0.25 秒真实时间冷却，停止、换向、触发清空，冷却不积压。保持距离 20 米，遮挡不自动换目标，失焦解锁。
- PlayerMotor 在锁定时朝目标转向，仍独占角色运动；PlayerCameraController 在角色运动后平滑跟踪目标，解锁沿用当前镜头角度。沿用输入绑定和已有 Cinemachine 避障，没有新增物理按键判断或重复运动入口。
- 新增 TargetLockSetup，通过 Editor API 给场景玩家添加组件覆盖、给三个目标连接原 AimPoint，保存并重载验证；原 Player.prefab、Input Actions、Packages 与 ProjectSettings 均保持不变。
- 新增 PlayerLocomotionTests.LockOn.cs，使用 partial 复用现有输入/场景夹具。9 项锁定用例加原有 13 项回归；原预留键用例移除已实现的中键操作，其余预留键继续验证。
- 首轮 22 项中 21 通过、1 失败：切换冷却用例按模拟帧数等待，未保证真实时间冷却已结束。将该等待改为 WaitForSecondsRealtime 后完整复测，22 项通过、0 失败、0 跳过，Unity 退出 0；未改运行时冷却规则来迁就测试。
- 首次安装及重复安装退出 0；重复运行后 124 个资产/配置文件无新增、SHA-256 无变化。保存最终 XML 到 Evidence；更新架构、决策、测试记录、概览与 README，未创建 Git 提交。
- 仍需实体键鼠、快速切换观感、近距离构图与真实窗口焦点验收。无锁定标记 UI、无新截图、未构建 Windows 程序；第 5 段结束后停止，第 6 段另行安排。

## 2026-10-30：第 6 段综合验证与首期构建

- 新增 PlayerLocomotionTests.Delivery.cs，覆盖 30/60/120 模拟时间步长、快速锁定开关、瞄准点失效及预留键/焦点恢复。原有 22 项继续回归，最终 26 项通过、0 失败、0 跳过，Unity 退出 0。
- 新增 FirstDeliveryBuild：通过 Editor API 将 CombatSandbox 放在启用首位、模板 SampleScene 取消勾选，并调用 BuildPipeline 构建 Windows64 Mono 开发版。输出到新的时间戳目录，不覆盖旧产物。
- 构建成功，耗时 83.4078 秒，报告总大小 171410510 字节，错误 0、警告 1；警告为 Unity 云服务未关联项目，本次没有启用在线服务。EXE PE 架构为 0x8664，包含 MonoBleedingEdge，不含 UnityARPG.PlayModeTests.dll。
- 新增仅显式参数启用的 FirstDeliveryValidation。实际运行生成的 EXE，使用 Direct3D11、1920×1080 图形设备、临时模拟键鼠和焦点回调；测量 30/60/120 FPS 请求下步行/奔跑，验证锁定、切换与恢复，最终退出 0，运行报告无错误。
- 实测平均帧率分别约 30.0、60.0、119.9 FPS；统一两秒的步行距离约 7 米、奔跑约 11 米，跨帧率等效距离差均小于 0.00001%。原始采样时长略有差异，原始位移差分别约 0.0411% 与 0.0335%。没有把模拟步长测试冒充帧率测量。
- 保存构建 JSON、完整测试 XML、独立运行 JSON 和 1920×1080 LockedView.png；已查看实际渲染，可见蓝色玩家、三个橙色目标、场地围墙和阴影，没有粉色材质。中间目标下部被玩家胶囊遮挡，当前不实现模型淡出。
- 修改前后哈希核对：已有文件变化为 EditorBuildSettings.asset，以及 Unity 运行/构建后重新序列化的 ProjectSettings.asset、UnityConnectSettings.asset、PC_RPAsset.asset、DefaultVolumeProfile.asset、UniversalRenderPipelineGlobalSettings.asset。手写工具仅设置构建场景列表，其他上述文件保留 Unity 输出；已有玩法代码、CombatSandbox 场景、Player.prefab、Input Actions、包版本均未改动。新增三个验证/构建脚本及其元数据。未创建 Git 提交。
- 首期实现、自动化、构建和独立程序验证交付结束。实体键鼠、真实 Alt+Tab、手感、近距离显示、长时间性能与泄漏分析仍待人工或专项验收；未创建 Release 包，未上传或发布。停止在第 6 段，不自动开始攻击系统。

## 2026-10-30：阶段 2A 单次轻击与靶子反馈

- 用户继续授权，并允许按额度拆小段。本轮只完成单次轻击，基础攻击后续拆为 2B 三段轻击与输入缓存、2C 重击与蓄力、2D 综合验证与构建；未提前实现这些内容。
- 新增 AttackDefinition、PlayerAttackController、DamageReceiver、PlayerAttackPresentation、TargetHitFeedback。默认轻击前摇 0.18 秒、生效 0.12 秒、后摇 0.30 秒、伤害 10，输入沿用现有 LightAttack 动作。C# 管理规则、共享资产只存参数，Animator 仅表现。
- PlayerMotor 增加攻击约束：清零水平速度、暂停转向，仍统一执行重力和一次 CharacterController.Move。攻击无位移、无吸附；动作中按键不缓存，按住不连发。失焦或禁用攻击时取消剩余动作，捕获点击不触发攻击。
- 固定前方盒查询按 DamageReceiver 去重，处理同目标多碰撞体、环境阻挡和跨过整个生效窗口的低帧率情况。当前靶子只统计命中与累计伤害，使用 MaterialPropertyBlock 闪色，不实现生命、死亡或受击状态。
- BasicAttackSetup 通过 Editor API 创建 LightAttack1.asset、Idle/LightAttack1 动画和 PlayerAttack.controller，给场景 Visual 添加无碰撞体的灰盒刀、Animator 与表现组件，并给三个靶子接入反馈。保存重载验证通过，原 Player.prefab 未修改。
- 首次 Unity 启动因无有效许可证退出 198，未进入脚本导入。用户恢复 Unity Hub 许可证后重试退出 0，场景接入与编译完成；保留失败和重试日志，不把许可证错误算成代码编译失败。
- 新增 7 项攻击 Play Mode 测试，原 26 项继续回归。首轮 32 通过、1 失败，原因是属性块恢复颜色的逐位比较；加入 1e-6 容差并保留共享材质不变的精确比较。复测差值为 4.21468478e-8，最终 33 通过、0 失败、0 跳过，Unity 退出 0，没有修改运行时逻辑来迁就测试。
- 重复安装退出 0，157 个 Assets/Packages/ProjectSettings 文件无新增、SHA-256 无变化。相对本段开始的 131 个文件，仅 PlayerMotor.cs 和 CombatSandbox.unity 内容改变，新增 26 个脚本/资源/元数据文件；包、ProjectSettings、输入绑定、材质和玩家预制体未变。
- 原始通过 XML 留存 Evidence/BasicAttack-2A-PlayMode-2026-10-30.xml，更新 README、概览、架构、决策和测试记录。未创建 Git 提交。没有新 Windows 构建或轻击运行截图；旧首期 EXE 不包含本段代码。人工键鼠、攻击观感和实际窗口中断仍待验收，本轮在 2A 停止。

## 2026-10-30：阶段 2B 三段轻击与有限缓存

- 用户继续授权后实施 2B，保留第一击参数与原有引用，新增第二击横斩和第三击终结斩。伤害为 10／12／18，总动作时长分别为 0.60／0.58／0.82 秒；第二击判定更宽，第三击后摇更长，均可通过独立 AttackDefinition 调整。
- 新增独立 ComboContext 管理下一段和收招后期限。PlayerAttackController 继续负责当前动作，正常收招保留短期连段，失焦、输入禁用或攻击组件禁用则明确清空上下文。空挥允许续段，不要求命中才推进。
- 单槽轻击缓存有效期 0.20 秒，新点击刷新但不累积数量；每击执行完整后摇后才消费。未缓存时收招后还有 0.35 秒续段窗口；超时回到第一击。第三击不缓存下一轮，按住不连发。
- 跨完成点的大帧按动作完成时刻检查缓存，避免本来合法的输入在帧末被误判过期；上一击先完成命中，再清空去重集合开始下一击。复用 PlayerMotor 的攻击约束，没有增加第二个移动入口或改变运动代码。
- 新增 LightComboSetup，经 Editor API 创建两个参数资产和两个灰盒动画，在原 PlayerAttack.controller 追加两个状态并连接场景引用。BasicAttackSetup 提取共用关键帧生成方法；没有改写已存在的第一击参数、动画或 Idle 动画。
- 新增 PlayerLocomotionTests.Combo.cs 共 8 项测试。原 2A 的忙碌输入测试更名并明确为“按住不连发、过早缓存过期”，其余旧回归继续执行；共 41 项首轮全部通过，0 失败、0 跳过，Unity 退出 0。
- 首次安装与保存重载退出 0；重复安装退出 0，171 个资产/配置文件无新增且 SHA-256 全部不变。相对段前 157 个文件，已有变化仅 4 个代码文件、CombatSandbox 和 PlayerAttack.controller，新增 14 个代码/参数/动画及元数据文件。第一击资产、PlayerMotor、输入、Prefab、材质、包与 ProjectSettings 均未变。
- 通过 XML 留存 Evidence/LightCombo-2B-PlayMode-2026-10-30.xml，更新概览、架构、决策、测试记录和 README。人工节奏、真实窗口焦点和视觉手感待反馈；未新增截图、性能测量或 Windows 构建，旧首期 EXE 仍无攻击功能。未创建 Git 提交，停止在 2B。

## 2026-10-30：阶段 2C1 普通重击与轻重衔接

- 沿用用户允许拆小段的授权，将 2C 拆为本轮 2C1 普通重击和后续 2C2 蓄力。右键当前按下就请求普通突刺，按住不连发、不蓄力；没有把 2C 整体记为完成。
- PlayerAttackController 增加 AttackKind 与可选 HeavyDefinition，轻重共享现有阶段推进、命中判定、去重、环境遮挡和动作取消入口。普通重击初值为前摇 0.32、生效 0.14、后摇 0.46 秒，伤害 22，正面判定更长更窄；没有增加架势或生命系统。
- 将轻击缓存扩为单个攻击类型槽，保留 0.20 秒有效期。最新合法请求覆盖旧请求，同帧重击优先；第三轻击不缓存新一轮轻击，但可以转重击。重击开始时清空轻击进度，重击后接轻击从第一段开始；仍执行完整后摇，不增加取消窗口或根对象位移。
- PlayerAttackPresentation 新增重击动画选择和武器位置恢复，防止收招、中断或转轻击后残留突刺偏移。PlayerInputReader 将捕获点击保护扩展到右键，等待捕获动作及重击动作松开后恢复攻击输入；Input Actions 绑定未改变。
- 新增 HeavyAttackSetup，通过 Editor API 创建 HeavyAttack.asset、HeavyAttack.anim，向既有控制器追加状态并连接场景。复用已有参数和关键帧生成方法，保留三份轻击参数和全部旧动画；场景保存重载验证退出 0。
- 新增 9 项实际场景 Play Mode 测试；旧预留键测试移除已实现的右键。总计 50 项首轮全部通过、0 失败、0 跳过，退出 0，覆盖突刺位移与复位、窄长范围、遮挡、跨步长去重、混合缓存、终结击派生、双键优先级、焦点与禁用恢复、重力和运动恢复。
- 重复安装退出 0，179 个 Assets/Packages/ProjectSettings 文件无新增、SHA-256 无变化。相对段前 171 个文件，已有变化为 5 个代码文件、CombatSandbox、PlayerAttack.controller，新增 8 个源代码/参数/动画及元数据文件；全部轻击资产、ComboContext、PlayerMotor、输入绑定、Prefab、材质、包与 ProjectSettings 未变。
- 原始 XML 留存 Evidence/HeavyAttack-2C1-PlayMode-2026-10-30.xml，更新 README、概览、架构、决策与测试记录。未创建 Git 提交，没有新 Windows 包、截图或实际帧率测量；人工键鼠、突刺观感与真实窗口焦点待反馈。停在 2C1，下一小段为蓄力。

## 2026-11-03：阶段 2C2 蓄力重击

- 用户安排继续下一步，本轮只实施 2C2。采用推荐默认方案：右键按下蓄力，松开出招；不足 0.75 秒为原普通突刺，蓄满后松开为强化突刺，蓄满不自动出招。参数与交互手感待人工验收。
- PlayerInputReader 新增 HeavyAttackHeld／Released 动作快照，保留 Input Actions 绑定；PlayerAttackController 追加 Charging、ChargedHeavy，复用阶段、命中和取消入口，保持 PlayerMotor 为唯一运动入口。蓄力期间停步停转、继续重力，无伤害；取消后清空计时与缓存，单独松开不会补发攻击。
- 共享 0.20 秒缓存仍由按下建立，松开不刷新。后摇结束时仍按住才从零蓄力，已松开则普通突刺；过期或被最新轻击覆盖后不凭持续按住恢复请求。蓄力中轻击忽略，释放后允许原有轻重衔接。
- 新增 ChargedHeavySetup，通过 Editor API 创建强化参数与动画，保存并重载场景。强化伤害 36，释放后前摇 0.24／生效 0.18／后摇 0.58 秒，判定略长、武器前伸 1.05 米；原轻重参数、动画和 .meta 保留。PlayerAttackPresentation 从释放姿态继续，避免回拉后突然跳回待机。
- 初次受限环境 Unity 启动发生许可证 IPC 连接失败并崩溃，退出码 -536870911；随后在正常用户环境重试，授权解析成功，接入与编译退出码 0。没有要求用户重新激活，也没有将失败运行记为通过。
- 新增 10 项蓄力 Play Mode 测试，调整一项旧的双键长按测试以符合释放出招语义；完整 60 项首次运行全部通过，Unity 退出码 0。覆盖阈值、释放、满蓄等待、长窄判定、多碰撞体去重、缓存衔接／过期／覆盖、运动重力、组件／输入／失焦取消、捕获保护、同帧点击和大帧跨生效窗口。
- 30／60／120 模拟步长测得达到 0.75 秒阈值分别为 0.766667／0.766667／0.758333 秒，落在采样帧量化范围内；不是实际 FPS 或输入设备时延测量。重复安装退出码 0，187 个 Assets／Packages／ProjectSettings 文件 SHA-256 全部不变。
- 证据留存 Evidence/ChargedHeavy-2C2-PlayMode-2026-11-03.xml；更新 README、概览、架构、决策与测试记录。未构建新 Windows 包、接入正式美术或创建 Git 提交。停在 2C2；人工短按／蓄力手感与真实焦点恢复待反馈，下一小段为 2D 综合验证与构建。

## 2026-11-03：2C2 按用户选择改为蓄满自动出招

- 用户回复此前操作偏好问题，明确选择“松开出招，蓄满后自动出招”。据此调整已有 2C2，不进入 2D：提前松开仍为普通突刺，达到 0.75 秒自动进入强化突刺前摇。持续按住不产生新的按下事件，因此不会连发；自动攻击后的松开也不补发普通重击。
- PlayerAttackController 的蓄力退出条件加入满蓄判断；PlayerAttackPresentation 仅同步说明注释，继续使用同一姿态进度。场景、动画、攻击参数、输入绑定、所有 .meta、Packages 与 ProjectSettings 均未变化；没有新增配置开关或重建资源。
- 调整两份攻击测试中的交互预期：覆盖自动出招时机、前摇期间不提前伤害、继续按住不重复、动作结束后松开不补发、临界蓄力取消及自动出招前摇失焦取消。正常用户环境完整 Play Mode 首次复测 60 项全部通过，0 失败、0 跳过，Unity 退出码 0。
- 30／60／120 模拟步长下自动进入强化前摇的游戏时间为 0.766667／0.766667／0.758333 秒；与 0.75 秒阈值的差值属于帧采样量化，不代表实测 FPS 或设备输入时延。
- 新证据为 Evidence/ChargedHeavy-2C2-Auto-PlayMode-2026-11-03.xml。原初版 XML 保留，测试记录明确标为历史；README、项目概览、架构和决策同步为用户选择。人工手感、真实焦点及新 Windows 包仍待验收／下一小段；未提交 Git。

## 2026-11-08：阶段 2D 基础攻击综合验证与构建

- 用户安排继续下一步，本轮完成阶段 2 的综合验证及包含攻击的新 Windows 包。保留既有攻击参数与玩法，不开发生命、闪避、敌人行为或正式美术。
- 新增三项 Play Mode 联合测试：攻击中切换锁定保持出手方向、收招后恢复朝向；禁用接收者或销毁目标不产生非法命中／卡住动作；蓄力中丢失锁定目标继续空挥且不自动换目标。完整 63 项首次执行全部通过，Unity 退出码 0。
- FirstDeliveryBuild 增加 Basic Combat 菜单，共用 Windows64 Mono 开发构建逻辑；复用 ChargedHeavySetup.Validate 只读校验场景，报告按里程碑分开。FirstDeliveryValidation 增加显式战斗验证参数与 partial 文件，复用原移动／锁定流程，正常启动不注入模拟输入。
- 首次构建和图形运行均成功，但真实截图被角色遮挡，60 FPS 样本包含截图读回及编码开销。随后仅调整诊断：全部计时完成后，通过普通鼠标视角输入转向侧面，再另行攻击截图。重新构建并独立运行通过；两次证据均保留，不把不同测量条件的数据当作性能优化结果。
- 最终产物为 Builds/Windows/UnityARPG-20261107-183101-342/UnityARPG.exe（目录时间为 UTC），构建 GUID 74ce9a30eb7b41359aa389bb517d6ae5；Windows x86-64 Mono 开发版，171459499 字节，14.9877312 秒，0 错误、1 条未关联 Unity Services 项目的警告。测试程序集未打包。
- 最终 Player 在 1080p、D3D11、i7-12650H／RTX 4060 Laptop GPU 下退出 0，JSON 的 passed／combatValidated 均为 true、errors 为空，共记录 91 条检查。攻击采样实际 FPS 约 29.99／59.98／119.93，各组 5 次命中、98 点；无碰撞匀速移动差不超过 5%。真实突刺截图已查看，武器与目标可见。
- 对比段前 SHA-256，仅修改三个已有构建／诊断相关源码，新增两份源码及 .meta；场景、参数、动画、输入绑定、已有 .meta、Player.prefab、Packages 和 ProjectSettings 均未变化。没有为无人工依据的手感修改参数，没有 Git 提交。
- 测试 XML、两次构建报告、运行 JSON 和真实截图留在 Docs/Evidence；README、项目概览、架构、决策和测试记录同步。阶段 2 实现与工具验证结束，实体键鼠、真实窗口焦点与长期性能仍待用户验收。停止在 2D，后续阶段 3 基础战斗闭环另行拆分。

## 2026-11-08：阶段 3A 生命、死亡与战斗重置

- 用户继续下一步，沿用允许拆小段的安排，本段实现生命、死亡和可重复开始战斗。玩家及三靶子默认 100 点生命；R 重载整场为可调整的初始绑定。没有提前实现敌人 AI、受击硬直、闪避、UI 或正式死亡动画。
- 新增 ActorHealth、ActorLifeState、CombatSandboxReset；DamageReceiver 经生命组件结算实际扣血并限制过量伤害，死亡后拒绝伤害。死亡隐藏显示并关闭碰撞；玩家取消蓄力、攻击、连段、缓存、运动和锁定，靶子退出锁定候选。非致命扣血尚不打断动作。
- PlayerInputReader 增加玩法封锁与 Control/ResetEncounter 快照，保持死亡后 R 可用；重置在攻击更新前关闭输入，异步重载场景，恢复位置、计数、生命、相机和目标注册。个体诊断恢复接口清空计数与闪色，保留原先禁用的碰撞体或行为状态。独立攻击诊断改为每组先重置靶子，避免累计 98 点样本导致后续样本死亡；本段没有运行新的独立程序。
- HealthSetup 经 Editor API 接入场景并追加 Input Action，保留旧资源和绑定。首次安装前检查失败，诊断确认 Unity 已自动给旧 DamageReceiver 补入 RequireComponent 生命依赖；调整为保留已有依赖后安装成功、场景重载引用校验通过。没有升级包、改 ProjectSettings 或替换 Player.prefab。
- 新增 10 项 Play Mode，首轮 72/73 通过，唯一失败为闪色恢复测试使用颜色精确相等；改成 0.00001 浮点容差后完整复测 73/73 通过、0 失败、0 跳过、Unity 退出 0。覆盖实际攻击致死、过量和非法伤害、玩家蓄力/缓存死亡中断、个体恢复、R 重载、死亡中重置、长按不重复与焦点边界；原 63 项均通过。
- 重复运行安装器退出 0，Assets/Packages/ProjectSettings 共 201 个文件 SHA-256 全部不变。相对段前，仅修改 5 个已有源码、CombatSandbox 场景和 PlayerControls 动作资产，新增 5 个源码及其 Unity 生成的 .meta；所有已有 .meta、攻击参数/动画、Player.prefab、Packages 与 ProjectSettings 未变，无删除。
- 最终 XML 留存 Evidence/Health-3A-PlayMode-2026-11-08.xml；README、概览、架构、决策与测试记录同步。未生成 3A Windows 包、截图或性能测量，未创建 Git 提交。人工死亡/重置交互待用户 Editor 验收，玩家受伤仍仅通过测试注入；停在 3A，下一小段再接入敌人攻击与受击反馈。

## 2026-11-08：按剩余额度拆分 3B（仅计划）

- 用户报告五小时额度剩余 48%，要求拆小下一任务。将原“敌人攻击与受击反馈”拆为 3B1 原地敌人攻击、3B2 玩家受击与短硬直、3B3 联合验证；具体范围与验收条件写入 ProjectOverview，并同步 README 的下一步。
- 下一次仅安排 3B1：中央靶子原地攻击、实际扣玩家生命、最小灰盒提示、死亡/焦点/R 重置中断及必要验证。每段包括测试与留档，完成即停止；追击寻路、闪避、UI 和新 Windows 构建后置。
- 额度比例无法精确换算成工作量，不承诺固定消耗；通过限制范围为修复留出余量。此次没有修改代码、输入或场景，没有运行 Unity 或新增测试结果；实现进度仍为 3A 完成、3B 未实施，未创建 Git 提交。

## 2026-11-08：阶段 3B1 原地敌人攻击

- 用户安排继续，仅实施已拆出的 3B1。中央靶子新增 EnemyAttackController，空闲时朝向玩家，2.2 米内无遮挡且控制有效时开始攻击；前摇后固定方向，玩家可移开躲避。左右靶子保持静止，未进入 3B2。
- 复用 AttackDefinition 与 DamageReceiver，新 EnemyAttack.asset 初值为伤害 10、前摇/生效/后摇 0.65/0.15/0.65 秒，收招后间隔 0.8 秒。Update 计时、LateUpdate 在玩家移动后判定，单次攻击对玩家最多扣血一次，忽略其他接收者并检查环境遮挡；跨生效段的大步长仍判一次。参数未经人工平衡验收。
- 死亡、禁用和输入失效取消敌人攻击；玩家死亡由已有封锁事件中断，R 重载可恢复。返回焦点后等待点击捕获、间隔和新前摇，旧攻击不补发。非致命受伤仍只扣血，未实现玩家闪色、硬直、击退、无敌帧、追击或闪避。
- 新 EnemyAttackPresentation 手动采样两态 Animator，方块武器后撤抬起/前伸/收回作为最小提示。通过 EnemyAttackSetup 的 Editor API 创建参数、两份动画、控制器及中央目标引用，沿用已有材质和 Visual 层级，无 Root Motion 或显示碰撞体；首次安装/编译/保存重载即成功，Unity 退出 0。
- 新增 8 项真实敌人启用的 Play Mode 联测，覆盖阶段/动画/单击去重/间隔、移动躲开且方向保持、墙体遮挡、真实玩家攻击致死取消、敌人致命伤害取消玩家蓄力并 R 恢复、前摇/生效失焦、前摇 R 重置及 30/120/大步长模拟。原 73 项在 SetUp 明确禁用敌人自主行为，原断言未削弱；基础独立诊断也声明并隔离敌人，不作为敌人验收入口。
- 完整回归首次执行 81/81 通过、0 失败、0 跳过、Unity 退出 0；证据 Evidence/Enemy-3B1-PlayMode-2026-11-08.xml，日志 Logs/Enemy-3B1-PlayMode.log。没有重新测实际 FPS 或独立程序性能。
- 重复安装退出 0，Assets/Packages/ProjectSettings 共 218 文件 SHA-256 全部不变。相对段前，已有工程文件仅改变 CombatSandbox、测试公共 SetUp 和基础诊断；新增 4 份源码、敌人参数、两份动画、控制器及对应 .meta/目录 .meta。旧 .meta、玩家参数/动画、输入、Player.prefab、Packages、ProjectSettings 保留，无删除、无 Git 提交。
- README、概览、架构、决策与测试记录同步。尚需用户在 Editor 验收灰盒提示、躲避手感和真实窗口焦点；现有 Windows EXE 仍为 2D，本段未构建、未生成截图或声称完成整体战斗。按约定停在 3B1，下一小段为 3B2 玩家受击与短硬直。

## 2026-11-08：阶段 3B2 玩家受击与短硬直

- 用户继续后，仅实施 3B2。新增 PlayerHitReaction，玩家非致命受伤刷新默认 0.3 秒硬直，取消攻击、蓄力、缓存及连段；不累加时长，不添加无敌帧。PlayerAttackController 在硬直时不接收攻击请求，PlayerMotor 统一停止水平运动/转向、保留重力；受击立即清水平惯性。
- 硬直不封锁整个输入，因此相机、锁定、敌人行动和 R 保持可用。死亡优先，失焦、禁用、个体恢复和场景重载清理残留；计时结束不会重新启用死亡角色。既有命中通知发生在死亡事件之后，规则与表现均忽略致命伤害后的最终通知。
- 复用 TargetHitFeedback 到玩家 Capsule，配置红色闪光 0.15 秒，用 MaterialPropertyBlock 保持共享材质不变；扩展其死亡及可选玩家输入失效清理，不改类名或原靶子引用。PlayerHitSetup 通过 Editor API 接入场景，复用前置 EnemyAttackSetup 校验，首次编译、保存和重载验证成功，退出 0。
- 新增 8 项测试，覆盖真实敌人命中打断蓄力并保留锁定/敌人行动、闪色/共享材质、硬直运动与重力、缓存及持续输入、重复刷新/非法伤害、死亡/个体恢复、失焦/禁用、R 重载和 30/60/120 模拟步长。既有 81 项不改断言，完整首次运行 89/89 通过、0 失败、0 跳过、Unity 退出 0。
- 重复安装退出 0，Assets/Packages/ProjectSettings 224 文件 SHA-256 全部不变。相对段前仅修改四份已有源码及场景，新增三份源码和对应 Unity 生成 .meta；所有旧 .meta、攻击参数/动画、输入、材质、Player.prefab、Packages 和 ProjectSettings 未变，无删除和 Git 提交。
- 证据 Evidence/PlayerHit-3B2-PlayMode-2026-11-08.xml，日志 Logs/PlayerHit-3B2-PlayMode.log；README、概览、架构、决策和测试记录同步。尚无人工手感、真实 OS 焦点、截图、新 Windows 构建或性能结论。停在 3B2，下一小段 3B3 联合验证；不提前实现闪避或敌人硬直。

## 2026-11-08：阶段 3B3 攻击与受击联合验证

- 用户继续下一步，仅执行 3B3。新增 PlayerLocomotionTests.CombatJoint.cs 的 8 项联合用例，启用真实场景敌人，通过 Input System 和正常 Update/LateUpdate 触发攻击，未新增玩法。
- 同帧用例将双方置于前摇后，用一次 0.7 秒模拟步长跨入生效区间，并记录命中事件帧号/顺序。非致命事件先敌人受伤后玩家受伤，均在帧 9109；玩家致死分支同样在帧 9228 顺序结算；双方都只剩 10 血时，仅敌人在帧 8990 被玩家杀死，玩家没有遭受随后敌人的待判攻击。这些是本次测试运行内的帧号，不是性能指标。
- 其余联合用例验证真实敌人打断轻击、普通与满蓄强化前摇，恢复后新轻击从第一段开始；两轮敌人命中之间反击、硬直后撤离；受击时失焦和双按钮捕获；蓄力/硬直中连续两次 R 重载；硬直中销毁敌人后的解锁、恢复和重载。当前参数下均符合预期，无需修改运行时代码或玩法参数。
- 完整首次回归 97/97 通过、0 失败、0 跳过，Unity 退出 0。证据 Evidence/CombatJoint-3B3-PlayMode-2026-11-08.xml，日志 Logs/CombatJoint-3B3-PlayMode.log；没有编译、空引用或缺失引用异常。
- 对比段前 SHA-256，Assets/Packages/ProjectSettings 的全部 224 个旧文件保持一致，仅新增测试源码及 Unity 生成的 .meta，当前共 226 文件。场景、运行时/编辑器源码、输入、参数、动画、材质、Prefab、旧 .meta、依赖和设置均未改动，无删除和 Git 提交。未重复运行无变更的安装器。
- 更新 README、概览、架构和测试记录；既有决策规则通过实测确认，无新设计决策。无新 Windows 包、图形截图、实体键鼠或性能数据。3B 完成实现与自动化，人工手感/真实窗口焦点仍待验收；停在 3B3，后续闪避另行细化分段。

## 2026-11-09：阶段 3C1 地面方向闪避

- 继续按小段交付，仅实现地面位移。用户确认无方向时沿角色朝向后撤；有输入时按相机相对方向，方向发动后固定，锁定时继续朝目标。初值 3 米/0.3 秒移动、0.15 秒恢复、结束或取消后 0.35 秒冷却，均可调。
- 新增 PlayerDodgeController，状态与本帧位移独立保存；PlayerMotor 复用相机方向计算，统一提交闪避水平位移和重力，不增加第二个位置写入者。移动窗口按时间交集积分，大步长不超距；LateUpdate 在 Motor 移动后结束，避免丢末帧位移。
- PlayerAttackController 接入互斥：合法同帧闪避优先，闪避期间攻击丢弃；攻击/蓄力/硬直/空中/冷却中的闪避请求丢弃。Combo 自然时限继续计时，不立即清除也不延长。受击仍扣血并取消闪避，死亡/失焦/禁用清状态，个体重置清冷却，R 重载恢复。
- PlayerDodgeSetup 复用 PlayerHitSetup 内部验证，通过 Editor API 给 CombatSandbox 玩家添加组件并重载；复用既有 Shift 动作，不改绑定、动画或参数资产。两个旧预留键测试移除 Shift 的输入组合，保留绑定断言，由新增 11 项覆盖实际闪避。
- 首轮 108 项中 107 通过、1 失败，退出 2：空中用例传送后立即按键，CharacterController 接地结果仍是上一次 Move 的快照。修正测试准备，在空中先运行两帧并明确断言未接地；未修改玩法来迎合断言。完整复测 108/108 通过、0 失败/跳过，退出 0，无编译/空引用/缺失引用异常。
- 模拟步长 1/30、1/60、1/120 和 1 秒的无碰撞后撤均实测 3.000000 米；真实敌人命中使玩家扣 10 并停止闪避、进入硬直。证据 `Evidence/Dodge-3C1-PlayMode-2026-11-09.xml`，首轮及复测日志保留在 Logs。没有实体键鼠、图形截图、真实 FPS 或新 Windows 构建结论。
- 更新 README、概览、架构、决策与测试记录。停在 3C1 等待人工验收，下一小段再接无敌窗口；攻击取消、续势、正式闪避动画尚未实现。原 2D EXE 不包含本段，无 Git 提交。
- 首次及重复安装均退出 0；重复前后 Assets/Packages/ProjectSettings 的 232 文件 SHA-256 全部一致。段前后仅改两个运行时接入点、PlayerHitSetup 的内部校验可见性、两个旧预留键用例及场景；新增控制器、安装器、测试 partial 和三份 Unity 生成的 .meta。原 .meta、输入、攻击参数、动画、材质、Prefab、依赖与设置保持。

## 2026-11-09：阶段 3C2 闪避无敌窗口

- 用户继续下一步，仅实施无敌窗口。PlayerDodgeController 新增可调起止秒数，初值 [0.05, 0.25)，限定在移动阶段内；保留方向、距离、恢复、冷却和动作互斥。依据现有动作进度及输入/运动/生命状态即时查询，不增加独立免伤开关。
- DamageReceiver 缓存可选 Dodge，在实际扣血和命中事件前拒绝窗口内伤害，因此生命、命中/伤害计数、闪红、硬直和死亡均无副作用。实体碰撞保持；靶子没有 Dodge，行为不变。敌人无需改动，被拒绝的命中不占成功名额，窗口结束后仍有效且重叠的攻击可成功一次。
- 新增 Invulnerability 测试 partial 的 8 项：准确起止边界、伤害副作用、真实敌人整段被挡/窗口结束后再命中、失焦与禁用立即清理、个体及 R 重置、模拟步长、大帧跨窗。原 3C1 真实受击用例改为提前闪避，使敌人命中发生在无敌结束后，保留其扣血/打断断言，不删除旧回归。
- 完整首轮 **116/116 通过，0 失败、0 跳过，Unity 退出 0**，无编译/空引用/缺失引用异常。模拟 1/30 秒步长首次观察到免伤/恢复受伤为 0.066667/0.266667 秒，1/60 与 1/120 均为 0.050000/0.250000 秒；属于帧量化，不是真实 FPS。证据 `Evidence/DodgeInvulnerability-3C2-PlayMode-2026-11-09.xml`。
- PlayerDodgeSetup 新增 3C2 Editor 入口，保存窗口字段并重载，保留现有数值。首次与重复运行均退出 0，重复前后 Assets/Packages/ProjectSettings **234 文件 SHA-256 全部一致**。段前后仅修改上述两份运行时源码、安装器、一个旧测试和场景；新增测试及 Unity .meta。输入、攻击配置、动画、材质、Player.prefab、旧 .meta、Packages、ProjectSettings 未变，无 Git 提交。
- 更新 README、概览、架构、决策和测试记录。本轮停在 3C2，人工手感/窗口焦点和真实 FPS 待验收；没有新 Windows 构建或截图，旧 EXE 仍为 2D。下一小段为 3C3 攻防联合验证，之后再安排阶段 3 构建；攻击取消窗口、续势和翻滚动画尚未实现。

## 2026-11-10：阶段 3C3 攻防联合验证

- 用户继续下一步，仅实施攻防联合验证。新增 PlayerLocomotionTests.DefenseJoint.cs 的六组连续操作，复用实际 Input System、场景组件及已有等待/重载辅助方法，未修改原 116 项回归或玩法参数。
- 1/30、1/60、1/120 秒模拟步长均完成锁定免伤闪避 → 首段轻击反击 → 无方向后撤 → 离开敌人范围；三组玩家生命均为 100、敌人只扣 10、后撤 3.000000 米，锁定和面向保持。这是游戏步长验证，不是真实帧率或手感测量。
- 其他用例确认闪避中切换和销毁目标不会改变已提交的位移方向，解锁后可旋转自由镜头；真实受击后长按 Shift 不补发、重新按下可撤离；无敌交战失焦取消双方动作，混合捕获不重放攻击或闪避；无敌和恢复期连续 R 重载清理旧实例；窗口结束后真实致命命中停止操作，死亡后不自行恢复，R 可重置。
- 完整首轮 **122/122 通过，0 失败、0 跳过，Unity 退出 0**，日志未见编译/空引用/缺失引用异常。证据 `Evidence/DefenseJoint-3C3-PlayMode-2026-11-10.xml`，源结果及日志在 `Logs/DefenseJoint-3C3-PlayMode.xml`、`.log`。
- 未发现需改玩法的问题。与段前相比，Assets/Packages/ProjectSettings **234 个旧文件 SHA-256 全部一致**，仅新增测试及 Unity 生成的 .meta，现为 236 个文件，无删除。原场景、全部运行时和编辑器源码、输入、参数、动画、材质、Prefab、旧 .meta、依赖和设置保持。没有安装任务或 Git 提交。
- 更新 README、概览、架构及测试记录；既有规则得到联合验证，无新增设计决策。停在 3C3 等待人工验收，下一小段先做阶段 3 Windows 构建，实际运行单列。没有新 Windows 包、截图、实体键鼠或性能数据；旧 EXE 仍为 2D，攻击取消、续势和正式闪避动画尚未实现。

## 2026-11-10：阶段 3D1 Windows 构建与产物核对

- 用户继续下一小段，只执行构建与静态产物检查。FirstDeliveryBuild 新增 `BuildCombatLoopWindows` 菜单入口，复用原 Windows64/Mono 开发版构建管线；PlayerDodgeSetup.Validate 改为 internal，构建前只读检查完整阶段 3 配置，不运行安装器。报告新增 validationScope，保留历史菜单和构建目录。
- 通过本机 Unity 6000.3.24f1 批处理执行，新输出 `Builds/Windows/UnityARPG-20261109-183649-733/UnityARPG.exe`。构建前攻击、生命/重置、敌人、受击及闪避链校验全部通过。BuildPipeline 成功，Unity 退出 0，构建 GUID `3edf714e057b4fb09953f79a65f8e6a4`，报告大小 171488879 字节，构建阶段耗时 16.4145582 秒。
- 0 错误、1 警告：Unity Services Core 提示未关联云项目 ID。未为消除提示改变服务关联或依赖。原始报告 `Logs/CombatLoop-3D1-BuildResult.json`，证据 `Evidence/CombatLoop-3D1-Build-2026-11-10.json`，日志 `Logs/CombatLoop-3D1-Build.log`；报告 UTC 2026-11-09 18:37 对应北京时间 2026-11-10 02:37。
- 六个关键文件存在且非空：EXE、UnityPlayer.dll、globalgamemanagers、level0、UnityARPG.Runtime.dll、Mono 原生运行库。EXE、UnityPlayer 与 Mono 原生 DLL 的 PE Machine 均为 0x8664；记录 EXE 和运行时程序集 SHA-256，以供下一段核对版本。这些检查不等于已启动或完整运行验收。
- Assets/Packages/ProjectSettings 当前 236 文件，仅 FirstDeliveryBuild 与 PlayerDodgeSetup 两份编辑器源码发生变化；所有运行时、测试、场景、参数、输入、动画、材质、Prefab、.meta、依赖和设置哈希保持，无增删。实际构建完成编译，本段未重跑未改动的 122 项 Play Mode，保留 3C3 证据。没有 Git 提交。
- 更新 README 新入口、概览、架构、决策和测试记录。停在 3D1，尚未启动新 EXE、采集截图、测量 FPS 或进行实体键鼠验收；下一段为 3D2 独立程序运行验证，必要时仍可拆小。旧 2D 包及其运行数据保留，不作为新包运行结论。

## 2026-11-10：阶段 3D2 独立程序运行验证

- 原诊断只验证基础移动/攻击并隔离敌人，本段新增 `FirstDeliveryValidation.Encounter.cs` 和 `-unityarpg-validate-encounter`，先跑基础测量，再以真实 R 重载恢复默认敌人。仅完整诊断对象跨场景保留并重新绑定玩家，普通启动不自动运行。截图不进入帧率采样，完整超时 300 秒，错误仍记失败并退出非零。
- 扩展后完整 Play Mode 首轮 122/122 通过，0 失败/跳过，退出 0；证据 `Evidence/CombatLoop-3D2-PlayMode-2026-11-10.xml`。没有修改测试或普通玩法源码、参数和场景。
- 新增独立报告构建入口 `BuildCombatLoopValidationWindows`，以 CombatLoop-3D2 保存报告。新包 `Builds/Windows/UnityARPG-20261109-203808-871/UnityARPG.exe`，GUID `ac29f171514b4adc991ab8fadfd77f3e`，171500791 字节，构建阶段 15.7002708 秒；0 错误、1 条相同云项目未绑定警告，退出 0。3D1 包与证据保留。
- 实际独立 Player 以 1920×1080、D3D11 图形批处理运行，模拟键鼠、Time.captureDeltaTime=0，退出 0。JSON passed/combatValidated/encounterValidated 均 true、errors 为空，184 条流程检查，6 次 R 重载；GUID 与新构建完全一致。原始结果和五张真实相机图片保存在 `Evidence/CombatLoop-3D2-Run-2026-11-10/`。
- 攻防三个采样实际平均 29.9909/59.9510/119.7430 FPS，均免伤敌人首击、反击扣敌人 10、后撤 3 米并保持玩家 100 血；基础攻击每组仍为五次/98 点。真实受击打断蓄力、焦点回调与双键捕获、连续十次敌人命中致死、三次强化击杀靶子并解除锁定/碰撞、R 恢复均通过。
- 实际查看受击、死亡、恢复三张关键图：玩家闪红、死亡后隐藏、重置后蓝色玩家与三个目标恢复。所有五张图片均为 1920×1080；没有生成模拟图充当证据。构建不含 UnityARPG 测试程序集。
- 工程共 238 文件，仅修改 FirstDeliveryBuild、诊断主文件和 Combat partial，新增 Encounter partial 及 Unity .meta；其余 233 个旧文件哈希不变。场景、普通玩法、测试、输入、配置、动画、材质、Prefab、旧 .meta、Packages、ProjectSettings 保持，无 Git 提交。
- 更新 README 新交付入口、概览、架构、决策和测试记录。阶段 3 工具验证与构建交付完成，停在 3D2；实体键鼠、操作系统焦点、手感和长时间性能仍待人工反馈。后续再细化续势/取消窗口，本段不提前开发。

## 2026-11-10：阶段 4A 续势规则与分段计划

- 用户继续后，核对原始提示词的攻防续势要求、ComboContext、攻击/闪避代码、AttackDefinition 及对应测试。确认自然续段 0.35 秒、完整闪避 0.45 秒，当前没有取消或额外保留；阶段 3 的程序和测试结果不代表阶段 4 已实现。
- 将阶段 4 拆为 4A 规则、4B 后摇取消、4C 有限续势、4D 联合回归、4E1 构建、4E2 实际运行，每段结束停止。首版方案为五个玩家招式后摇 50% 起可取消、首次合格闪避固定保留 1 秒、同一进度不因连续闪避续期；数值待实现与试玩，蓄力不能取消。
- 明确前摇/生效风险、同帧优先级、非法请求不破坏原动作、低帧率判定、清缓存、重击清连段、强制中断，以及旧测试如何随规则调整；保留现有攻击、闪避参数和重击释放语义。
- 更新 README、ProjectOverview、DesignDecisions 和本日志，静态验证记录在 TestRecords。仅文档变更；未启动 Unity、重跑测试、生成截图或新构建，未提交 Git。Architecture 仍对应阶段 3 实际代码。
- 本轮停在 4A；下一段执行 4B 后摇闪避取消，4C 才接入额外续势。3D2 实体键鼠、真实焦点和手感验收仍待用户反馈。

## 2026-11-10：阶段 4B 后摇闪避取消

- 按用户继续指令实施 4B。AttackDefinition 新增逐招取消开关与后摇起始比例；三轻击、普通/强化突刺经 DodgeCancelSetup Editor API 接入 0.5，敌人默认关闭。安装器校验既定引用、保留已安装设置，不保存场景或覆盖原攻击参数。
- PlayerAttackController 在推进前记录当前帧许可，PlayerDodgeController 复核全部闪避条件后才提交取消。成功取消清旧缓存、待命中和动作状态，原表现恢复 Idle；失败不打断攻击、不吞合法缓存。轻击 1/2 仅开启 0.35 秒自然期限，未修改 ComboContext 或实现 1 秒续势。
- 新增 PlayerLocomotionTests.DodgeCancel.cs 九组测试。首轮 130/131，旧 122 项全通过；新大步长测试过早观察 LateUpdate 伤害，修正测试观察时机并强化跨窗口断言后，定向 1/1、完整 131/131 通过，0 失败/跳过，最终 Unity 退出 0。首轮失败 XML 与最终 XML 均保留，玩法未为测试修正再变更。
- 三种模拟步长 1/30、1/60、1/120 秒均保持取消后仅一次 10 点伤害、后撤 3.000000 米；这是 Editor 模拟步长，不是实际 FPS 或人工手感。覆盖五招、起点、空窗口/关闭配置、非法闪避、缓存竞争、命中去重、武器复原、自然到期、受击与焦点清理。
- 初次安装 5 个资产，重复安装 0 个，均退出 0；重复运行前后 242 个 Assets/Packages/ProjectSettings 文件哈希一致。相较段前仅 3 份旧运行时代码及 5 个玩家攻击资产变化，另新增安装器、测试及 Unity .meta；其余 230 个旧文件一致。五个资产剔除新增字段后哈希与原版一致，旧伤害/时间/判定参数保持，场景、旧 .meta、原测试、动画、输入、依赖和设置保持。
- 更新 README、概览、架构、决策与测试记录；证据 `Evidence/DodgeCancel-4B-PlayMode-Initial-2026-11-10.xml` 和 `Evidence/DodgeCancel-4B-PlayMode-Final-2026-11-10.xml`。没有 Git 提交、新 Windows 构建或截图。本轮停在 4B，Editor 人工试玩待反馈，下一小段为 4C 有限续势。

## 2026-11-10：阶段 4C 有限续势

- 用户继续后接入 4C。ComboContext 用外部游戏时间和固定 ExpiresAt 保存自然/续势期限；首次合格闪避保留默认 1 秒，同一进度只允许一次，再次闪避、移动或等待不刷新。下一轻击实际开始才获得新机会，第三击和重击无下一轻段，蓄力开始清进度。
- PlayerAttackController 在输入前推进到期检查；合法后摇取消原子打开自然与额外期限，自然窗口为 0 也可保留新轻击。PlayerDodgeController 正常结束使用 EndDodge，强制中断使用 CancelDodge 清关联续势。保留原取消窗口、位移/免伤/冷却和输入规则，未增加攻击缓存、动画或伤害。
- 新增 DodgeContinuationSetup 通过 Editor API 保存场景玩家的 dodgeContinuationWindow=1、dodgeContinuationConfigured=1；首次接入与重载通过、退出 0。重复执行只验证不保存，246 个工程资源文件前后哈希一致。
- 新增十二组续势测试，原自然期限测试显式关闭续势，4B 的五招及三步长测试调整完整闪避后的选段预期；未删除或跳过测试。完整首轮 **143/143 通过，0 失败、0 跳过，Unity 退出 0**，无编译/空引用/缺失引用错误；证据 `Evidence/Continuation-4C-PlayMode-2026-11-10.xml`。
- 三步长续招前剩余期限分别约 0.533333/0.550000/0.541667 秒，均正确接第二轻击；这是 1/30、1/60、1/120 秒模拟输入观察点，不是实际 FPS 或保证精确手感。连续零冷却闪避、精确到期、较长自然期限、零/非法配置、重击清除、八种中断、R、目标失效/碰墙和游戏时间暂停均通过。
- 与段前相比，Assets/Packages/ProjectSettings 242→246 文件，仅 3 份运行时代码、2 份原测试和场景改变；新增安装器、测试及 Unity .meta。其余 236 个旧文件一致，场景去掉新增两行后哈希与段前一致；原引用、全部攻击资产、输入、动画、Prefab、旧 .meta、依赖和设置保持。
- 更新 README、概览、架构、决策、测试记录。没有新 Windows 包、截图、实体键鼠或性能结论，没有 Git 提交。停在 4C，人工试玩待反馈，下一段为 4D 联合回归；旧 EXE 仍为 3D2。

## 2026-11-10：阶段 4D 取消与续势联合回归

- 用户继续后只执行 4D。新增 PlayerLocomotionTests.ContinuationJoint.cs 八组连续交战测试，复用实际 Input System、场景敌人、碰撞/伤害链及原重载辅助方法；不修改玩法或参数，不调用动作开始方法替代输入。
- 1/30、1/60、1/120 秒模拟步长均完成轻击 1→取消闪避→2→取消闪避→3→取消后撤，玩家 100 血、敌人 3 次/40 点、后撤 3.000000 米，锁定和面向保持；是模拟步长，不是实际 FPS。
- 其他用例通过：免伤结束后的真实受击清续势并丢弃硬直请求；真实致命命中与 R；失焦/回焦双键捕获；保护期与续接攻击期间连续重载；切锁及销毁新目标仍按原截止续段；1 秒大步长先到期再接受新闪避；续接第二击真实击杀且不误清玩家下一段。死亡用例的直接伤害仅准备低血量，最终攻击走真实结算。
- 完整首轮 **151/151 通过，0 失败、0 跳过，Unity 退出 0**，无编译/空引用/缺失引用错误。证据 `Evidence/ContinuationJoint-4D-PlayMode-2026-11-10.xml`，源结果及日志在 `Logs/ContinuationJoint-4D-PlayMode.xml`、`.log`。
- 未发现需要修改玩法的问题。Assets/Packages/ProjectSettings 的 246 个原文件哈希全部保持，仅新增测试及 Unity .meta，现为 248 文件，无删除；原 143 项测试、运行时、编辑器工具、场景、参数、输入、动画、Prefab、旧 .meta、依赖和设置均未改动。
- 更新 README、概览、架构验证说明与测试记录；无新设计决策、安装任务、Git 提交、Windows 包或截图。停在 4D 等待人工验收，下一小段为 4E1 Windows 构建，实际运行单列 4E2；旧 EXE 仍为 3D2，人工手感和操作系统焦点尚待反馈。

## 2026-11-11：阶段 4E1 Windows 构建与产物核对

- 用户继续后仅实施构建小段。FirstDeliveryBuild 新增 `BuildContinuationWindows` 菜单及批处理入口，在原管线接入 DodgeContinuationSetup.Validate → DodgeCancelSetup.Validate → 阶段 3 校验链，报告范围为 Continuation，不运行安装器。旧入口与旧构建保留。
- Unity 6000.3.24f1 批处理构建成功、退出 0，产物 `Builds/Windows/UnityARPG-20261110-192433-763/UnityARPG.exe`，Windows64/Mono 开发版，GUID `9d15a200f7e543fd8d01e9e3538b8304`。构建报告大小 171503575 字节、BuildPipeline 阶段耗时 16.1333478 秒；UTC 2026-11-10 19:24 对应北京时间 2026-11-11 03:24。
- 0 错误、1 警告：Unity Services Core 提示未关联云项目 ID。未修改账号服务或依赖。完整配置校验成功日志存在；原报告 `Logs/Continuation-4E1-BuildResult.json`，证据 `Evidence/Continuation-4E1-Build-2026-11-11.json`，构建日志 `Logs/Continuation-4E1-Build.log`。
- EXE、UnityPlayer.dll、globalgamemanagers、level0、UnityARPG.Runtime.dll、Mono 原生库六个关键文件均存在且非空；三份原生 PE Machine 为 0x8664，未包含 UnityARPG 测试程序集。记录版本 GUID 及关键哈希用于下一段对应，不把文件检查当作启动验收。
- Assets/Packages/ProjectSettings 共 248 文件，仅 FirstDeliveryBuild.cs 改变，其余 247 文件哈希一致，无增删；运行时、全部测试、场景、参数、输入、动画、Prefab、.meta、依赖和设置保持。实际构建完成编译，本段不重跑未修改的 151 项 Play Mode，保留 4D 证据，没有 Git 提交。
- 更新 README 新入口、概览、架构、决策和测试记录。停在 4E1，尚未启动新程序、采集截图或测量实际 FPS；人工手感和焦点仍待反馈。下一段为 4E2 独立运行验证，旧 3D2 运行数据仅作历史记录。

## 2026-11-16：UI0 后续顺序与界面范围调整

- 用户要求先完成 UI 菜单、继续分段，并明确选择菜单加基础战斗 HUD。更新顺序为 UI 交付 → 战意与架势 → 两个法术 → 毕业展示与最终交付；既有战斗与续势保持。
- 在 ProjectOverview 拆成 UI1 主菜单、UI2 暂停、UI3 设置、UI4 HUD、UI5 死亡界面、UI6 联合回归与构建、UI7 实际运行。每段验证留档后停止，下一次实施从 UI1 开始。本轮只有规划，没有创建 UI、场景或行为脚本。
- 原 4E2 取消/续势独立运行验证保留并纳入 UI7；4E1 构建成功及 4D 的 151 项历史通过记录保持原范围，未新增运行或性能结论。
- 核对实际 InputReader、相机灵敏度、重置入口、场景和依赖：已有 uGUI 2.0.0；暂停需区分 GameplayDeactivated 中断，防止菜单点击、R 和回焦绕过控制。记录新启动场景、HUD 数据来源和暂停/蓄力语义的实施约束。
- 更新 README、项目概览、设计决策和本日志；按用户此次顺序授权，仅同步 AGENTS 的后续路线一条，其他长期规范保留。仅做文档与资源静态核对，不运行 Unity、自动化测试或构建，不创建 Git 提交。UI1–UI7 均待实施。
- 静态核对：Assets 221、Packages 2、ProjectSettings 25，共 248 个文件的路径与内容聚合 SHA-256 前后一致；五份修改文档保持 UTF-8 无 BOM、LF 换行，本地 Markdown 链接目标存在，七段计划齐全。没有将这些检查记作 UI 功能测试。

## 2026-11-16：UI1 主菜单与场景进出

- 实现 MainMenuController、MainMenuSetup、MenuControls 和 MainMenu 场景：开始练习、操作说明、退出、鼠标/方向键/Enter 与说明页 Esc 返回。操作说明读取 PlayerControls，未改原绑定；字体运行时读取本机中文字体，未新增第三方包或字体文件。
- 新场景通过 Editor API 保存并重载。初次安装因切场卸载未挂接输入资产出现空引用；调整加载顺序，并显式修复本轮新场景的空引用，保留 GUID/.meta。按真实截图修正刀刃/刀柄对齐，重复安装只校验。
- PlayerInputReader 仅调整启动捕获为先过滤鼠标，防止菜单切场后按住右键引发蓄力。Runtime 与测试程序集引用已有 UnityEngine.UI。Build Settings 增加 MainMenu 为启动场景并保留原条目；新增双场景构建入口，旧灰盒入口兼容，本段未执行构建。
- 新增六组 MainMenuTests。首次完整运行在截图后输入检查期间停止 Play Mode，退出 3、无完整 XML；补充截图状态恢复与点击位置检查。定向复测 5/6，通过项包括两次进出场和输入清理；未通过项为 Ctrl 与 Left Control 显示名称差异，同时改进鼠标显示名称。没有删改原 151 项测试。
- 最终完整 **157/157 通过，0 失败、0 跳过，Unity 退出 0**，XML 为 `Evidence/MainMenu-UI1-PlayMode-2026-11-16.xml`；定向失败记录保留。真实编辑器渲染图在 `Evidence/MainMenu-UI1-Editor-2026-11-16`，仅证明菜单画面，不是实体键鼠、独立 Player 或 FPS 测量。
- 相比段前 248 个工程资源，仅 FirstDeliveryBuild、PlayerInputReader、两份 asmdef、EditorBuildSettings 五个旧文件改变，其余 243 个旧文件哈希一致。新增 11 个文件含 Unity .meta，现为 259；无删除。重复安装 259 个文件前后哈希一致、退出 0，战斗场景、玩家 Prefab、原输入、动画、战斗参数和全部旧 .meta 保持。
- 更新 README、概览、架构、决策、测试记录与素材来源；无 Git 提交或新 Windows 包。停在 UI1，人工菜单操作和字体他机兼容性待反馈；下一段 UI2 暂停与控制切换，设置/HUD/死亡界面保持待办，4E2 仍纳入 UI7。

## 2026-11-17：UI2 暂停与 UI3 设置

- 用户追加“继续，顺便把下一步一起执行了”，授权本轮连做 UI2/3；UI4 HUD、UI5 死亡页、构建与实际 Player 验收仍留后续。
- UI2 新增 PauseMenuController、MenuResources、PauseMenuSetup；Esc 正式暂停/继续，支持重开、返回菜单、退出。PlayerInputReader 区分菜单暂停与失焦，动作/镜头守卫保留正在执行的攻击和闪避，取消蓄力与攻击缓存，R 不穿透；锁定冷却和命中闪色跟随游戏时钟。
- UI2 Editor API 安装与重载通过。首次测试因测试代码误写 ActorHealth.CurrentHealth 编译失败，修正为 Current；最终完整 165/165 通过，退出 0。原两处“预留键”测试仅移除 Escape，新的暂停测试接管该行为；其余既有覆盖保留。
- UI3 新增 GamePreferences、SettingsPanel、SettingsMenuSetup，两菜单各持有同一设置组件；保存本机灵敏度、窗口/无边框全屏与分辨率。取消不保存，默认值先进入草稿，显示变更 15 秒内确认，Esc/超时/失焦/卸载回退。相机每像素转速乘灵敏度倍率。
- UI3 首轮 172/173：新增场景交接测试固定等 8 帧，异步加载未完时取得空主菜单；改为等待实际场景路径/旧玩家销毁。最终 **173/173 通过，0 失败、0 跳过，退出 0**；失败与最终 XML 均留档，未隐藏失败。
- 两场景通过 Editor API 更新、保存、重载；重复 UI2 和 UI3 安装均退出 0，277 个 Assets/Packages/ProjectSettings 文件哈希零变化。相对开工基线修改 15 个既有文件，新增 9 个 C# 及对应 meta；既有 meta、Prefab、攻击/输入资产、Packages、ProjectSettings 均未变，没有删除资源。
- 更新 README、概览、架构、决策、测试和素材来源。当前截图来自 Editor Play Mode 的真实离屏渲染，已核对中文、控件与布局；小 GameView 的动态字体采样不等于独立程序最终显示质量。没有新 Windows 包、人工交互或性能结论，没有 Git 提交。
- 停在 UI3，下一段 UI4 基础战斗 HUD；窗口效果、独立进程重启保存、实体键鼠及原 4E2 实际运行继续保留到 UI7。

## 2026-11-17：UI4 基础战斗 HUD

- 用户“下一步”授权本段 UI4；完成玩家/锁定目标生命数值与条、目标标记、重击蓄力、续势剩余时间及简短绑定提示，暂停/设置时隐藏。死亡仍保留 0 血与 R/Esc 提示，未提前实施 UI5 死亡菜单。
- 新增 CombatHudController、CombatHudSetup 和 PlayerLocomotionTests.Hud.cs；LockableTarget 仅增加显示名，MenuResources 开放既有字体加载供 HUD 复用。HUD 在战斗和镜头更新之后只读刷新，缓存目标生命组件，不增加输入模块，不修改续势期限或战斗规则。
- Editor API 安装、保存重载及引用校验退出 0。首轮 181/181 通过；截图检查发现离屏宽高比变化造成标记偏移，UiEvidenceCapture 改为同一投影刷新 HUD、保存/还原多 Canvas 和相机状态。第一次截图工具复测 175/181，六个截图用例因发送不存在的 CanvasScaler.Update 消息失败；核对本地 uGUI 2.0.0 源码后移除该调用，使用 OnEnable/画布渲染回调恢复。
- 最终完整 **181/181 通过，0 失败/跳过，Unity 退出 0**；三轮 XML 均留档。已查看最终生命/锁定、蓄力、续势实际渲染图，标记对准目标；PNG 字体仍有偏软表现，最终清晰度和多分辨率验收留到 UI6/7。
- 重复安装退出 0，283 个 Assets/Packages/ProjectSettings 文件 SHA-256 零变化。相对本轮基线仅改五个既有文件，新增三份 C# 及对应 meta；原 meta、MainMenu、Prefab、攻击/输入资产、Packages、ProjectSettings 保持，没有资源删除或 Git 提交。
- 同步 README、概览、架构、决策、测试与素材记录。未构建或运行新 Windows 包，实体键鼠和性能未验收。停在 UI4，下一段 UI5 死亡界面与流程衔接，UI7 仍需包含原 4E2。

## 2026-11-17：UI5 死亡界面与流程衔接

- 本轮按“下一步”只实施 UI5。现有 PauseMenuController 增加死亡页，提供重开、返回主菜单和退出；共用 Canvas、EventSystem 与 MenuResources，没有额外场景或全局管理器。
- PlayerInputReader 区分死亡页和暂停输入：死亡释放光标、停 Gameplay，有焦点时允许 R 直接重开，暂停/设置仍阻断 R。UI 读取 Click/Submit 释放状态，消费死亡前旧输入；统一切场检查防止 R 与按钮重复请求。
- ActorHealth 死亡事件触发页面；原 ActorLifeState 仍负责战斗中断。死亡从暂停/设置进入时恢复原倍率并回退未确认显示预览，死亡页自身不设置零时间倍率。恢复健康、禁用/重启所有者、场景卸载均清理标志；HUD 被遮盖但生命数值仍更新。
- 新增 DeathMenuSetup 和九项 PlayerLocomotionTests.DeathMenu，用 Editor API 安装后重载校验。原 HUD 死亡测试仅把可见性预期改为死亡页覆盖，0 血验证保留。首轮完整 **190/190 通过，0 失败/跳过，退出 0**，约 92.06 秒；XML 与真实死亡页截图留档。
- 重复安装退出 0，287 个 Assets/Packages/ProjectSettings 文件哈希零变化。相对开工基线仅改七个既有文件，新增两份 C# 及对应 meta；原 meta、MainMenu、Prefab、战斗配置、输入绑定、Packages、ProjectSettings 均保留，没有 Git 提交。
- 同步项目概览、README、架构、决策、测试与来源记录。未创建新 Windows 包，未实际点击退出或完成实体键鼠验收。停在 UI5，下一段 UI6 联合回归与构建，UI7 保留实际运行及原 4E2。

## 2026-11-17：UI6 联合回归与 Windows 菜单构建

- 按“下一步”只实施 UI6。新增三项多尺寸完整流程测试，720p／1080p／1440p 各检查主菜单、说明、主菜单设置、显示确认、锁定/蓄力、续势、暂停、暂停设置和死亡共九个界面状态，生成 27 张真实 Editor 离屏图。
- 通过实际 UI 模块模拟点击和滑条拖动，核对文字边界/字形、控件命中、设置回退、暂停期间 R 隔离、续势期限不变、死亡重开和场景往返。保留原 190 项测试，完整首轮 **193/193 通过、0 失败/跳过，退出 0**，约 112.50 秒；XML 已归档。
- UiEvidenceCapture 增加可恢复的多尺寸 View 和本次证据根目录，主菜单截图入口统一接入。Canvas/文字显式刷新取代旧截图中的 CanvasScaler Update 消息。现有历史证据哈希未变。
- FirstDeliveryBuild 菜单入口增加场景清单和 UI6 标识，完整校验后生成 Windows64 Mono 开发版。报告 **Succeeded、0 错误/1 条未关联云项目 ID 警告，退出 0**；171645807 字节、构建阶段约 21.25 秒。GUID `af8985c727554e17a36959274e44b79c` 与包内一致，64 位原生文件、Mono、两场景及运行时程序集核对通过。
- 相对 287 个工程资源基线，只修改构建脚本和两份截图测试工具，新增测试分部及 meta，共 289。玩法代码、场景、Prefab、Input Actions、配置资产、既有 meta、Packages、ProjectSettings 未变；没有资源删除或 Git 提交。
- 同步 README、概览、架构、决策、测试及来源记录。未启动独立 Player，未填写实际帧率、实体键鼠或 Windows 显示/退出通过结论。本段停止，下一段 UI7 包括完整菜单流程及原 4E2 取消/续势运行诊断；如为诊断重建，按新 GUID 留档。

## 2026-11-17–18：UI7 实际运行与菜单交付收尾

- 用户在 UI6 收尾时追加“继续，顺便把下一步也完成”，因此连续执行 UI7。新增 FirstDeliveryValidation.Menu 分部和 BuildMenuValidationWindows，沿用移动/基础攻击/真实敌人采样，补充菜单、显示、续势、重开、设置重启与退出检查。
- 完整 Editor 回归 **193/193 通过、退出 0**，112.6740484 秒。之后的修正仅涉及独立诊断检查，并通过重新构建和最终 Player 全流程验证。
- 实际运行发现两处诊断假设错误：菜单相机没有 MainCamera 标签；战斗中菜单 EventSystem 暂时停用。分别修复相机查找与包含停用对象的计数，前两次失败记录/构建保留；没有为通过诊断修改玩法。
- 最终 Windows64 Mono 开发版 GUID `7d757d93bebd42d48c708d8fcf595894`，构建 0 错误/1 条未关联云项目警告、退出 0。主流程 **311 条检查通过**，含原 4E2 取消/续势和 12 次 R 重置；独立重启 **6 条检查通过**，两个进程经菜单退出、退出码均 0，错误列表为空。
- 实际攻防采样平均 29.98／59.98／119.82 FPS；无碰撞匀速两秒等效位移步行 7 米、奔跑 11 米，三档差值满足 5% 目标。仅本机短样本；实体键鼠、系统焦点和长期性能仍待人工验收。
- 两次成功运行共留 15 张真实 Player 渲染图。灵敏度从菜单保存约 2.45，下一进程确认读回后恢复原设置（原键不存在）；未触及其他偏好。主菜单/暂停/HUD/续势/死亡代表图已查看。
- 相对 UI6 资源基线仅修改 FirstDeliveryBuild、FirstDeliveryValidation 两个文件，新增 Menu 分部及 meta，共 291 个工程资源；场景、玩法代码、配置、已有 meta、Packages、ProjectSettings 和历史 Evidence 哈希保持。没有删除或 Git 提交。停在 UI7，下一步是用户试玩验收，然后另行安排战意与架势。

## 2026-12-01：通用功能优先与 G1a 按键提示基础

- 用户要求先完成通用部分，具体战斗系统需要构思讨论。已将当前路线调整为 G0–G5，暂停新的战意/架势/法术与规则设计；原型保留。同步概览、README 和 AGENTS 的后续顺序，历史结果与人工待验收项保留。
- 在尚未收到通用类别选择回复时，按已说明的推荐方向推进操作与设置的首个小段 G1a；没有一次扩展所有通用系统。
- 新增 InputBindingLabels，集中格式化鼠标、键盘、组合及多个备选绑定。PlayerInputReader 提供实际运行时绑定标签与变更版本；HUD 按版本刷新，死亡重开提示跟随运行时绑定，主菜单操作说明在绑定变化时重建。保留原序列化字段及默认 Input Actions，避免改动场景引用。
- 增加五项测试：实际 F 闪避与提示同步、重开键改为 T 后死亡提示/输入一致及重载恢复、主菜单隔离副本的修改/恢复、多绑定/未绑定、移动组合方向覆盖。测试尚未执行。
- Unity 批处理退出 **198**，日志明确无有效 Editor 许可证，未进入资源导入/Play Mode。已请求用户在 Hub 恢复许可证。两份新 C# 的 meta 尚待 Unity 自动生成；不能记为阶段验收完成。
- 复用既有 Editor 编译响应参数与已安装引用，另存到 Logs/G1aCompiler，用 Unity 随附 Roslyn 分别编译 Runtime 与 Tests，输出隔离在 Logs，最终均退出 0、无警告。首轮 CS0252 引用比较警告通过 ReferenceEquals 修正。此项不等于 Editor 编译/运行测试。
- 未升级依赖、改场景或生成新 Windows 包；改键界面、冲突处理与保存仍待 G1b。下一步恢复许可证后导入，执行完整回归并留档，之后按段继续。
- 同日用户要求继续后再次尝试 Unity 完整回归，仍退出 198，日志继续报告无有效 Editor 许可证；记录为第二次环境阻断。没有进入导入/运行，不将 G1a 标为完成，待用户恢复 Hub 许可证后继续。

### 同日许可证恢复后的 G1a 收尾

- 用户回复“已恢复”后重新执行 Unity 完整 PlayMode 回归，实际导入/编译成功，两份新脚本的 meta 由 Editor 自动生成。完整 **198/198 通过、0 失败/跳过，进程退出 0**，测试耗时 106.3744817 秒；五项新用例全部通过。本次无须修改功能源码。
- 归档 `Docs/Evidence/Common-G1a-PlayMode-2026-12-01.xml`；本轮截图单独保存在 `Common-G1a-Resumed-Editor-2026-12-01`，共 37 张，其中三种尺寸布局 27 张。已查看 1080p 操作说明、HUD 与死亡页，默认中文按键提示完整；F/T 覆盖由测试断言验证，没有将默认截图称作改键截图。
- 相对本次恢复验证前的哈希基线，仅新增两份 meta 和本轮 Evidence；已有源码、序列化资源、Packages、ProjectSettings 及历史证据未变，无删除/提交。测试日志保留此前许可证失败与本轮成功记录。
- 同步 README、概览、架构、决策与测试记录，将 G1a 标为开发及自动化验证完成。未新建 Windows 包，旧 UI7 EXE 不含 G1a；实体键鼠与人工体验仍待用户反馈。本段停止，下一步 G1b 改键界面、冲突处理、恢复默认和本机保存尚未实施；具体战斗设计继续暂缓。

## 2026-12-01：G1b1 改键草稿、保存与恢复

- 按小段推进，将 G1b 拆成数据基础 G1b1 和页面交互 G1b2。本轮新增 BindingSettingsDraft、BindingPreferences：12 项配置、草稿取消/默认、冲突与损坏数据校验、独立本机存储、版本通知；默认键位和战斗规则保持。
- PlayerInputReader 在自己的动作副本应用保存值，MainMenuController 增加独立说明副本；保存后同步，停用期间的更新在再次启用时补读。应用时保留动作启停，清空角色输入快照，不解除暂停；HUD/死亡页沿用既有提示版本刷新。
- 新增 27 个用例，完整首轮 **223/225**：一个用例错误地把显示名 rightControl 当成有效路径别名，按包源码改为真实 AltGr；另一用例第二次载入菜单后的合成鼠标点击未打开说明页，复测改为键盘导航并明确断言可见。首轮 XML/截图保留；同位置鼠标重复载入路径仍列 G1b2 待查，未修改生产输入规则以规避测试。
- 完整复测 **225/225 通过、0 失败/跳过，退出 0**，117.5795945 秒。结果见 `Common-G1b1-Final-PlayMode-2026-12-01.xml`，最终 40 张 Editor 渲染图独立归档；已查看保存后操作说明、F 闪避 HUD、T 死亡重开提示。模拟输入实际验证旧键失效、新键有效、暂停/恢复、按住攻击键、禁用再启用和重开保持配置。
- 相对 295 个资源基线，新增 4 份 C# 及 Unity 生成的 meta，修改两份运行脚本与两份测试文件，共 303；场景、Prefab、Input Actions、Packages、ProjectSettings、已有 meta 和历史 Evidence 哈希不变，无删除或 Git 提交。测试只临时使用本功能偏好键，结束恢复原值。
- G1b1 开发和自动化验证完成，本段停止。没有改键页面、交互捕获、新 Windows 构建、跨进程改键验收或性能测量；下一步 G1b2，具体战斗设计继续暂缓。

## 2026-12-01：G1b2 改键页面与输入捕获

- 已在主菜单/暂停菜单的“设置 → 按键设置”接入 12 项配置、冲突提示、草稿返回、默认恢复与应用保存。BindingSettingsPanel 处理旧键释放、按钮捕获及新键释放；Esc、失焦、10 秒超时取消，死亡/禁用/卸载释放监听。捕获期间暂停 UI 模块，不使菜单输入穿透为操作确认。
- 新增 BindingSettingsSetup，通过 Unity API 保存两个场景、重载校验，重复入口只读验证通过；原设置的显示确认与取消流程保留。InputBindingLabels 共享路径/侧键格式化，FirstDeliveryBuild 增加改键引用预检，没有执行 Windows 构建。
- 独立复现 G1b1 遗留鼠标问题：第二次载入时 Point=(0,0)，鼠标实际位置非零，1 项失败。MenuResources 的 UI Point 副本开启初始状态读取后，重复三次同位置鼠标点击及原保存/切场路径通过；撤去原测试的键盘绕行，失败证据保留。
- 首次完整回归 **235/235**，补充较长键名页面/HUD/说明三尺寸用例后，最终 **236/236 通过、0 失败/跳过、退出 0**，120.3781885 秒。最终归档 63 张真实 Editor 渲染图，含改键尺寸图、冲突与长键名；已查看代表图。实体输入、新进程读取和 Windows 运行仍未验证。
- 资源 303 → 311：新增运行页面、Editor 安装器及两份测试分部和 meta；修改两个场景及相关 UI/提示/构建/测试文件。场景每份新增 277 个序列化对象；既有战斗对象无变化。Unity 保存同时将 11 个旧 Label 的 anchoredPosition.y 从 -0 规范成 0，以及两个关闭 BestFit 的标题 MaxSize 从 40 校正为当前字号 64；通过重构候选文本与原对象哈希逐一匹配确认，没有推断覆盖用户布局。既有 meta、Prefab、Input Actions、Packages、ProjectSettings 和历史 Evidence 保持，无删除或提交。
- 本段完成并停止。可以直接在 Editor 试玩改键；旧 UI7 EXE 不包含这些改动。下一步 G2 场景流程，具体战斗设计继续暂缓。

## 2026-12-01：G2 共用场景加载与失败恢复

- 新增 Core/SceneTransition，统一开始、重开与返回的请求校验和进行中状态。MainMenuController、PauseMenuController、CombatSandboxReset 仅在取得有效加载操作后关闭旧输入；重开通过局部开始/失败事件通知界面。复用已有菜单显示加载提示，拦截重复请求，快捷重开申请失败时打开暂停页供恢复或重试。
- 新增 SceneTransitionTests、MainMenuTests.SceneFlow、PlayerLocomotionTests.SceneFlow，共 11 项用例。失败边界以作用域委托模拟，不改场景或 Build Settings；成功流程仍真实切场，延后激活用于验证加载中输入与防重复。
- 首轮完整 **244/247，退出 2**，三项新用例错误地从玩家查找独立 CombatSandboxReset，发生测试空引用；原 236 项全部通过。确认场景安装器创建独立重置根对象后，仅修正三处测试查找，首轮 XML 和 66 张渲染图保留。
- 完整复测 **247/247 通过、0 失败/跳过、退出 0**，123.170924 秒。最终 68 张真实 Editor 离屏渲染图独立归档，含 5 张 G2 主菜单/暂停/死亡失败与加载画面；查看代表图确认文字可读。没有把模拟加载故障称为真实文件损坏测试。
- 资源数 311 → 320：新增 4 份 C#、对应 meta 及 Core 目录 meta，均由 Unity 生成 meta；既有资源仅修改上述三个运行脚本。场景、Prefab、Input Actions、Packages、ProjectSettings、既有 meta 与历史 Evidence 哈希不变，无删除或 Git 提交。
- 本段开发与自动化验证完成并停止，下一步 G3 基础音频。实体键鼠、系统焦点、Windows 新包和长期性能未验证；异步加载挂起的取消恢复未实现。具体战斗规则继续待设计讨论。

## 2026-12-01：G3a 菜单提示音与输出验证

- 将 G3 拆成提示音 G3a 和音量/静音/保存 G3b，本轮完成前者。MenuAudioSetup 确定性合成 90 ms 确认音、100 ms 返回音，导入 PCM WAV 并通过 Editor API 接入两场景；未引入第三方素材或插件，来源记录在 AssetSources。
- 新增 MenuAudioFeedback；MenuResources 在按钮行为前绑定提示监听，MainMenuController/PauseMenuController 提供输入许可和 Esc 返回、失焦停止。每个菜单单个 2D 音源，暂停可播、重复操作不叠加声道、子页关闭不切断、卸载退订。FirstDeliveryBuild 增加菜单音频引用预检，没有构建新包。
- 首次安装因 AudioImporter.preloadAudioData 在本机 Unity 6 中废弃而编译退出 1；按诊断移至 defaultSampleSettings.preloadAudioData 后安装、保存/重载与重复校验均退出 0。保留首次和成功日志。
- 新增 5 项 PlayMode 测试。首轮完整 **251/252，退出 2**，失败项为 AudioRenderer.GetSampleCountForCaptureFrame 返回 0；其他菜单行为及原 247 项通过。改用固定 1024 帧采样块直接调用 Render，专项 **1/1，退出 0**；最终完整 **252/252、0 失败/跳过、退出 0**，126.8882995 秒。实际立体声混音峰值 0.093308，未修改音源来满足断言；设备试听仍未完成。
- 三份 XML 独立留档，两轮完整回归各 68 张既有界面渲染图保留；这些图片不作为声音证据。声音来源文件、PCM 检查、音频请求及实际混音测量分别记录。
- 资源总数 320 → 333：新增四份脚本及 meta、Audio 目录 meta、两份 WAV 及 meta；修改四份既有源码和两个场景。每场景新增 4 个序列化对象、菜单根新增组件和子节点引用；另各 16 个 Label 的 -0 规范成 0、一个 BestFit 关闭标题的 MaxSize 从 40 规范为字号 60，逐对象文本比较确认无其他改变。其余 287 个 Assets 文件、Packages、ProjectSettings 及 545 份历史 Evidence 哈希保持，无删除或 Git 提交。
- G3a 开发与自动化验证完成并停止。下一步 G3b 游戏内音量、静音与本机保存；目前仅 Inspector 初始音量，系统设备试听、实体切窗、新 Windows 包和长期性能仍待验证，具体战斗设计继续暂缓。

## 2026-12-19 G3b 主音量、静音与试听

- 偏好与回滚。GamePreferences 在现有本机记录中增加音量百分比和静音字段，兼容旧值及零音量。SettingsPanel 管理实时试听和应用，取消时恢复最近一次已应用值，混合显示变更沿用原有确认事务。
- 菜单接入。AudioSettingsSetup 通过 Editor API 给 MainMenu 和 CombatSandbox 的设置页添加同一组控件，试听沿用 G3a 确认音。两个场景保存、重载和构建前引用检查已接入。
- 验证与验收。完整 PlayMode 256/256 通过，覆盖旧记录、取消、显示回滚、保存后跨场景读取、试听音量与静音。设备试听和独立进程重启读回待人工验证。本段留档停止，G4 待确认表现资源来源。[测试结果](Evidence/Audio-G3b-PlayMode-2026-12-19.xml)

## 2026-12-27 C0 核心战斗设计与开发路线

- 整理六轮确认内容，新增 [CombatDesign](CombatDesign.md)。训练选项、警戒接战、HUD 与伤害数字、R 治疗、失焦暂停、JSON/CSV 和分难度记录纳入对局验收。
- 更新 [ProjectOverview](ProjectOverview.md#开发路线)、README、Architecture 和 DesignDecisions。记录三段转四段、重开改键、同时命中迁移风险，列出模块职责、参数快照、诊断入口及 C1–C11 的交付依赖。G4 资源与 G5 通用验收继续跟踪。
- 静态核对工程入口、学校任务书、文档链接、表格、阶段编号与 V01–V13 验收场景。此段仅交付文档，未运行 Unity、构建或试玩。既有基线仍为 G3b Editor 与 UI7 Windows。下一小段建议 C1 验证一个参数的读取、回退与重载。

## 2026-12-27 C1a 第一段轻击伤害配置

- 将 C1 拆为 a–e，C1a 分为读取、接线、专项与全量留档四个恢复节点。下一段从 [C1b](ProjectOverview.md#续做检查点) 接续。
- PlayerAttackConfig.cs 读取 StreamingAssets/Config/PlayerAttack.json，PlayerAttackController 在开局读取并通过 ResolveDamage 取值。使用 null 继承资产，坏文件沿用最近有效配置，原始招式无需写回。Unity 导入生成新增 .meta。
- PlayerAttackConfigTests.cs 使用临时配置和真实场景重开验证生效范围。专项 10/10，最终 [PlayMode 266/266](Evidence/Combat-C1a-Full-2026-12-27.xml)。Windows 独立包与手动试玩待验收。Unity 批处理期间的设置文件时间戳观察见 TestRecords。

## 2026-12-27 C1b 五招独立伤害配置

- 扩展 PlayerAttack.json、PlayerAttackConfig 和 PlayerAttackController。轻击按三段索引选择，普通突刺与蓄满突刺按最终 AttackKind 区分。沿用 v1 旧文件，缺项继承，任一非法字段整份回退。
- PlayerAttackConfigTests 新增五次实际命中及跨招式错误恢复测试。[专项 12/12](Evidence/Combat-C1b-Tests-2026-12-27.xml)，[完整 PlayMode 268/268](Evidence/Combat-C1b-Full-2026-12-27.xml)。哈希核对见 TestRecords。独立包验证留至 C1e。下一段 C1c 先梳理时序与取消的消费者。

## 2026-12-27 C1c 攻击时序与闪避取消

- PlayerAttack.json 和 PlayerAttackConfig.cs 扩展五招 v1 字段。AttackDefinition.cs 提供只读 AttackTiming，PlayerAttackController 在每次出招时合并资产和配置。动画与闪避沿用现有接口，诊断脚本及连段测试的等待条件改读实际时序。
- PlayerAttackConfigTests 覆盖阶段边界、动画采样、取消、连段、重开及错误回退。[专项 21/21](Evidence/Combat-C1c-Tests-2026-12-27.xml)，[完整 PlayMode 277/277](Evidence/Combat-C1c-Full-2026-12-27.xml)。[调参说明](../README.md)列出默认值和操作示例。独立包与实体试玩待验证。下一段 C1d 先核对闪避与续势。

## 2026-12-27 C1d 闪避、续势与原地敌人配置

- 新增 PlayerDodge.json 与 EnemyAttack.json。CombatConfigFile<T> 统一三份 v1 文件的读入与单文件回退。PlayerDodgeController 和 PlayerAttackController 共用续势覆盖，EnemyAttackController 的命中、动画、调试框和诊断等待使用有效参数。原场景和资产默认值保留。
- [闪避专项 66/66](Evidence/Combat-C1d-Dodge-2026-12-27.xml)。敌人测试首轮在错误的节点查找 Animator，改用表现组件定位后[复测 51/51](Evidence/Combat-C1d-Enemy-Retest-2026-12-27.xml)。[完整 PlayMode 282/282](Evidence/Combat-C1d-Full-2026-12-27.xml)。[调参说明](../README.md)及测试记录已更新。下段 C1e 处理整组发布、版本摘要和 Windows 独立包，实体体验仍待验收。

## 2026-12-27 C1e 整组配置、Windows 构建与独立验证

- CombatConfigLoader 在玩家初始化时一次校验三份文件，攻击、闪避和敌人读取同一局的 CombatConfigSnapshot。兼容 v1 旧格式，支持可选 revision 与内容摘要。任一失败整组回退，修复后重开更新。
- 扩展 FirstDeliveryBuild 和 FirstDeliveryValidation，增加 [PowerShell 验证脚本](../Tools/Verify-CombatConfig.ps1)。游戏在运行中由外部改值，脚本仅操作新包的副本。
- [专项 28/28](Evidence/Combat-C1e-Tests-2026-12-27.xml)，[完整 284/284](Evidence/Combat-C1e-Full-2026-12-27.xml)，[Windows 开发包 50 项通过](Evidence/Combat-C1e-880b6f33ba4848f0a82e1ada47359d5a-20261227-201322-491/PlayerRun.json)。构建 0 错误、1 条云服务警告。原 282 项保留，V13 现有灰盒范围通过。实体手感待验收，下一段 C2a 梳理动作许可和中断的现有行为。

## 2026-12-27 C2a 原动作许可与中断基线

- 新增 PlayerActionRules，调整 PlayerAttackController、PlayerDodgeController 和 PlayerHitReaction。同帧先尝试合法闪避，再考虑重击、轻击。拒绝闪避保留正常攻击和缓存，直接取消入口也检查移动条件。闪避方向仍使用本帧镜头。受击后由各组件监听成功命中并清理自身状态。
- 新增 PlayerLocomotionTests.ActionPermissions，四项先在原运行逻辑验证，再补直接取消保护。[调整前 108/108](Evidence/Combat-C2a-Before-2026-12-27.xml)，[调整后 109/109](Evidence/Combat-C2a-After-2026-12-27.xml)，[完整回归 289/289](Evidence/Combat-C2a-Full-2026-12-27.xml)。操作和调参默认值不变。本段未构建 Windows 包或进行人工手感验收，下一段 C2b 验证双键输入和单键兼容。

## 2026-12-27 至 28 日 C2b 轻重击组合与单键兼容

- PlayerInputReader 记录改键后的按下与松开事件时刻。新增 AttackChordResolver 和 IAttackChordHandler，接入 PlayerActionRules、PlayerAttackController。仅在派生窗口内等第二键，组合消费一次，未配对则按原有单键规则处理。PlayerAttackConfig 和 PlayerAttack.json 新增可选 chordWindowMs，默认 70 毫秒。
- [首轮 67/68](Evidence/Combat-C2b-Tests-2026-12-27.xml) 暴露模拟步长下重击等待超时问题。改用对局时间控制超时及蓄力补偿，[复测 69/69](Evidence/Combat-C2b-Retest-2026-12-27.xml)。再隔离组合松开与同帧重按，补测中途改键。[最终专项 71/71](Evidence/Combat-C2b-Final-2026-12-27.xml)，[完整回归 298/298](Evidence/Combat-C2b-Full-2026-12-27.xml)。
- PlayerLocomotionTests.AttackChord 中的测试接收方只记录调用。灰盒暂未接入派生招式，Windows 包仍为 C1e，实体手感待验。下一段 C2c 核对前摇方向和闪避取消时序，再接方向修正与闪避短缓存。

## 2026-12-28 C2c 前摇方向与闪避短缓存

- PlayerAttackController 传递前摇有效时间，PlayerMotor 处理方向与限角。PlayerActionRules 和 PlayerDodgeController 仅在即将解除的限制下暂存闪避，复核通过才取消攻击。玩家攻击与闪避 JSON 可逐招调角度、按秒调缓存。
- [专项 26/26](Evidence/Combat-C2c-Tests-2026-12-28.xml) 后[全量 303/305](Evidence/Combat-C2c-Full-2026-12-28.xml)。两项旧测试持续右移却假设方向固定。保留落地连段位移和转角检查，正面三连改为持续前推，另测转向后突刺落空。[专项复测 29/29](Evidence/Combat-C2c-Retest-2026-12-28.xml)，[完整复测 306/306](Evidence/Combat-C2c-FullRetest-2026-12-28.xml)。独立程序仍为 C1e，实机转向与输入手感待验。下一段 C3a 接入体力。

## 2026-12-28 C3a 体力、透支和恢复

- 新增 Player.json、PlayerStamina，PlayerAttackController 与 PlayerDodgeController 在提交动作时扣费，PlayerMotor 推进恢复和奔跑消耗。CombatHudController 显示非负体力。CombatConfigLoader 和 Verify-CombatConfig.ps1 调整为四文件。脚本通过 PowerShell 语法检查，未随独立包执行。
- 暂停助手恢复为 60 Hz 后改按经过时间验证偿债，三组突刺测试改为独立重置并核对每组扣费 52 点。[专项复测 33/33](Evidence/Combat-C3a-Retest-2026-12-28.xml)，[全量复测 313/313](Evidence/Combat-C3a-FullRetest-2026-12-28.xml)，[体力 HUD](Evidence/Combat-C3a-FullRetest-2026-12-28-Editor/Stamina/ChargedThrust.png)。下一段 C3b 防御输入、格挡与破防。

## 2026-12-28 C3b 防御键、格挡和破防

- 在 PlayerControls 中追加 Defense。原动作与绑定保持，旧存档冲突显示防御未绑定。扩展改键页、帮助及 HUD，原测试中空闲键改用 J。Unity 批量改写命令的审批服务断连，命令未执行。采用局部增量编辑后按原始 JSON 核对，最终通过 Unity 导入。
- 新增 PlayerDefense、Defense.json，接入动作许可、敌人判定、DamageReceiver、PlayerStamina 与 PlayerHitReaction。灰盒复用举刀准备段。调参脚本现支持五份文件，已通过语法检查。[输入 69/69](Evidence/Combat-C3b-Input-2026-12-28.xml)，[专项 61/61](Evidence/Combat-C3b-Tests-2026-12-28.xml)，[完整 323/323](Evidence/Combat-C3b-Full-2026-12-28.xml)。下一段 C3c 弹反。

## 2026-12-28 C3c 弹反与续势

PlayerDefense、ComboContext、DamageReceiver 与 HUD 接入短按弹反。失败有冷却，成功可立即重按，实际恢复体力并刷新仍有效的下一刀。Defense.json 配置窗口、冷却、体力与续势。新增 PlayerLocomotionTests.Parry。[专项 47/47](Evidence/Combat-C3c-Tests-2026-12-28.xml)，[完整 330/330](Evidence/Combat-C3c-Full-2026-12-28.xml)。战意和架势尚待 C5、C4 接入，未替代真实数值。下一段 C4a 命中采集。

## 2026-12-28 C4a 近战命中采集

新增 MeleeHitCollector 和 MeleeContact，供 PlayerAttackController、EnemyAttackController 共用。隔离查询、受击者去重与提交，增加本地攻击编号和命中时刻。C4a 仍保留双方原有判定顺序。[专项 45/45](Evidence/Combat-C4a-Tests-2026-12-28.xml)，[完整 334/334](Evidence/Combat-C4a-Full-2026-12-28.xml)。下一段 C4b 将按时间提交。

## 2026-12-28 C4b 先后命中与同归于尽

新增 MeleeExchange，先收集双方候选再分时提交。ActorHealth、DamageReceiver 分离血量变化与事件通知，PauseMenuController 按结果显示同归于尽。练习场保留击败中央敌人后继续操作。[专项 66/66](Evidence/Combat-C4b-Tests-2026-12-28.xml)，[完整 339/339](Evidence/Combat-C4b-Full-2026-12-28.xml)。下一段 C4c 冲击、抗打断和架势。

## 2026-12-28 C4c 敌人架势与抗打断

新增 AttackImpact、EnemyPosture，修订双方攻击控制器、DamageReceiver、受击反应和 HUD。用命中时刻判断招式保护，将受伤与中断分开，避免抗打断把实际伤害一起挡掉。中央对手先按普通难度 250 点架势调试。专项 54/54、全量 345/345。新脚本元数据由 Unity 导入，场景、原资产及工程配置未改。处决与正式表现待后续。

## 2026-12-28 C5a 四段太刀

KatanaComboSetup 用 Editor API 接入四个武器片段和第四刀资源。PlayerAttackController、PlayerAttackConfig 与 PlayerMotor 共同处理连段、收费、窗口和生效段地面踏步。更新调参表和 FirstDeliveryValidation.Combat 的六击预期，靶子满血 100，强化突刺前单独刷新靶子以测出全额伤害。PlayMode 350/350，独立程序六击探针未运行。

## 2026-12-28 C5b 战意与 Windows 验证

新增 FightingSpirit、六文件快照校验、三格 HUD 及测试。MeleeHitCollector 只上报实际接受的接触，PlayerAttackController 在连段推进前锁存续势资格，PlayerDefense 在成功时发放弹反奖励。重开清统计，死亡只清余额。配置探针已支持独立副本改战意、故意混版、恢复并打完四刀。Editor 358/358，Windows 70 项通过。尚无敌方格挡动作或玩家派生支出入口。

## 2026-12-28 C5c 一格战意派生

TechniqueWindow 负责前置时限。ComboContext 暂存追风续刀，PlayerAttackController 与 PlayerStamina 共用出招和收费，KatanaTechniqueSetup 只追加两套招式与武器动画。新增 7 项用例，旧测试按组合等待和单键提交的区别修订。Editor 365/365。默认值为首轮调试选择，C5b 独立包未包含本段。

## 2026-12-28 C5d 纳刀与拔刀

新增 KatanaStance 和 KatanaStanceSetup。左胯准备、慢走、维持体力、闪避退出和拔刀斩沿用原输入、运动和伤害链。新增 8 项纳刀验证及 1 项派生边界验证。将闪避冷却和同长派生窗口改为一致的双精度对局时钟。Editor 374/374。重击居合由 C5e 接入。

## 2026-12-28 C5e 三级居合

接通收刀后重击、全额扣费、限时识破、反击保护、有限追击和失败斩。主要文件为 [IaiCounter](../Assets/_Game/Scripts/Combat/IaiCounter.cs)、[MeleeExchange](../Assets/_Game/Scripts/Combat/MeleeExchange.cs)、[IaiSetup](../Assets/_Game/Editor/IaiSetup.cs) 及 [专项用例](../Assets/_Game/Tests/PlayMode/PlayerLocomotionTests.Iai.cs)。Editor 资产安装校验通过，场景只增加 iaiSlash 引用。大帧先判来击再踏步，离屏刀光不明显的问题改用实际采样点列绘制。最终 PlayMode 381/381，独立程序 77/77。未接入人体骨架、投技和处决，动作手感与可读性仍待人工验收。

## 2026-12-28 至 29 日 G4a 主角骨架与蒙皮

用户提供试用武士 v1.1.1。首次工具编译遇到 PackageInfo 类型重名，收到原包后改用武士预制体直接验证，未导入 Cinemachine 样例。命令行导包返回成功但无资源落盘，改用[筛选工具](../Tools/Prepare-SamuraiTrial.py)保留原包文件与引用，Editor 在校验摘要和 GUID 后导入。已验证骨架、四肢蒙皮与复位、材质引用及原包跑步和拔刀。[全量 383/383](Evidence/Combat-G4a-Full-2026-12-29.xml)。默认练习场和 Windows 版未替换角色，下一段 G4b 验证武器挂点和换模适配。

## 2026-12-29 G4b–G4d 主角持刀与实战回归

[KatanaRigSetup](../Assets/_Game/Editor/KatanaRigSetup.cs) 生成独立太刀、腰鞘和材质。[KatanaRig](../Assets/_Game/Scripts/Player/KatanaRig.cs) 求解双手与全身骨骼。[KatanaMotion](../Assets/_Game/Scripts/Player/KatanaMotion.cs) 按实际位移和战斗时钟接入走跑、首刀、纳刀、拔刀和一闪。练习场默认显示试用武士，保留灰盒入口。未改战斗参数与根节点运动。

腰间握刀首次超出臂长，加入锁骨和躯干联动。行进时的目标误差改用局部坐标测量。初测临时相机干扰主视图取证，显式指定主相机后重新跑完整测试。Windows 距离验证改在加速结束后取样。[最终 PlayMode](Evidence/Combat-G4d-FullRetest-2026-12-29.xml) 387/387，[Windows 双模式](Evidence/Combat-G4d-3aa85e3ba8044582bf26a4a08ece397a-20261229-015028-523/FileChecks.json)七处取样一致。保留[人工核对步骤](TestRecords.md#武士动作人工验收)。试用外观、非代表招式过渡、衣物穿插和实际手感仍需复核。当前停止在 G4d，未进入 C6a。

## 2026-12-29 C6a 药剂、旧按键迁移与 Windows 验证

通过 Unity 输入 API 将 R 改为独立喝药动作，保留其他动作与绑定标识，移除战斗及死亡快捷重开。新增 [PlayerHealing](../Assets/_Game/Scripts/Combat/PlayerHealing.cs) 和 [独立配置](../Assets/StreamingAssets/Config/Healing.json)，接入受击时间轴、慢走、右手持刀左手喝药姿态及左下 HUD。旧重开用例改从菜单或菜单使用的重开入口执行。迁移首轮因输入脚本缺少闭合括号编译失败，修正后专项 62/62，药剂与动作 14/14，[全量 394/394](Evidence/Combat-C6a-Full-2026-12-29.xml)。[Windows 独立复测](Evidence/Combat-C6a-30b03e8c82804dc4834145047b9fda76-20261229-030338-278/FileChecks.json)和真实进程重启回读通过。[下一节点](ProjectOverview.md#续做检查点)为 C6b，系统切窗与实体操作尚未验收。

## 2026-12-29 · C6b 失焦暂停与手动恢复

[PlayerInputReader](../Assets/_Game/Scripts/Input/PlayerInputReader.cs) 区分失焦与强制中断，[PauseMenuController](../Assets/_Game/Scripts/UI/PauseMenuController.cs) 接管原页面和倍率。保留动作进度、续势和已获得的派生窗口，清理尚未执行的请求。恢复时按实际绑定等待旧键释放，失焦仍停止移动并解锁。

首轮专项误将暂停恢复放入初始化，修复后再校正旧方向键、碰撞位移与居合配置三处测试。最终 [PlayMode 398/398](Evidence/Combat-C6b-Full-2026-12-29.xml)。Windows 骨架及灰盒各通过 136 条主流程和 17 条重启检查，七处动作取样一致。[验证与手测步骤](TestRecords.md#失焦暂停与恢复验收)已归档。真实系统切窗、操作手感待人工确认。[下一节点](ProjectOverview.md#续做检查点)为 C7a 首领警戒与接近。

## 2026-12-29 · C7a 首领警戒、接近与停步

用 [BossApproach](../Assets/_Game/Scripts/Enemy/BossApproach.cs) 管理单次接战、时钟与站位，[BossMotor](../Assets/_Game/Scripts/Enemy/BossMotor.cs) 处理平地转向、胶囊扫掠和落点。[敌人配置](../Assets/StreamingAssets/Config/EnemyAttack.json) 的 bossApproach 默认关闭。Windows 在同一构建目录生成 [BossPreview.cmd](../Builds/Windows/UnityARPG-20261229-043124-394/BossPreview.cmd)，试玩复用中央敌人的单击和受击结算。保留原练习入口及既有场景引用。

九项首领用例通过。首轮全量 1440p 死亡页退出按钮射线检查失败，未经改动的对照复测 12/12，[全量复测 407/407](Evidence/Combat-C7a-FullRetest-2026-12-29.xml)。两种 Windows 外观各通过 137 条主流程和 35 条重启验证，[证据与待验收项](TestRecords.md#首领警戒与接近验收)已归档。下一节点 C7b 接第一套连招与收招。

## 2026-12-29 · C7b 首领横断与回锋

[BossCombo](../Assets/_Game/Scripts/Enemy/BossCombo.cs) 负责检查一次距离、朝向和遮挡，原敌人攻击控制器继续推进与提交近战命中。[BossBladeMotion](../Assets/_Game/Scripts/Enemy/BossBladeMotion.cs) 驱动灰盒刀柄。[EnemyAttack.json](../Assets/StreamingAssets/Config/EnemyAttack.json) 增加两刀时序、范围、伤害与接续配置。保留原地练习和 C7a 单击对照。

首次专项遇到两处帧边界取样问题，复测 24/24。新增居合中断后 [PlayMode 418/418](Evidence/Combat-C7b-Full-2026-12-29.xml)。独立版首次检查退远时将收招与重新接近混在同一帧，改为逐帧检查攻击位移并另验收招后接近。骨架和灰盒均通过 137 条主流程及 48 条重启检查。[验收与证据](TestRecords.md#横断与回锋验收)已保存。人工节奏待反馈，下一步为 C7c 首领格挡、后撤和反击。

## 2026-12-29 · C7c 首领防守、反击与后撤

新增 [BossDefense](../Assets/_Game/Scripts/Enemy/BossDefense.cs) 和 [防守参数](../Assets/StreamingAssets/Config/EnemyAttack.json)。正常收招后判断是否举剑，格挡由 DamageReceiver 按接触时刻结算，复用半额战意和削势。受力后再检查能否反击，落空则沿原朝向后撤。反击复用出招序号、命中去重和打断，撤步复用原胶囊扫掠。

首次构建的近身横剑被主角头部遮挡，已调整 BossBladeMotion 并重新构建。PlayMode 427/427，最后的姿势调整后专项 31/31。两种玩家外观在 Windows 独立副本均通过 137 + 60 项。详见[实测与截图](TestRecords.md#首领防守与反击验收)。未改场景、Prefab、输入、包或项目设置。首领仍是灰盒，等待人工验证节奏。下一段 C7d 第一阶段分支。

## 2026-12-29 · C7d 首领第一阶段分支

新增 [BossFirstPhase](../Assets/_Game/Scripts/Enemy/BossFirstPhase.cs) 和 [BossBranchesConfig](../Assets/_Game/Scripts/Enemy/BossBranchesConfig.cs)，保留 [EnemyAttack.json](../Assets/StreamingAssets/Config/EnemyAttack.json) 七文件配置流程。回锋后可收招或进入裂地、沉锋、回天、贯阵、崩肩、坠山。独立起手、三击上限、冷却、可复现选招和各招刀路已接入。BossMotor 处理推进与落地，崩肩击退经受击组件交给 PlayerMotor。场景、Prefab、输入、包和项目设置保持原样。

首轮专项发现关闭分支时显式接续时刻漏校验，已修复。专项 44/44，完整 PlayMode 438/438。独立版首次模拟退远后背对首领，增加中键锁定与朝向检查后，两种外观均通过 137 + 71 项。[验收与截图](TestRecords.md#首领第一阶段分支验收)已归档。首领仍是灰盒，锁定时剑尖与 HUD 边缘存在重合。下一段 C8a 破势与处决。

## 2026-12-29 G4e 首领骨架与双手剑

核对用户提供的 KayKit 两包 CC0 许可，按需导入 9 个文件。BossRigProfile 管理可替换外观，BossRig 采样动作，BossSwordGrip 按剑柄校正两臂。修复暂停当帧位移、格挡遮挡和独立版缺 Animator。完整 PlayMode 441/441 在 Windows 修复之前完成，最终 Windows 骨架与灰盒各 137 + 73 项通过。[记录与人工待验](TestRecords.md#首领骨架与握剑验收)。后续集中验证 C8a 和最后的 Animator 断言。

## 2026-12-29 C8a 破势与正面处决

ExecutionAction 将正面条件和界面提示统一。有效轻击接近、突刺、停顿和拔刀，PlayerMotor 单独控制位移，MeleeExchange 提交一次伤害。已按合并验证节奏检查[处决和骨架](TestRecords.md#正面处决验收)。后续 Windows、灰盒和整体回归合并进行。

## 2026-12-30 C8b–C8c 擒身摔击与半血转换

贴身选招加入独立冷却的投技，复用真实胶囊和时序。早期画面中头部重叠、倒地接近底栏，已增加间距并调整交互镜头。首领专用生命、觉醒和第二阶段标识已接入，普通靶保留原生命。见[合并验收](TestRecords.md#投技与半血转换验收)。

## 2026-12-30 C8d–C8e 双阶段首领试玩

BossSecondPhase 接入狂刃、妖威裂地、血月和天陨。BossTactics 读取三档参数，根据可见动作作有限调权。修正验证中对喝药时长和练习靶生命的固定假设。[交付记录](TestRecords.md#双阶段首领交付验证)保留首轮与复测。下一步进入 C9 训练与挑战。

## 2026-12-30 C9a–C9d 训练与挑战

自由训练在暂停时可恢复生命、开启辅助并按指定招式重开。三档挑战移除侧靶、接战计时并按两方存活情况结算。HUD 增加首领双条和分模式伤害数字。修正场景间难度串用、结算页输入和定招停步问题。[完整记录](TestRecords.md#训练与三档挑战交付验证)。

## 2026-12-30 C10a–C10c 统计、单局保存与战绩

接战后记录两方招式、实际损失、阶段时长、资源和交互，结算页按本局基线显示。接入 JSON 保存、失败重试和分档战绩。验证进程从隔离目录读写并通过真实菜单导出 CSV。[测试及限制](TestRecords.md#对局统计与导出验收)。

## 2026-12-30 C11a–C11d 太刀表现、实机取样与交付

KatanaCombatPoses 增加第三、第四刀和两种派生的关键姿态，按方向与防御状态调整全身动作。CombatFeedback 和 CombatSounds 按接触结果产生短音效及火花，固定招式训练也显示剑气和落点圈。修正 Unity 材质属性块创建时机、训练用例选招起点。Editor 全量复测 461/461，[取样与复测记录](TestRecords.md#太刀动作与反馈合并复测)。

FirstDeliveryValidation 和 Verify-CombatConfig.ps1 在新构建上分开执行直道测量、实时时间窗采样与固定步长回归。两种表现各 140 + 100 条，默认骨架另有 32 条直道与输入验证。通过[Windows 验证](TestRecords.md#c11-windows-运行与交付)。仍需[人工试玩](TestRecords.md#c11-人工试玩清单)，重点是近身遮挡、自然对局难度、听感、切窗与 1440p 界面。

## 2026-12-31 C11e–C11f 终局与实机表现

DuelFraming 将近身与交互取景限制在 Cinemachine 采样内。ActorLifeState 和 DefeatMotion 在死亡时隔离可见骨架，控制倒地、武器和复位。通过 Editor API 补上 KayKit Death_A。统一菜单和倒地的时间基准，修正远距离倒地取景。[复测及 68 项合并回归](TestRecords.md#c11e-近身取景与终局动作)通过。

FirstDeliveryValidation.Sustained、Verify-CombatConfig.ps1 与 New-FrameChart.ps1 记录三分钟真实时间、逐帧 CSV 和帧间隔曲线。C11f 两种外观各通过 140 + 101 条，直道另 32 条。默认骨架连续采样平均 59.96 FPS，包含模拟输入、补血和转阶段干预。[环境与限制](TestRecords.md#三分钟连续战斗)。Prepare-Playtest.ps1 可按已验证的配置和程序生成干净的本地演示目录，不覆盖原始包。

## 2026-12-31 C11g 主菜单出招说明与最终目录核对

[CombatHelpLayout](../Assets/_Game/Scripts/UI/CombatHelpLayout.cs) 保留原有 11 行绑定，新增纳刀、居合、派生及处决说明，底部同时显示实际轻重击组合与续势提示。MainMenuController 在改键后更新文本。完成长按键名与 1440p 挑战结算检查。Windows 重新构建并在两种外观下通过 140 + 104 条，另 32 条单独测量。[实际记录与版本范围](TestRecords.md#c11g-操作说明与试玩包)。试玩副本与运行文件一致，旧构建保留。

## 2026-12-31 C12a–C12c 收刀、近战读招与受击反馈

复现三种收刀失败。AttackChordResolver 和 PlayerAttackController 接入原轻击长按补重击及提前排队，FightingSpirit.json 分离收刀容差与收招后窗口。维持完整战意和体力费用。HUD 显示排队、费用与拔刀选择。DuelFraming 和 EnemyWindupView 调整近身视野与剑锋蓄力。CombatFeedback、刀势采样和受击红边按实际接触、扣血和动作阶段驱动。

复测修正闪色过亮、刀势停得太早、无整格时误拦轻击缓存的问题。[最终合测与独立版记录](TestRecords.md#c12-收刀与近身反馈)包含 185 项 PlayMode 以及骨架和灰盒 Windows 验证。[C12c 试玩版](../Builds/Windows/Playtest-Combat-C12c-20261231-151639-236/UnityARPG.exe)保留原 7 份配置结构。等待实体键鼠、镜头舒适度、命中力度与听感反馈。

## 2027-01-02 C13 太刀与首领进攻距离

- 在 [PlayerAttack.json](../Assets/StreamingAssets/Config/PlayerAttack.json) 和 [EnemyAttack.json](../Assets/StreamingAssets/Config/EnemyAttack.json) 分开配置双方武器加长量、攻击范围、每招步幅和近身间距。调整 `KatanaMotion`、`BossRig` 和握剑姿态，放大引刀、转体与收势。
- 玩家由 `PlayerAttackController` 计算每帧步幅，`PlayerMotor` 统一移动。敌人在 `EnemyAttackController` 内按起手方向调用 `BossMotor`，保留既有特殊位移。修正临界命中时刀锋甩过头的问题，调整 `DuelFraming` 并补上 Windows 举剑取景检查。
- [验证记录](TestRecords.md#c13-双方攻击距离与跟步)包含首轮问题、202 项合测、Windows 双外观复测和文件校验。已整理[本地试玩版](../Builds/Windows/Playtest-Combat-C13c-20270102-003709-075/UnityARPG.exe)。下一步由玩家对照近身、刀尖、侧移三个位置试打，确认跟步是否过大、挥刀是否清晰。

## 2027-01-02 C14 零战意收刀与两种居合

- C14a 在 KatanaStance、AttackChordResolver、PlayerAttackController、IaiCounter 和 FightingSpirit 中接入零战意收刀、普通识破回充及按阶扣费。修正组合输入等待期间回体，战绩分开记录普通与三阶招式。
- C14b 在武士骨架和 HUD 接入一闪、断月、无痕。按渲染时刻采样刀尖，断开翻腕时的刀光。无痕改为复用两个蒙皮姿态，修复离屏画面缺少残影和新网格包围盒问题。保留[逐帧预览](Evidence/Combat-C14c-Final-2027-01-02-Editor/Iai/index.html)。
- C14c [最终合测 208/208](Evidence/Combat-C14c-Final-2027-01-02.xml)，[Windows 双外观对照](TestRecords.md#c14-零战意收刀与居合)和[试玩文件核对](../Builds/Windows/Playtest-Combat-C14c-20270102-024723-123/UnityARPG.exe)完成。未更改项目版本、包或正式造型。输入手感、时长和威力待人工验证。

同一 C14c 构建完成[三分钟运行复测](TestRecords.md#c14c-三分钟运行复测)，本机 1080p 平均 59.90 FPS，保留逐帧数据。确认慢放页在本机浏览器加载，首次播放从出手开始。

## 2027-01-02 C15 体力、四段轻击与命中反馈

- C15a 调整 Player.json、EnemyAttack.json，四刀共耗 42 点体力，闪避 16 点，前方剑招延长 0.12 米。保留原收刀手势和敌方起手节奏。
- C15b 修改 KatanaMotion、KatanaCombatPoses 和 PlayerAttackPresentation，分开四刀的引刀、重心和收势。增加刀身轨迹与当前刀次，实扣后转金。
- C15c 在 CombatFeedback、CombatSounds、TargetHitFeedback 和 BossRig 中调整接触反馈。修正着色器保留字，复核按次消费、处决跨帧提交与第四刀举刀角度。见[合测与复测](TestRecords.md#c15-四刀读段与命中反馈)、[实机慢放](Evidence/Combat-C15c-Check-2027-01-02-Editor/Light/index.html)及[本地试玩](../Builds/Windows/Playtest-Combat-C15c-20270102-141306-366/UnityARPG.exe)。体力余量、真实听感、动作力度和自然对战节奏待体验。

## 2027-01-02 C16 界面与动画

- C16a 在 MenuResources 装配 MenuTheme，使用 MoonlitPass 和 WindLeaves 绘制月下山景、武士、飘叶和刀光。MenuReveal、MenuFocus 处理文字入场、选中、按下和悬停。训练、战绩、帮助、改键、设置、暂停和结算沿用原输入与数据。
- C16b 用 InkSurface 统一边角与渐变，HudMeters 在 CombatHudController 写入实值后显示损失残影，切换目标时清除。LightSequenceView 放大当前刀次，锁定框短暂收拢。保留战斗数值和动作时序。
- C16c 补全远景渲染检查，修正暂停设置按钮命中与收刀期间改键提示。见[专项检查与 Windows 验证](TestRecords.md#c16-界面与动画)。[独立试玩目录](../Builds/Windows/Playtest-Combat-C16c-20270102-205136-740/)已生成，实体输入、动效强度和长时间观察仍待本人验收。
