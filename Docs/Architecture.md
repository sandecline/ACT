# 当前工程结构

2027-01-02 更新到 C15c。主菜单 MainMenu 和练习场 CombatSandbox 共用场景流程。当前实现见[模块关系](#战斗模块关系)、[太刀动作转换](#太刀动作转换)和[命中与结算](#命中与结算)。调参见[战斗模块边界](CombatDesign.md#模块边界)，当前交付范围见[续做检查点](ProjectOverview.md#续做检查点)。下文按交付阶段保留各版本记录，早期流程图仅对应当时版本。

| 功能 | 接入时的核对入口，具体结果见各段记录 |
|---|---|
| 四段太刀 | PlayerAttackController.GetLightAttack 与 LightAttackCount 选择可用段数，ComboContext.BeginNext 推进下一刀。第四刀终结后不能缓存下一轮轻击 |
| R 喝药与失焦暂停 | Gameplay/Heal 的改键与使用由输入、战斗和药剂组件分担，重开由菜单调用 CombatSandboxReset。失焦通知连接输入、暂停菜单、运动与锁定。 |
| 同时命中与续势 | MeleeExchange 按实际接触时刻分批提交，DamageNotice 分发反应。ComboContext 单独保留下一段、截止时间、闪避与弹反的续接资格 |

截至 UI7，已接入独立主菜单、操作说明、暂停/继续、重开/返回、共用设置、基础战斗 HUD 和死亡页。普通战斗规则保持 4C：输入/运动/相机/锁定、轻重及蓄力攻击、生命/死亡/R 重置、中央敌人攻击、玩家短硬直、方向闪避、无敌窗口、后摇取消及有限续势。PlayerMotor 独占运动；AttackDefinition 保存逐招取消配置，ComboContext 保存固定期限与保留机会；HUD 只读状态，菜单暂停保留动作，死亡及失焦仍清理。完整 193 项回归通过；最终菜单版独立运行主流程 311 条、重启 6 条检查通过，实体键鼠与手感待人工验收。敌人追击/硬直、战意与架势尚未实现。

## 资产及场景

- 场景：Assets/_Game/Scenes/CombatSandbox.unity。
- 玩家预制体：Assets/_Game/Prefabs/Player.prefab；场景中的 Player 保持预制体连接。
- 五个共享 URP/Lit 材质：Assets/_Game/Materials/Graybox 下的 Ground、Wall、Player、Target、Facing。

```text
CombatSandbox
├── Environment
│   ├── Ground                     20×0.5×20，顶面 y=0
│   └── WallNorth/South/West/East  内边界 x/z=±10，高 2 米
├── Player                        (0,0,-5)，CharacterController、PlayerInputReader、PlayerMotor、TargetLockController、PlayerAttackController、ActorHealth、DamageReceiver、ActorLifeState、PlayerHitReaction、TargetHitFeedback、PlayerDodgeController
│   ├── Visual                    Animator、PlayerAttackPresentation
│   │   ├── Capsule               显示用，不带 Collider
│   │   ├── FacingMarker          Z 正方向的显示标记，不带 Collider
│   │   └── WeaponPivot           Blade、Guard、Grip 均仅显示，不带 Collider
│   └── CameraTarget              局部坐标 (0,1.5,0)
├── Targets
│   ├── TargetLeft                (-4,0,3)
│   ├── TargetCenter              (0,0,5)，额外配置 EnemyAttackController
│   │   └── Visual/AttackPivot    Animator、EnemyAttackPresentation；Blade 仅显示，无 Collider
│   └── TargetRight               (4,0,3)
│       └── 每个目标均有 Visual、AimPoint 和根对象 CapsuleCollider、LockableTarget、DamageReceiver、TargetHitFeedback、ActorHealth、ActorLifeState
├── CombatSandboxReset            引用玩家输入，重载当前场景
├── Directional Light
├── PlayerCameraRig               独立世界朝向，PlayerCameraController
├── FreeCamera                    CinemachineCamera + ThirdPersonFollow
└── Main Camera                   Camera + CinemachineBrain，FOV 55
```

玩家高 1.8 米、半径 0.35 米，碰撞体中心在根对象上方 0.9 米。根对象代表脚底位置，Visual 的胶囊尺寸与碰撞体一致；没有 Rigidbody，运动统一由 PlayerMotor 驱动。目标采用同样尺寸，每个目标只有一个根碰撞体，AimPoint 高 1.2 米。

Main Camera 和唯一 AudioListener 输出 Cinemachine 计算后的视角。独立根对象 PlayerCameraRig 跟随玩家 CameraTarget 的位置，世界旋转不继承玩家转身，作为 FreeCamera 的跟踪目标及 PlayerMotor 的移动参考。Build Settings 以 CombatSandbox 为启用的首场景，保留但关闭模板 SampleScene 条目；首期构建明确只包含 CombatSandbox。

## 输入与运动数据流

- PlayerControls.inputactions 包含 Gameplay 与 Control 两个 Action Map。Gameplay 负责移动、鼠标增量、奔跑及预留请求；Control/Capture 读取恢复控制的点击，Control/ResetEncounter 默认绑定 R，读取重置请求。
- PlayerInputReader 在 Awake 克隆共享动作资产，缓存动作引用；以执行顺序 -100 在 Update 读取一帧输入。Move 限制长度，LookDelta 保留鼠标原始增量，各按钮请求仅表示本帧是否按下，不执行玩法。
- `PlayerInputReader` 在失焦时通知 `FocusLost`。移动速度、锁定与切换手势立即清除，暂停菜单同步停用战斗输入。没有菜单接管时才回退到中断与点击捕获。死亡封锁和组件禁用通过 `GameplayDeactivated` 取消动作。详见[失焦与手动继续](#失焦与手动继续)。
- PlayerMotor 在 Update 使用相机前方的水平投影形成正交移动基准；场景中绑定 PlayerCameraRig，预制体独立实例缺少引用时在 Awake 尝试获取一次 Camera.main，没有相机时退回世界坐标轴。
- 平面速度以 20 m/s² 加速、25 m/s² 减速至步行 3.5 m/s 或奔跑 5.5 m/s，朝向每秒最多旋转 540 度。Inspector 可调整这些参数。
- 重力初值 -25 m/s²、下落限速 40 m/s、贴地速度 2 m/s。每帧将平均水平/垂直速度积分为位移，仅调用一次 CharacterController.Move；依据 Below/Above 碰撞结果更新落地状态与垂直速度。
- 角色暂停输入、攻击或硬直时清零水平速度；攻击和硬直同时暂停转向。闪避以自身本帧位移替代普通水平积分，重力仍由运动模块负责。禁用运动组件时清空全部速度。没有跳跃、攻击位移或 Root Motion。

运行时代码使用 UnityARPG.Runtime 程序集，引用已安装的 Input System 与 Cinemachine。Play Mode 测试独立成程序集，不纳入普通 Player 构建；测试模拟输入设备并运行真实场景中的 Update、CharacterController 和 Cinemachine。

## 自由相机（4A、4B）

生命初始化顺序 -200，伤害接收者 -180，输入读取 -100，战斗重置 -90，锁定控制 -75，玩家攻击 -60，相机控制 -50，敌人攻击 -40，角色运动默认顺序 0，双方攻击表现 100。自由模式下 PlayerCameraController 在 Update 中把鼠标增量转换为 yaw/pitch，直接更新 Rig 世界方向，使同一帧的移动使用新镜头方向；在 LateUpdate 中更新跟踪位置，再显式调用配置为 ManualUpdate 的 CinemachineBrain。最终渲染相机位置只由 Cinemachine 更新。

初始 yaw 跟随玩家初始朝向，pitch 为 15 度；灵敏度横纵各 0.12 度/像素，pitch 范围 -30～65 度。鼠标增量不乘 deltaTime，失焦暂停期间镜头停止更新。ThirdPersonFollow 初始距离 3.5 米，肩偏移和臂长为 0，跟随阻尼为 (0.1,0.2,0.1)。参数均可在对应组件调整。

4B 启用 ThirdPersonFollow 内置 AvoidObstacles，CollisionFilter 仅包含 CameraObstacle 层，场景内的 Ground 与四个 Wall 使用该层。TagManager 增加了该用户层（本工程索引 8），没有修改物理层碰撞矩阵。Player 和三个目标仍为 Default，不参与相机避障，玩家运动碰撞继续有效；Trigger 由内置查询忽略。

CameraRadius 为 0.25 米，DampingIntoCollision 为 0，DampingFromCollision 为 0.5；遇障即时缩短相机距离，离开后平滑恢复。保留原本的位置跟随阻尼和 0.1 米近裁剪面。避障由同一次 Brain.ManualUpdate 内的 Cinemachine 管线执行，没有第二个脚本改写渲染相机位置。半径覆盖当前 55 度 FOV、16:9、0.1 米近裁剪面的边角；改大 FOV、近裁剪距离或宽高比后需重新验证边缘穿模。

当前相机避障仅处理已分配障碍层的环境碰撞体，不包含角色模型淡出或动态敌人避障；极贴墙时镜头可能进入玩家显示模型，人工手感仍需验收。

## 目标锁定（第 5 段）

- LockableTarget 提供 AimPoint、IsValid 和活动目标注册表；启用时登记、禁用时移除。控制器读取活动表，不逐帧查找场景对象；瞄准点丢失、被关闭或同对象 ActorHealth 已死亡均视为失效。无生命组件的旧目标仍可正常使用。
- TargetLockController 消费既有 LockPressed 和 LookDelta，不包含物理按键。中键在解锁／锁定两态间切换；失焦、控制器禁用、目标失效或距离超过 20 米时安全解锁。距离使用玩家根到 AimPoint 的三维距离。
- 初选与切换候选都须在 15 米内、相机前方和视口内，并且可见。初选按到屏幕中心的像素距离平方排序；并列（浮点容差 0.01 像素平方）选玩家距离较近者。切换按当前目标对应屏幕方向上最近的像素位置选取，不循环。
- 视线从实际渲染相机到目标 AimPoint，使用 32 项复用 RaycastNonAlloc 缓冲区，过滤玩家自身、目标自身和 Trigger；默认检查除 Ignore Raycast 外的物理层。缓冲区满时保守判为不可选。保持锁定不检查遮挡，不自动替换目标。
- 横向连续累计 80 像素触发一次，换向／停止／触发清空；纵向不参与。冷却使用 Time.unscaledTime 的 0.25 秒，期间输入丢弃；无候选也消费本次拨动和冷却。
- PlayerMotor 缓存同对象的锁定控制器，未攻击时自由模式朝速度方向转向，锁定模式以 540 度/秒朝目标的水平位置转向，包含静止、侧移和后退；仍只有 Motor 写角色位置与旋转。
- 锁定时相机不应用自由鼠标转角，在角色移动后的 LateUpdate 根据 AimPoint 更新方向，再求值 Brain。yaw/pitch 使用指数平滑，时间常数 0.12 秒；俯仰额外偏移 10 度以让目标与玩家上下错开，并继续受 -30～65 度限制。自由模式移动基准即时更新，锁定模式运动使用最近一次镜头的 Rig 水平朝向。
- 每次锁定跟踪同时更新保存的 yaw/pitch；解锁那一帧不应用额外鼠标转角，之后从当前角度恢复自由镜头。锁定模块不处理战斗动作状态，没有新增相机位置写入者或锁定 UI。

场景玩家新增 TargetLockController 是 Prefab 实例组件覆盖，原 Player.prefab 保留；相机显式引用该实例，三个静止目标引用原有 AimPoint。独立实例化原 Player.prefab 仅具有此前移动能力，后续复用时需显式配置锁定依赖。

## 攻击与连段（阶段 2A、2B、2C1、2C2）

- 三个轻击 AttackDefinition 保存共享参数，运行时不改写资产；计时、阶段和本次已命中接收者集合都在 PlayerAttackController 实例中。第一击原参数保留：总时长 0.60 秒、伤害 10，判定盒中心 (0,1,1.1)、半尺寸 (0.85,0.65,0.6)。第二击总长 0.58 秒、伤害 12，盒中心相同、半尺寸 (1.05,0.65,0.6)；第三击总长 0.82 秒、伤害 18，盒中心 (0,1,1.2)、半尺寸 (0.65,0.85,0.7)。盒随玩家朝向旋转。
- 普通重击复用同一个 AttackDefinition 类型，前摇 0.32、生效 0.14、后摇 0.46 秒，伤害 22；判定盒中心 (0,1,1.55)、半尺寸 (0.35,0.55,1)，更窄且更长。没有独立伤害通路，也未提前增加架势数值。
- 蓄力重击使用独立 ChargedHeavyAttack 参数：出招后前摇 0.24、生效 0.18、后摇 0.58 秒，伤害 36；盒中心 (0,1,1.75)、半尺寸 (0.35,0.55,1.2)。蓄满时间 fullChargeDuration 默认 0.75 秒，在控制器上可调；无分档或连续伤害倍率。
- AttackKind 区分 None、Light、Heavy、ChargedHeavy，AttackPhase 在原有 Idle/Windup/Active/Recovery 后追加 Charging，保留旧枚举值。Idle 时轻击按 ComboContext 选段；配置蓄力后，右键按下且仍按住会进入 Charging（CurrentKind 为 Heavy），未蓄满松开进入普通重击 Windup，蓄满则自动进入强化重击 Windup。蓄力与重击开始都重置轻击进度。失焦暂停会取消未完成蓄力，已开始的强化突刺保留。输入禁用、攻击组件禁用或 CancelAttack 清空动作、蓄力、缓存、命中集合和上下文。
- Charging 在 Update 累计游戏时间并封顶到 0.75 秒，达到阈值或检测到释放就离开蓄力阶段；同帧既蓄满又释放时选择强化重击。蓄力阶段不结算伤害，出招后仍走完整前摇、生效、后摇。持续按住不产生新的 Pressed 请求，自动攻击结束后的单独释放也不生成请求，因此不会连发或补发。蓄力中轻击请求忽略、不缓存，闪避请求不取消蓄力；实际受击由 3B2 硬直规则立即打断。计时从实际进入 Charging 后开始，不把其他动作后摇中的按住时间计入。释放帧按该帧 deltaTime 推进，阈值判断存在一个采样帧以内的时间量化。
- Update 以游戏 deltaTime 推进，检查前后时刻是否跨过生效区间，避免低帧率整段跳过 Active 后漏判；LateUpdate 在运动完成后结算。本帧末尾才能结束攻击，确保跨越整段动作的帧也先保持 Motor 约束再判定。动作起止按帧边界执行。
- 命中查询使用固定 32 项 OverlapBoxNonAlloc 缓冲区，忽略 Trigger、自身与无 DamageReceiver 的对象；复用 HashSet 按接收者去重，多碰撞体不会重复扣算。缓冲区满时警告并仅处理已返回对象，不把当前容量当作大型战场支持。
- 从玩家判定高度到目标碰撞体最近点检查环境阻挡，场景配置仅检查 CameraObstacle 层。当前是固定前方盒近似，不是刀刃扫掠；其他目标不会替环境挡刀。新增实体墙需要正确分层。
- DamageReceiver 经 ActorHealth 拒绝禁用对象、死亡对象、非正数或非有限伤害；成功扣血后累计 HitCount 和实际扣除量 TotalDamage，再通知命中表现。过量伤害只计到剩余生命。TargetHitFeedback 用 MaterialPropertyBlock 设置短暂黄色闪光并恢复原色；禁用或个体重置时清空闪色，不实例化材质、不修改共享 Target.mat。
- Visual 的 Animator 包含 Idle、LightAttack、LightAttack2、LightAttack3、HeavyAttack、ChargedHeavyAttack。PlayerAttackPresentation 根据 CurrentKind 和 CurrentAttackIndex 选姿态，在 LateUpdate 将三阶段进度映射到该动画的三个等长区间，暂停 Animator 自身时钟并显式采样。Charging 使用普通重击的准备段表现回拉；ReleasedChargeProgress 记录松开或蓄满自动出招时的姿态进度，出招后的前摇从该进度继续，蓄满时该值为 1。强化动画沿用准备姿态，前伸由 0.75 米增至 1.05 米。配置时长改变仍由 C# 决定规则，不用动画事件结算伤害。
- 重击增加 WeaponPivot 的局部位置曲线：相对安装时位置先回拉 0.25 米，再前伸 0.75 米并收回。轻击仍只使用原旋转曲线；表现组件缓存起始武器位置，在 Idle、轻击和组件禁用时显式恢复，避免取消后残留突刺位置。仅 Visual 内的武器显示移动，根对象没有攻击位移，Root Motion 保持关闭。
- PlayerMotor 缓存攻击组件，攻击时水平速度立即清零、保持出手方向、继续重力。相机和锁定仍可更新；不会为了命中目标吸附或直接旋转角色。攻击结束后 Motor 恢复普通移动及锁定朝向。

ComboContext 为独立 C# 对象，只维护 NextIndex（零起始的下一段索引）和 Remaining（收招后剩余续段时间），不读取输入、不驱动 Animator。BeginNext 推进下一段，第三击后 NextIndex 回到 0；OpenContinuation 只为第一、二击打开续段期限，Tick 仅在 Idle 推进。当前动作状态结束不会自动清掉连段；移动和空挥也不清掉进度，期限到期或明确中断才重置。当前没有为未来续势预建无用状态。

PlayerAttackController 保留 lightAttack、secondLightAttack、thirdLightAttack、heavyAttack，新增可选 chargedHeavyAttack 引用；未配置蓄力时保留旧版普通重击按下出招语义，未配置重击时忽略重击请求。仅配置蓄力却没有普通重击会报错并停用。未安装 2B 且后两轻击项均为空时仍支持单击配置，只有一项为空视为部分配置错误。EndAttack 仅清理动作，CancelAttack 再重置 ComboContext；进入蓄力及重击时也明确重置轻击进度。

输入缓存只有一个 AttackKind 槽，记录本击计时上的到期点，默认有效 0.20 秒；最新合法请求覆盖旧请求并刷新期限，非法请求不改写已有合法缓存。同帧轻重请求由 ReadAttackRequest 选择重击优先，CanBuffer 统一检查当前衔接是否合法；过早点击过期，按住不连发。完整后摇结束时，在本击伤害判定之后消费缓存，再清空命中集合开始下一击，Motor 看不到中间空闲帧。跨过完成时刻的大帧按动作完成点检查有效性，避免只看帧末时间误丢有效输入。

| 当前状态（三段轻击场景） | 轻击请求 | 重击请求 |
|---|---|---|
| Idle | 按有效连段上下文选段，过期则第一段 | 按住进入蓄力；同帧按下并释放则普通重击 |
| 轻击第一、二段 | 缓存下一段 | 缓存重击 |
| 轻击第三段 | 不缓存新一轮轻击 | 允许缓存重击 |
| 普通／强化重击 | 缓存轻击第一段 | 缓存下一次重击意图 |
| Charging | 忽略且不缓存 | 提前松开为普通重击，蓄满自动强化重击 |

表中缓存都须在完整动作结束时仍有效。缓存重击只由新按下建立，松开不续期：消费时仍按住则从零进入 Charging，已松开则执行普通重击。过期或被轻击覆盖后，即使一直按住也不自动重建请求；单独松开不在 Idle 生成攻击。PlayerInputReader 沿用原 Input Actions，读取 HeavyAttackPressed、HeavyAttackHeld、HeavyAttackReleased；捕获点击期间同时抑制轻重请求与蓄力快照，等待 Capture 与 HeavyAttack 均释放后恢复。行为脚本不判断物理鼠标键；同帧按下和释放不会卡在蓄力。

没有有效缓存时，第一、二击完成后打开默认 0.35 秒的自然续段期限；这时动作已 Idle，允许移动和转向，新点击仍可选择下一段。缓存与动作阶段仍使用游戏 deltaTime，4C 将连段期限统一改为由 Time.timeAsDouble 驱动的截止点，合格闪避可按下述规则一次性保留。新动作从观察到完成的帧末开始，不把上一击超出的帧时间强行推进多段，因此极低帧率仍有逐帧量化误差，不声称跨帧率攻击总时长完全一致。

```mermaid
stateDiagram-v2
    [*] --> Idle
    Idle --> Windup: 轻击或已松开的重击请求
    Idle --> Charging: 重击请求且仍按住
    Charging --> Windup: 提前松开普通突刺或蓄满自动强化突刺
    Charging --> Idle: 输入失效、受击或取消
    Windup --> Active: 到达生效起点
    Active --> Recovery: 到达生效终点
    Recovery --> Windup: 有效轻击或已松开的重击缓存
    Recovery --> Charging: 有效重击缓存且仍按住
    Recovery --> Idle: 动作结束且不衔接
    Recovery --> Idle: 合法后摇闪避取消并开启连段期限
    Windup --> Idle: 输入失效、受击或组件禁用
    Active --> Idle: 输入失效、受击或组件禁用
    Recovery --> Idle: 输入失效、受击或组件禁用
```

图表示现有攻击阶段，独立 ComboContext 决定轻击选段；硬直和闪避时攻击状态为 Idle，但合法性检查阻止开始新攻击，上方输入表以未硬直、未闪避且没有同帧合法闪避请求为前提。低帧率允许直接越过中间阶段，命中仍根据时间区间覆盖判断。五个玩家攻击参数位于 `Assets/_Game/Data/Combat`，动画和控制器位于 `Assets/_Game/Animations/Graybox`。组件和显示通过场景实例覆盖接入，原 Player.prefab 未加入攻击能力；正式模型与闪避取消规则留给后续小段。

## 生命、死亡与重置（3A）

四个角色根对象均配置 ActorHealth、DamageReceiver 和 ActorLifeState，最大生命初值 100，在各自 Inspector 可调，运行时当前生命独立保存。ActorHealth.Awake 初始化满血，TryApplyDamage 仅供同程序集的伤害入口调用；降到零时发出一次 Died。3A 先接入扣血，3B2 再由玩家命中通知进入硬直；3C2 在 DamageReceiver 扣血前拦截闪避无敌窗口内的伤害。

ActorLifeState 订阅 Died：先封锁玩家玩法输入并触发 GameplayDeactivated，清空攻击、蓄力、缓存、连段、运动惯性及锁定，再停用根和子对象的碰撞体及指定行为，隐藏 Visual。玩家停用 Attack/Motor/TargetLock，靶子停用 HitFeedback；根对象保留，CameraTarget 和输入组件继续存在。靶子的 IsValid 变为 false，锁定控制器下一次更新安全解锁，不自动转向其他目标。死亡不产生根对象位移、死亡动画或销毁资源。

死亡由死亡页接管输入，重开由页面按钮发起。失焦保留页面，回焦后仍须重新操作。CombatSandboxReset 在重开时先禁用旧输入，避免同帧攻击继续，再以 Single 模式异步重载当前已加入 Build Settings 的场景。旧实例及输入副本卸载，新实例恢复出生位置、生命、计数、目标注册、武器和相机状态；不另设第二个角色运动入口。

ActorHealth.ResetForEncounter 是个体初始化／诊断接口：回满生命、清空伤害计数和闪色，由 ActorLifeState 恢复死亡前的碰撞、行为启用状态与 Visual 状态。该接口不重置位置或场景；正常 R 重置走完整场景重载。当前没有治疗玩法、重生点、战斗结束 UI 或保存系统。

## 原地敌人攻击（3B1）

Enemy/EnemyAttackController 仅接入 TargetCenter，显式引用玩家 DamageReceiver、PlayerInputReader 和独立 EnemyAttack 参数资产；左右目标不增加行为。复用 AttackDefinition 的前摇、生效、后摇、伤害及盒范围，运行时计时和单击命中标记保存在组件实例，不改写共享资产。

空闲时敌人面向玩家，只改变自身朝向、不移动根对象；玩家根距离不超过 2.2 米且中心视线无遮挡、双方存活、玩家控制有效、间隔结束时开始攻击。前摇开始后固定方向，状态顺序为 Idle→Windup→Active→Recovery→Idle；不使用玩家专有的 Charging。初值为前摇 0.65 秒、生效 0.15 秒、后摇 0.65 秒、伤害 10，收招后再等待 0.8 秒。没有按距离瞬时扣血，也不会在生效中追踪转向。

Update 推进游戏时间并检查是否跨过生效区间；LateUpdate 在玩家运动后用 32 项 OverlapBoxNonAlloc 检查固定盒，只允许显式引用的玩家接收伤害。判定中心 (0,1,1)、半尺寸 (0.65,0.6,0.7)，忽略 Trigger，逐碰撞体检查 CameraObstacle 遮挡；本次成功命中后不再判第二次。低帧率跨越整个 Active 仍补判一次，容量满会警告；没有刀刃扫掠或大规模敌人支持。

自身死亡/个体重置、玩家输入失效与组件禁用均取消当前攻击并重置间隔，Update/LateUpdate 也检查双方存活和目标有效性。失焦暂停保留敌人阶段、计时与命中记录，继续后从原进度推进。原生命组件的停用列表不变，敌人控制器自行订阅生命事件并拒绝死亡时行动；Visual 隐藏会同时停用武器 Animator。当前同帧按执行顺序先结算玩家攻击，致命命中能取消随后敌人判定，未实现同时伤害事务。

EnemyAttackPresentation 在 Visual/AttackPivot 上手动采样两态 Animator：Idle 和 EnemyAttack。前摇将方块武器向后抬起，生效向前伸出，后摇收回；三段归一化进度分别映射到动画的三等分，不用动画事件结算。AttackPivot 抵消原胶囊 Visual 的非均匀缩放，使新增武器按米配置；不改原胶囊尺寸、不加显示碰撞体、不启用 Root Motion、不创建新材质。灰盒提示的实际可读性仍需人工试玩。

敌人非致命受伤仍只扣血和闪色，不取消攻击；玩家在 3B2 接入非致命硬直。死亡沿用 3A 中断全部操作；3C1 闪避位移允许离开判定范围，3C2 增加玩家闪避无敌窗口，仍没有击退或追击。

## 玩家受击与短硬直（3B2）

场景 Player 根对象新增 PlayerHitReaction 和复用的 TargetHitFeedback，原 Player.prefab 不变。PlayerHitReaction 在 -70 初始化，订阅 DamageReceiver.HitReceived；非致命且玩家控制有效时，使用游戏时间记录 stunUntil = Time.time + stunDuration，默认 0.3 秒，重复命中刷新至该时长、不累加。无需协程或额外位移入口，Remaining/IsStunned 实时查询到期状态。

受击立即调用 PlayerAttackController.CancelAttack，清掉动作、蓄力、单槽缓存、命中集合及 ComboContext；调用 PlayerMotor.StopPlanarMotion 只清水平惯性，保留垂直速度。Attack.Update 在硬直中不读取请求，Motor.Update 不接受水平运动及转向、继续处理重力与 CharacterController.Move。期间点击不缓存，持续按住或松开旧重击不在结束后补发；到期后正常移动恢复，攻击需要新按下。

硬直不调用 SetGameplayBlocked，也不发送 GameplayDeactivated，因此相机、锁定和敌人行为继续，R 仍能重载场景。自身死亡、个体恢复、真实输入失效及组件禁用会清除计时；死亡后的 HitReceived 不重新触发硬直，到期也不修改生命或启用死亡组件。硬直本身没有无敌帧，仍无霸体或敌人硬直；3C2 免伤仅来自合法闪避窗口。

TargetHitFeedback 保留原类名和靶子引用，在玩家上绑定 Visual/Capsule Renderer，配置红色和 0.15 秒持续时间。继续使用 MaterialPropertyBlock，无新材质或共享材质修改；新增可选玩家输入引用，在禁用输入时清闪色，失焦暂停时保留剩余时间，并在死亡时清色及忽略随后到达的致命命中通知。个体重置及禁用反馈也恢复原色。规则由 PlayerHitReaction 管理，闪色独立表现；没有新增受击动画。

## 地面方向闪避（3C1）

PlayerDodgeController 接入场景玩家根对象，复用 Gameplay/Dodge 的按下快照，不修改 Input Actions。状态为 Idle → Moving → Recovery → Idle；默认移动 0.3 秒共 3 米，恢复 0.15 秒，结束或中断后冷却 0.35 秒。冷却到期本身不发动新闪避，非法按下不缓存，长按不重复。必须存活、地面接触、输入有效、运动可用，且不在攻击/蓄力/硬直/闪避/冷却中才能发动。

有方向输入时复用 Motor.GetMoveDirection 计算相机相对水平单位向量，无方向时取角色朝向的反向并保留面向；方向仅在发动时采样。自由方向闪避按原转速面向位移方向，锁定时仍面向目标，后撤不解除锁定。没有空中闪避、根动画位移或独立位置写入。

Update 顺序为 Input(-100)、场景重置(-90)、Lock(-75)、Attack(-60)、Camera(-50)、Dodge(-45)、Enemy(-40)、Motor(0)。Attack 先检查 Dodge.CanStartDodge：同帧合法闪避优先于攻击，非法闪避不阻止正常攻击。Dodge 等镜头更新本帧朝向后才取方向，按本帧时间与移动窗口的交集计算 FrameDisplacement。Motor 把它与原重力合并，仍只调用一次 CharacterController.Move，碰墙和目标可提前停止实际位移；恢复阶段水平位移为零。Dodge.LateUpdate 在 Motor 提交最后一帧位移后结束，跨越整个窗口的大步长也不会超出配置距离。

闪避期间攻击请求丢弃，攻击保持 Idle；ComboContext 的截止点继续生效，普通移动、等待或再次闪避不暂停计时。4C 首次合格闪避可增加一次有限保留，关闭保留时仍为原自然期限。3C1 原先禁止攻击中闪避，4B 开放下述后摇窗口；蓄力仍不能闪避取消。

DamageReceiver.HitReceived 立即取消闪避，已有 PlayerHitReaction 接管硬直；3C1 时伤害照常生效，3C2 只有窗口外命中才进入该路径。死亡、输入失效和组件禁用清空方向/本帧位移/计时；个体生命重置还清冷却，R 重载生成干净实例。闪避不封锁全局输入，镜头、锁定、敌人和 R 仍可用。表现目前只有胶囊位移，没有翻滚动画、特效、音效或 UI。

## 后摇闪避取消（4B）

AttackDefinition 新增 DodgeCancelEnabled、DodgeCancelRecoveryStart，取消起点为 Windup + Active + Recovery × 比例；区间包含起点、不包含整招结束。五个玩家资产启用且初值 0.5，独立敌人资产及新建配置默认关闭。比例在 Inspector 与读取时限制为 [0, 1]，非有限数回到 0.5；1 表示空窗口。隐藏的 dodgeCancelConfigured 只供安装工具区分首次接入与用户后来主动关闭，不参与战斗计时。

Attack.Update 首先清本帧命中/取消标记，以推进前已存在的 Recovery 进度记录 dodgeCancelFrame。CanCancelIntoDodge 同时要求当前帧标记、仍处后摇且位于配置窗口；因此本帧从生效跨到后摇时 Dodge.Update 不会获得新取消许可，原 LateUpdate 命中照常完成。窗口存在至多一帧的采样延迟，窗口前 Shift 不缓存或自动补发。

4B 的 Dodge.CanStartDodge 在原生命、接地、硬直、冷却及组件条件上，允许空闲或 CanCancelIntoDodge。当时先由攻击侧预判，再由闪避侧在相机更新后提交。C2a 将合法性判断和提交放在攻击阶段推进前，镜头更新后只进行方向采样和位移积分，详见[动作许可与中断基线](#动作许可与中断基线)。

TryCancelIntoDodge 复用 EndAttack 清阶段、计时、待命中标记、去重集合及输入缓存，再打开 Combo 期限。4B 仅使用 0.35 秒自然期限，4C 对成功取消同时传入可调续势期限；轻击 1/2 保留下一段，第三击和重击没有下一段。显式中断仍调用 CancelAttack 并重置 Combo，二者语义分开。原 PlayerAttackPresentation 在 Idle 恢复动画与突刺位置，不增加动画事件或资源；闪避期间仍丢弃攻击，结束后重新按下才可出招。

## 有限续势（4C）

ComboContext 仍是无 Unity 依赖的个体状态，新增 ExpiresAt（double）与 DodgePreservationUsed。攻击控制器在空闲且允许游戏更新时用 Time.timeAsDouble 调用 Tick，计算 Remaining 并在 now >= ExpiresAt 时 Reset；输入前先检查过期，不能靠临界时的闪避复活进度。游戏时间暂停时期限暂停，这是时钟语义，没有新增菜单或暂停输入。

自然收招调用 OpenContinuation(自然期限, now)。合法后摇取消来自刚执行的轻击，原子调用 OpenContinuation(自然期限, now, 闪避期限)，取二者较长值并标记机会已用；这样自然期限为 0 时，合法取消仍能保留有效的新进度。重击和第三击的 NextIndex=0 不会因此获得进度。

每次 Dodge 成功发动时通知 PreserveComboForDodge；空闲自然期限内的首次闪避通过 TryPreserveThroughDodge 将截止点设为 max(原截止点, now + 闪避期限)。已由取消获得保留、重复闪避、期限过期或无下一段均不刷新。BeginNext 在真正开始下一轻击时清旧期限和标记，新的轻击再进入合法窗口或收招才可获得一次新机会；重击和蓄力开始直接 Reset。

Dodge 的正常结束改用 EndDodge，只结束位移并开启原冷却。受击、控制失效、禁用及个体生命重置仍走 CancelDodge，若存在关联续势则重置 Combo，再结束闪避；失焦时仅冻结进度。玩家死亡和输入或攻击禁用仍由原中断路径清理。菜单重开卸载旧场景，旧上下文清空，新实例重新建立。正常碰墙和锁定目标禁用不会触发续势清除，仍由时间到期；没有冻结敌人、扩展免伤或增加闪避攻击缓存。

共享 AttackDefinition 与所有攻击资产不存运行时续势。可调 DodgeContinuationWindow 在场景玩家攻击组件上，默认 1 秒，负数限制为 0，非有限值恢复 1；0 关闭额外保留。隐藏的 dodgeContinuationConfigured 只保护重复安装。新增十二组测试覆盖纯上下文边界和实际场景输入，原两份闪避测试仅调整三个行为预期位置，完整 143 项通过。

## 闪避无敌窗口（3C2）

PlayerDodgeController 在既有阶段计时上新增 InvulnerabilityStart/End，默认从闪避开始后 0.05 秒到 0.25 秒，包含起点、不包含终点。窗口限于移动阶段 [0, MoveDuration]，相等时为空窗口；Inspector 校验并修正范围，运行时属性也限制有效范围。没有额外协程、计时器或需要手动开启/关闭的免伤布尔状态。

IsInvulnerable 同时检查闪避激活、输入有效、Motor/CharacterController 可用、生命有效且存活、未硬直，以及当前 elapsed 位于窗口内。失焦时冻结闪避时间，继续后按原窗口判定。闪避禁用、受击或重置沿用原取消逻辑；即使 Motor 在本帧中途被禁用，查询也立即失效，不等待下一帧清理。无敌不关闭实体碰撞、不停止敌人、不暂停相机。

DamageReceiver.Awake 缓存可选的 PlayerDodgeController，在 TryReceiveDamage 内、ActorHealth.TryApplyDamage 之前查询。窗口内直接返回 false：不扣血、不增加命中/伤害计数、不发出 HitReceived 或 Died，因而不闪红、不硬直、不取消闪避。无 Dodge 的靶子仍走原路径，ActorHealth 保持纯生命职责。当前只有一种免伤来源，采用同模块可选引用，不预建通用增益或伤害过滤框架。

既有玩家/敌人攻击只在 TryReceiveDamage 返回 true 时记录成功命中，因此免伤拒绝不消耗本次攻击的成功名额。如果同一攻击的生效段持续到窗口结束且仍重叠，可重新尝试并成功扣血一次；完全被窗口覆盖的生效段不产生伤害，也不欠下一击。敌人实现和去重代码无需改动。

每帧先推进 Dodge.Update，再在原攻击 LateUpdate 中按此刻 elapsed 结算。大帧跨过整个无敌窗口时，不能因为帧区间曾覆盖窗口就免伤；不回溯敌人窗口与玩家轨迹的连续时间接触。精度受游戏更新步长限制，模拟 30/60/120 步长与真实帧率验收分开记录。

## 编辑器工具

- ProjectInitialization：第 1 段配置工具，会应用初始化设置；不是无副作用的通用检查，不随本段重复执行。
- CombatSandboxBuilder：检查资产路径后创建材质、玩家预制体和场景。已有场景只调用验证，不重写资源。
- CombatSandboxValidation：从磁盘重载场景两次，检查结构、预制体连接、材质及序列化引用、碰撞体、唯一 AudioListener、目标可见性，并执行地面、围墙、目标射线检查。
- PlayerLocomotionSetup：创建缺失的输入资源，在现有玩家预制体补充输入/移动组件，绑定场景相机引用；保留现有参数与非空引用，并移除模板全局动作注册，避免角色之外自动启用另一套动作。重复执行不重写既有绑定。
- FreeCameraSetup：通过 Editor API 在已有场景新增 Rig 与虚拟相机，为渲染相机添加 Brain，并把玩家移动参考连接到 Rig；重载验证引用。已有 Rig 时只验证，检测到其他相机或自定义移动参考时停止而不覆盖。
- FreeCameraSetup.InstallObstaclesAndValidate：单独执行 4B，检查已有相机和环境实体，创建缺失障碍层并为五个环境实体分层，再启用避障参数。已有层分配时仅验证、不保存；遇自定义层或避障配置停止而不覆盖。
- TargetLockSetup：检查玩家、相机和三个瞄准点后添加锁定组件及引用，保存后重载验证。检测到已有或部分配置时只验证，不重设参数或覆盖自定义引用。
- BasicAttackSetup：检查场景和目标资源路径后，通过 Editor API 创建轻击参数、灰盒动画及 AnimatorController，接入武器显示与三个靶子的反馈，保存重载验证；已有攻击组件时只验证，不保存或重置参数。新资源路径冲突时停止而不覆盖。
- LightComboSetup：在 2A 基础上创建第二、三击参数与动画，追加已有 Animator 状态并绑定场景引用。复用 BasicAttackSetup 的关键帧生成方法，保留第一击资产和原状态；路径冲突、部分配置或自定义控制器时停止，已有完整连段配置只验证、不保存。
- HeavyAttackSetup：在现有三段轻击上创建重击参数和武器突刺动画，追加 HeavyAttack 状态及场景引用；复用参数与旋转关键帧生成方法，保存后重载验证。已有重击配置只检查，新资源或状态名冲突时停止；保留全部轻击资产。
- ChargedHeavySetup：先检查普通重击配置与武器位置曲线，再复制参数和动画生成强化突刺，追加 ChargedHeavyAttack 状态及场景引用；原轻重参数与动画不改写。新资源／状态冲突、曲线结构不符时停止；已有蓄力配置只验证，不恢复默认时长或保存资产。
- HealthSetup：预检当前攻击、三个目标、Control 动作图和构建场景，经 Editor API 给四个角色接入生命与死亡引用，并增加场景重置对象。复制现有 Input Actions 后仅追加 ResetEncounter，保留旧动作和绑定 ID；已有 R 绑定或部分安装时停止。保留 Unity 为 DamageReceiver 自动补齐的 ActorHealth 及参数；完整配置重复执行仅验证、不保存。
- EnemyAttackSetup：在 3A 场景上创建独立敌人 AttackDefinition、两份动画和 AnimatorController，仅给中央目标接入攻击、武器和表现引用。预检资源冲突、Visual 和环境层，保存后重载验证；已有敌人时只校验、不重设参数或保存。复用现有材质，保持左右目标及所有玩家攻击资产不变。
- PlayerHitSetup：复用 EnemyAttackSetup.Validate 校验前置场景，给场景玩家接入硬直组件和既有闪色组件，绑定 Capsule Renderer；完整配置仅验证，部分配置停止而不覆盖。没有重建任何输入、动画、攻击参数、材质或 Prefab。
- PlayerDodgeSetup：复用 PlayerHitSetup.Validate 校验前置场景及既有 Dodge 动作，通过 Editor API 给场景玩家添加闪避组件；3C1 入口已有组件时只校验。3C2 新入口将窗口字段随场景保存并重载验证，保留已有数值，不恢复默认值、不改玩家 Prefab 或动作绑定。
- DodgeCancelSetup：先只读校验阶段 3 场景与五个玩家招式路径，再通过 SerializedObject 接入首次取消配置、逐资产保存及重导入；不保存场景。已配置资产只校验，主动关闭或调整比例会保留；发现未安装资产已有自定义值则停止而不覆盖。4E1 的新构建入口仅调用其 Validate 链。
- DodgeContinuationSetup：先复用 DodgeCancelSetup.Validate 校验既有配置，再保存场景玩家新增期限与首次接入标记并重载验证；已有标记时只验证、不保存，不恢复用户设置的期限。场景原有字段与资源引用保持。
- FirstDeliveryBuild：检查 Unity/Mono/Windows64 支持，通过 BuildPipeline 生成开发版到新的 UTC 时间戳目录，保留旧产物。各入口共用管线：FirstDelivery 仅检查场景存在，BasicCombat-2D 调用 ChargedHeavySetup.Validate；CombatLoop 调用 PlayerDodgeSetup.Validate → PlayerHitSetup → EnemyAttackSetup → HealthSetup → ChargedHeavySetup；Continuation-4E1 在这条链前增加 DodgeContinuationSetup.Validate → DodgeCancelSetup.Validate，覆盖续势接入标记、有限非负期限及逐招取消比例。校验不执行安装或保存场景。报告记录 milestone、validationScope、GUID、大小、耗时和错误/警告数，按里程碑分别写入 Logs。仍以 CombatSandbox 为唯一打包场景；保留其他 Build Settings 条目和原菜单，不自动升级后端、发布或提交。
- 实际 URP 渲染图写入 Docs/Evidence；已有证据图片保留。该图片证明当前渲染布局，不代替运行时输入、移动或性能测试。

编辑器工具位于 Editor 目录，不进入 Windows Player 的运行时代码。当前没有空状态机或未来战斗接口。

## 独立程序验证

Diagnostics/FirstDeliveryValidation 只在 UNITY_EDITOR 或 DEVELOPMENT_BUILD 编译；RuntimeInitialize 仅在命令行显式包含 `-unityarpg-validate`、`-unityarpg-validate-combat` 或 `-unityarpg-validate-encounter` 时创建验证对象，普通双击启动没有该对象。三种参数共用一个验证对象：基础移动，追加玩家攻击，再追加阶段 3 对战。测试程序集仍排除在普通构建之外。

该入口在实际 Player 中加载灰盒、临时添加 Input System 模拟设备、放开后台输入并模拟焦点回调。按 30/60/120 设置 targetFrameRate，关闭运行实例的 VSync，captureDeltaTime 保持 0；预热后记录真实时间、游戏时间、帧数和匀速位移。采样结束再检查锁定、切换与输入恢复，用 RenderPipeline.StandardRequest 生成实际相机图像，保存 JSON 后退出；有错误或超时则记录失败。临时输入设置与设备在结束时清理，不写回工程资产。

验证期间的传送只用于把每次测量放在同一空旷位置：先禁用 Motor/CharacterController，再设置初始位置；正常玩法仍只有 PlayerMotor 驱动运动。短时批处理测试不代表硬件键鼠、可见窗口手感或长时间性能已验收。

2D 的攻击验证写在同一 partial 类的 FirstDeliveryValidation.Combat.cs，复用捕获、图像采集、错误记录与退出流程。请求 30／60／120 FPS，逐组检查三轻击、短按普通重击、按住自动强化、长按不连发及释放不补发，每组预期 5 次命中和 98 点；另查蓄力失焦与恢复。JSON 增加 combatRequested、combatValidated 与 combatSamples，记录实际帧率、单帧最大时间、观察到的轻击连段时间、蓄力时间及伤害。全部采样结束后另做一次强化，用正常鼠标视角输入转向侧面，在生效阶段采集真实游戏相机图像，截图读回与编码不进入计时样本。等待动作的上限为 5 秒，总运行上限为 180 秒（原首期为 120 秒）；失败明确记录并以非零状态退出。该验证不更改正常玩法参数或资产。

3A 接入生命后，诊断在每组攻击及额外截图攻击前调用靶子的 ResetForEncounter，恢复生命、计数和死亡状态，避免跨组累积致死。这仅改变诊断准备，不改变正常游戏伤害。本段只完成其编译与相关个体恢复测试，没有重新构建或执行独立诊断，2D 的既有 JSON/截图保留原结论。

3B1 的新 Enemy partial 测试显式启用真实场景敌人，并通过正常 Update/LateUpdate 伤害玩家；原 73 项测试在 SetUp 中停用敌人自主攻击以保留静态靶子的隔离前提，原断言不削弱。原独立基础诊断入口同样显式停用敌人并记录其验证范围，普通启动不执行这段代码；3B1 尚未重新构建/运行该诊断，不把它算作敌人战斗验收。

3B3 新增 CombatJoint 测试 partial：通过真实输入和场景敌人制造交错时序，同帧边界使用一次 0.7 秒模拟游戏步长，让双方跨入生效区间，并监听 HitReceived 记录实际 Time.frameCount 与事件顺序，不改配置或直接调用待验证攻击的伤害。结果确认玩家先结算，敌人死亡取消后续判定；非致命则双方可同帧命中，玩家随后硬直/死亡。其他用例沿用 60 Hz 模拟步长，覆盖三类出招前摇中断、真实连续命中/反击/撤离、双按钮恢复捕获、两次 R 重载和销毁敌人后的恢复。仅测试程序集增加代码，场景及所有运行时源码保持原样，完整 97 项通过；具体结果和局限见 TestRecords。

3C3 新增 DefenseJoint 测试 partial：用实际输入和场景敌人串联闪避、轻击反击、后撤，按 1/30、1/60、1/120 秒游戏步长核对生命、伤害和位移；另覆盖闪避中切换/销毁锁定目标、真实受击后保持与重新按下 Shift、免伤交战失焦并混合按键捕获、免伤/恢复期连续重载、窗口结束后的敌人致命攻击。致命用例只以直接伤害准备低血量，最终一击仍走真实敌人判定。完整首轮 122 项通过，仅新增测试及 .meta，原运行时代码、配置和场景不变；不新增架构或设计决策。

3D2 独立对战诊断写在 FirstDeliveryValidation.Encounter.cs。基础测量仍临时停用敌人，对战段通过真实 Control/ResetEncounter 输入重载原场景，使敌人恢复默认启用。只有对战诊断对象使用 DontDestroyOnLoad；重载后重新绑定玩家组件，模拟设备和全局输入设置保持同一份，结束时清理。Bootstrap 防止重复创建，普通启动不增加持久对象。

对战采样请求 30/60/120 FPS，使用真实时间和原 Gameplay 输入执行锁定、免伤闪避、轻击反击、后撤；记录实际 FPS、最大帧时间、生命、命中/伤害和位移。之后单独验证敌人打断蓄力、焦点回调与双按钮捕获、连续十次真实命中导致玩家死亡、三次强化击杀静止靶、R 重置。截图在采样之外读取实际游戏相机；JSON 新增 encounterRequested/Validated、encounterSamples、encounterResets。阶段 3 总超时为 300 秒，单项等待仍为 5 秒，失败退出非零，不回填通过。

BuildCombatLoopValidationWindows 复用同一构建管线，以 CombatLoop-3D2 保存新报告，避免覆盖 3D1 证据。新增诊断需要重建，新程序的 GUID、构建报告与 PlayerRun 必须一致；旧 3D1 产物保留，不能将新程序运行结果套用到旧 GUID。真实图形输出和模拟输入仍不等于实体键鼠、操作系统焦点或长时间性能验收。

4D 新增 ContinuationJoint 测试 partial，复用实际场景组件和已有输入/等待/重载辅助方法。测试只在准备时关闭敌人、重置或传送角色，交战段启用中央敌人，通过它的真实前摇与玩家输入对齐取消时机，不改共享参数或直接调用动作开始。三步长用例完整串联三轻击、两次续势和终结后撤；另覆盖真实免伤结束受击、死亡、焦点与混合输入、两次 R、锁定变更/目标销毁、1 秒大步长过期和第二击击杀。

两项死亡用例分别直接准备玩家 10 血、敌人 22 血，最终扣血/击杀仍由真实攻击链完成；不把准备伤害当成玩家连段或敌人命中的证明。原 143 项测试、运行时和资源配置均不改，完整首轮 151 项通过。没有新增运行时接口、架构决策或新构建；4E1 再扩展只读构建校验链。

4E1 已在 FirstDeliveryBuild 新增 BuildContinuationWindows，复用原管线并将 validationScope 记为 Continuation，报告名为 Continuation-4E1。旧菜单及 3D2 诊断入口保留，未改变普通玩法或诊断脚本。新构建 GUID 为 9d15a200f7e543fd8d01e9e3538b8304，实际构建与静态产物检查通过；4E2 再补充阶段 4 的独立运行诊断，若重建须使用新的报告及 GUID 对应结果。

## 主菜单与场景入口（UI1）

MainMenu 是独立场景，包含 ScreenSpaceCamera Canvas、菜单相机及 AudioListener、一个 EventSystem/InputSystemUIInputModule。MainMenuController 管理主页面/操作说明切换、异步加载 CombatSandbox 与退出；没有持久化菜单对象或全局事件总线，切场景时随旧场景清理。加载前检查场景可用性并禁用按钮，避免重复加载；进入战斗后无菜单输入模块或重复监听器。

MenuControls 是单独的 Input Actions 资产，包含鼠标 Point/Click、键盘 Navigate/Submit/Cancel。控制器实例化独立输入副本，禁用和销毁时释放模块、动作引用、副本及动态字体；失焦停用菜单输入并保持光标释放，回焦不自动启动练习。操作说明从既有 PlayerControls 的实际绑定生成，只对显示名称做中文转换，不启用 Gameplay 或修改共享资源。运行时与测试 asmdef 增加对已安装 UnityEngine.UI 程序集的引用，未变更包。

PlayerInputReader.Start 从不抑制鼠标的启动捕获改为 CaptureControl(true)：菜单切场时左右键必须释放后才能攻击；直接打开 CombatSandbox 的初次捕获也遵守同一规则。其他焦点、移动和战斗实现保持，原 151 项测试源码不改。

MainMenuSetup 用 Editor API 创建菜单/输入资产并重载验证，首建把 MainMenu 放到 Build Settings 首位并保持 CombatSandbox 启用，保留模板条目。正常重复安装只验证、不保存。显式修复方法只补空输入引用、拒绝覆盖非空自定义引用；布局修正方法只接受本轮初始坐标或已修正坐标，不覆盖自定义排版。新 BuildMenuWindows 入口复用完整阶段 4 校验链，再验证菜单并指定两场景；旧入口仍仅打包 CombatSandbox，菜单安装后不再改写全局启动顺序。本段未执行新的构建入口。

文字优先使用运行机器的 Microsoft YaHei 和 SimSun；未加入字体文件，详见 AssetSources。界面渲染不参与游戏规则。六组 MainMenuTests 覆盖鼠标、键盘、失焦、中文、两次进出场及按住鼠标的初次捕获，截图来自 Editor Play Mode 的真实 URP 相机离屏渲染，不能代替 Windows 程序运行或性能数据。

## 暂停与设置（UI2 / UI3）

PauseMenuController 是 CombatSandbox 场景内的 UI 所有者，执行顺序在输入之后、行为之前。Esc 打开时保存原 timeScale、取消蓄力并清空攻击缓存，PlayerInputReader.SetMenuPaused 停用 Gameplay、清空快照、释放光标，但不发送 GameplayDeactivated。已开始的攻击、闪避、敌人攻击、镜头和续势因此保留；组件显式跳过暂停中的帧逻辑，计时使用游戏时间。锁定切换冷却由 unscaledTime 改为 Time.time，命中闪色在暂停时停止。

失焦和 Esc 共用暂停流程。回焦后等待手动继续，再恢复原 timeScale 并重新捕获输入。菜单期间 R 和点击均不穿透。重开复用 CombatSandboxReset，返回菜单使用 Single 场景加载；禁用暂停所有者或切场景会恢复时钟并释放输入资源。

MenuResources 由每个菜单场景持有，统一实例化 MenuControls 输入副本、创建 UI 动作引用和加载系统字体，卸载时销毁，不使用常驻单例。战斗场景的 EventSystem 在未暂停时不激活；暂停和设置页为同级对象，共用该 EventSystem，切页不会禁用 UI 输入。

SettingsPanel 只维护编辑草稿和显示确认事务。主菜单/暂停菜单各有一个序列化实例，使用同一组件与 GamePreferences：返回丢弃草稿，应用保存到 PlayerPrefs 的 UnityARPG.Settings.v1 JSON；显示变更先 Preview，15 秒内确认才 Commit，Esc、恢复按钮、超时、失焦或界面卸载回退。倒计时用 realtimeSinceStartupAsDouble，暂停中仍推进。恢复默认只改草稿。

GamePreferences 保存灵敏度倍率（0.25–3，默认 1）、窗口/无边框全屏和显示尺寸；读取异常使用默认值，范围越界归一化。分辨率候选为不超过桌面的常用尺寸与当前桌面尺寸，默认不超过 1920×1080，非标准桌面保留可用尺寸。PlayerCameraController 启动应用本机显示设置一次，自由视角的原水平/垂直每像素参数乘倍率，不额外乘 deltaTime；锁定切换阈值保持不变。无边框全屏仍由桌面决定窗口尺寸，选定分辨率用于 Unity 渲染请求。

PauseMenuSetup 和 SettingsMenuSetup 通过 Editor API 接入并重载校验；已有安装重复执行只验证。FirstDeliveryBuild 的菜单构建入口增加两项校验与 Settings-UI3 标记，尚未执行新构建。未修改输入绑定、攻击配置、玩家 Prefab、Package 或 ProjectSettings。

## 基础战斗 HUD（UI4）

CombatSandbox 新增 CombatHUD 场景根对象，使用 ScreenSpaceCamera Canvas、1920×1080 参考缩放和 CanvasGroup。没有 GraphicRaycaster、EventSystem 或输入动作实例，所有 Graphic 不接收射线；暂停/设置显示时只把 HUD alpha 设为 0，继续后从真实状态恢复。玩家死亡仍显示 0 血及 R/Esc 提示，死亡菜单留 UI5。

CombatHudController 在 LateUpdate（执行顺序 100）读取战斗结算和相机更新后的 ActorHealth、TargetLockController、PlayerAttackController 与 ComboContext。玩家血条常驻；目标名称、血条与标记仅对应当前有效锁定目标，换锁才重新缓存 ActorHealth。LockableTarget 新增可编辑 DisplayName，只用于显示；场景三目标设为左侧练习靶、中央对手、右侧练习靶，不改变锁定筛选。

锁定标记取相机 WorldToViewportPoint，映射为 Canvas 锚点；目标不在屏内或位于相机后方时隐藏标记，仍保持有效锁定的顶部血条。短暂遮挡不在 HUD 触发解锁；实际有效性仍由原锁定系统决定。

蓄力条仅在 IsCharging 时显示，读取 ChargeProgress；松开、蓄满自动出招或中断后隐藏。续势仅在 DodgePreservationUsed、NextIndex>0 且固定 ExpiresAt 未到期时显示；倒计时读取 ExpiresAt - Time.timeAsDouble，按 0.1 秒向上取整，填充比例相对本次首次展示的剩余时间。HUD 不调用 Combo.Tick、OpenContinuation、Reset 或动作方法，重复闪避不会通过界面刷新期限。自然收招的普通连段窗口不标为续势。

血量文字仅在数值变化时重建，蓄力百分比和续势倒计时按显示精度变化时更新；目标组件不逐帧查找。字体复用 MenuResources 的系统字体加载方法，由 HUD 单独持有并销毁。操作提示来自 PlayerControls 的实际绑定，仅翻译显示名，不判断物理按键。

CombatHudSetup 通过 Editor API 添加场景 UI 和目标显示名，重载验证引用及无射线拦截；重复安装仅校验。菜单构建入口增加 UI4 校验和 HUD-UI4 标记，未运行新构建。没有改攻击、伤害、闪避、续势、Input Actions、Player Prefab 或工程配置。

## 死亡页与统一菜单收尾（UI5）

DeathPanel 是现有 PauseMenu 根对象下的同级页面，与 PausePanel、SettingsPanel 共用 Canvas、MenuResources 和一个 EventSystem。PauseMenuController 订阅玩家 ActorHealth.Died / Reset，管理 IsDeathVisible 与页面切换；没有新增常驻管理器或第二份 UI 输入模块。死亡规则仍由 ActorLifeState 执行，包括取消操作、停用行为、碰撞与 Visual，UI 不重复结算伤害或清连段。

死亡事件显示页面并释放光标，隐藏 HUD；若之前在暂停/设置，先 ReleasePause 还原原 timeScale 并隐藏设置，未确认显示预览由 SettingsPanel.OnDisable 回退。死亡页自身不把时钟设为 0，沿用死亡后的原游戏时间；既有动作由生命系统中断。没有继续或设置入口，Esc 不关闭死亡页。

PlayerInputReader 新增 IsDeathMenuOpen 和 SetDeathMenuOpen。菜单捕获清理共用 SetOverlayCapture：清快照、停 Gameplay、释放光标；死亡页只允许有焦点的 Control/ResetEncounter，无需重新捕获，不接受攻击、移动或鼠标点击捕获。IsMenuPaused 继续在输入入口屏蔽 R；死亡状态与暂停状态各自清理，不混用 timeScale。ActorHealth.Reset 关闭死亡页并以过滤鼠标的方式恢复控制，仅接入已有初始化/测试接口，不新增玩家复活技能。

死亡页打开或失焦后，MenuResources 的 Click/Submit 状态必须释放，且越过释放帧后才接受按钮；行为脚本不硬编码物理按键。默认选中重新开始，支持既有方向键/Enter；R 提示读取实际 ResetEncounter 绑定。回焦保持死亡页，先前按住的确认输入不能自动重开。

ChangeScene 与 Quit 复用暂停菜单流程，新增输入启用、reset.IsReloading 与死亡页确认就绪检查。R 在 CombatSandboxReset 的更新顺序先于 UI 按钮执行，禁用输入后，后到的按钮不会再次切场。卸载、所有者禁用与健康恢复都释放页面和输入标志；启用时仍然死亡则重新显示唯一页面。

HUD 在被死亡页遮盖时仍读取玩家生命数值，但保持 alpha=0；健康恢复或新场景后正常显示。DeathMenuSetup 通过 Editor API 绑定页面并保存重载，重复安装只校验；BuildMenuWindows 增加 Death-UI5 标记和死亡页校验，本轮未执行构建。

## 菜单联合交付验证（UI6）

- 运行时架构和场景保持 UI5。本段新增测试分部 `PlayerLocomotionTests.UiDelivery.cs`，用同一完整流程在 1280×720、1920×1080、2560×1440 下验证菜单/HUD、输入命中和场景返回。
- `UiEvidenceCapture.View` 仅供 Editor 测试：临时设置离屏 RenderTexture，按现有 CanvasScaler 的参考尺寸与匹配值计算缩放，刷新文字网格与 HUD 标记，结束后恢复相机、画布和缩放器。它不模拟 Windows 桌面尺寸或 DPI；现有 16:9 场景之外的布局未验证。
- 截图通过 `-uiEvidenceRoot` 指定本次目录，未指定时按 UTC 时间新建 `Docs/Evidence/EditorRuns` 子目录。主菜单旧截图入口也共用该工具，后续回归不再覆盖历史阶段图。
- `FirstDeliveryBuild.BuildMenuWindows` 先校验两场景全部 UI 与续势配置，再按 MainMenu、CombatSandbox 顺序生成独立 Windows64 Mono 开发版；报告增加实际场景清单，阶段标识为 Menu-UI6。构建不执行安装或覆盖已安装资产。
- 193 项通过，UI6 包 GUID 为 `af8985c727554e17a36959274e44b79c`。独立 Player 运行和诊断扩展留 UI7；构建、Editor 模拟输入与实体键鼠结论分开记录。

## 独立菜单与续势验证（UI7）

`FirstDeliveryValidation.Menu.cs` 扩展既有开发构建诊断。显式传入 `-unityarpg-validate-menu` 才创建持久诊断对象；普通启动不会注入设备、改设置或自动操作。先经真实 UI 输入模块从 MainMenu 进入 CombatSandbox，再复用移动、攻击和真实敌人诊断，补充取消/续势、暂停设置、死亡按钮重开、返回和退出。运行时玩法与序列化场景没有更改。

菜单相机可能没有 MainCamera 标签，截图选取当前实际相机；切场检查包含战斗期间暂时停用的 EventSystem。这两处诊断假设在实际运行中修正，失败证据保留。

第一进程通过设置滑条保存灵敏度，第二进程用 `-preferencesBackup <首轮备份路径>` 读取并核对持久值，再恢复测试前的设置键。备份只涉及 UnityARPG.Settings.v1；异常退出路径也恢复。菜单按钮触发 Application.quitting 时写最终报告，外层另核对真实进程退出码。按 `BuildMenuValidationWindows` 重建，菜单诊断报告、boot.config、PlayerRun 共同对应 GUID `7d757d93bebd42d48c708d8fcf595894`。

## 通用按键提示基础（G1a，2026-12-01）

InputBindingLabels 只负责将 InputAction 的有效路径转换为界面文本，集中处理鼠标简称、左右修饰键、组合绑定、多个备选及未绑定状态，不读取输入状态。PlayerInputReader 的 GetBindingLabel 优先读取自身 runtimeActions；BindingRevision 在所属输入资产绑定变化及重新启用时更新。OnDisable 解除 InputSystem.onActionChange 订阅。

CombatHudController 缓存玩家输入组件，仅版本改变时重建按键提示，保持常规帧不重复分配提示字符串；原 gameplayActions 字段保留为兼容回退，不破坏已有序列化引用。死亡页以相同版本机制更新重开键。MainMenuController 使用同一格式化函数；G1b1 起持有独立的 bindingActions 副本，读取保存的覆盖，在销毁时释放，序列化 gameplayActions 仍作为模板保留。

G1a 本身提供提示基础，保存与冲突校验后续由下述 G1b1 承担。G1a 许可证恢复后已由 Unity 完成导入、编译及两份新增 meta 生成，完整 PlayMode 198/198 通过，覆盖运行时事件刷新、禁用/重启与场景重载隔离。已检查该轮 1080p 操作说明、HUD、死亡页渲染图；自定义长绑定的布局、实体键鼠及新 Windows 包仍未验收。

## 改键草稿与本机保存（G1b1，2026-12-01）

BindingSettingsDraft 从现有 PlayerControls 的动作、方向子绑定和稳定 binding ID 建立 12 行配置。草稿只保存键路径，不修改传入资产；TrySetBinding 对整个候选集合规范化与查重后才写入。丢弃草稿即取消，RestoreDefaults 仅修改草稿。移动/重开限定键盘，其余支持键盘单键及鼠标五键；Esc、Look、Capture 不在编辑集合中。

BindingPreferences 将版本号和非默认的 ID/path 写入独立 PlayerPrefs 键 `UnityARPG.Bindings.v1`。读取时校验格式、版本、大小、ID、重复项、有效控件和冲突；任一异常则整组使用默认值，并返回 LoadError，保留原保存内容供用户通过后续页面明确恢复。不会把部分有效字段写入当前输入。路径通过已安装 Input System 的 Keyboard 布局规范化，别名不能绕过冲突检查，也不要求当前存在实体设备。过期草稿不能覆盖已由其他保存操作更新的设置。

保存成功后局部 Changed 事件通知 PlayerInputReader 与 MainMenuController 重新应用；禁用时退订，再启用以 Revision 补读遗漏更新。ApplySaved 只修改调用方持有的副本，并保留各动作原来的启停状态；角色同时清空本帧快照和开启恢复输入过滤，不解除暂停或变更动作进度。HUD/死亡提示继续通过 G1a 的 BindingRevision 刷新。新角色/菜单在 Awake 读取本机设置，未保存的直接运行时覆盖仍随场景销毁消失。

G1b1 没有新增 MonoBehaviour 管理器、场景字段或 Input Actions 资产修改；页面与按键捕获由下述 G1b2 接入草稿接口。

G1b1 完整回归 225/225 通过，其中新增 23 个数据校验用例与 4 个场景集成用例。保存、重新读取及场景重载使用同一 Editor 进程；跨进程与真实键鼠仍需独立验证。

## 改键页面与捕获（G1b2，2026-12-01）

SettingsPanel 持有 BindingSettingsPanel 子页面与入口。进入时禁用外层设置控件、创建 G1b1 草稿；返回恢复外层选中项并丢弃未应用修改。主菜单和暂停菜单仍负责焦点与 UI 模块启停，依据 BlocksMenuInput 屏蔽捕获期间的菜单输入。SettingsPanel 的 Esc 先返回子页面，再返回上层菜单；死亡或关闭设置会清理子页面。

BindingSettingsPanel 的捕获状态为 Idle → WaitingForRelease → Listening → Finishing → Idle。点击或 Enter 打开捕获后，先等待所有旧键鼠按钮释放；Listening 使用 Input System 1.20 的 RebindingOperation 仅采集键鼠按钮，不写入玩法动作。路径交给草稿校验，冲突时保持原值。Cancel 动作从 MenuControls/UI/Cancel 克隆取得；Esc、失焦、10 秒实时时钟超时均取消。Finishing 等新键释放后才允许菜单继续操作，避免同一次 Enter 或鼠标事件重复确认。关闭、禁用、死亡或卸载会 Dispose 捕获和 Cancel 动作，不留下监听。

InputBindingLabels 增加路径格式化入口，草稿页面与实际动作提示共用鼠标、侧键和修饰键命名。BindingSettingsSetup 通过 Editor API 向 MainMenu 与 CombatSandbox 添加入口、两列 12 行控件及引用；已有页面时只验证。菜单构建入口增加改键页面预检。本段不新增全局管理器、包依赖或新的玩法输入资产。

MenuResources 只在 UI 动作副本上设置 Point.wantsInitialStateCheck：PassThrough 默认不检查初值，过去同位置鼠标在重新载入/启用后没有坐标变化事件，Point 保持零值；现在启用即读取现有位置。Click、Submit 和玩法按钮不启用该选项，保留原有防误触语义。完整 236 项回归覆盖旧功能、捕获中断、同位置点击及布局。

## 共用场景流程（G2，2026-12-01）

Core/SceneTransition 为主菜单开始、CombatSandboxReset 重开及暂停/死亡返回提供同一 TryLoad 入口。先检查场景是否可加载，再申请 Single 模式的 AsyncOperation；申请期间和操作未完成时拒绝第二个请求，完成事件释放引用。进入 Play Mode 的 SubsystemRegistration 清理静态状态，无常驻 GameObject、进度存档或新增场景。

入口返回成功后才停用旧输入。MainMenuController 禁用按钮和 UI 模块并显示进入提示；CombatSandboxReset 设置 IsReloading、停用角色输入后发出 ReloadStarted；PauseMenuController 订阅该事件，关闭设置/死亡页、恢复原暂停倍率，将已有暂停页用于显示加载状态并禁用按钮。返回主菜单也使用同一显示流程，HUD 依据 IsTransitioning 隐藏。

场景不可加载、申请返回空操作或同步异常时，TryLoad 返回中文原因并释放申请锁，调用方不进入加载状态。主菜单保留可操作按钮；暂停/死亡仍停留原页面。战斗快捷重开失败经 ReloadFailed 打开暂停页显示原因，可继续战斗、重试或返回；禁用时退订局部事件。原动作与死亡规则仍由既有控制器维护。

这里只报告可观测的请求失败。Unity AsyncOperation 不提供本流程所需的可靠异步错误/取消结果；未实现加载超时取消、底层加载挂起恢复或虚构百分比，相关限制在测试记录中保留。

## 菜单提示音（G3a，2026-12-01）

MainMenu 与 CombatSandbox 的菜单根各有一个 MenuAudioFeedback 和独立子音源。MenuResources 初始化时先绑定当前全部 Button（含默认关闭的设置/改键/死亡子页），随后控制器注册行为，因此关闭页面、开始切场前可以提交提示音。返回类按钮由序列化引用选择返回音，其余有效按钮使用确认音；这里表示按钮响应，不表示保存或加载必然成功。

播放前同时检查按钮激活/可交互、UI 输入模块启用及菜单控制器的许可；暂停侧复用 CanUseMenu 的死亡旧输入释放保护。Esc 在控制器实际执行返回时播放一次返回音，改键捕获中的 Esc 不穿透。鼠标悬停、初始选中、导航、滑条拖动和自动回退不播放提示音。提示不读取物理按键、不改变 Gameplay 或战斗规则。

AudioSource 为 2D、非循环、禁止自动播放，初始音量 0.5；运行时 ignoreListenerPause=true，时间暂停不阻止菜单声音。一次只播一个短音，快速操作覆盖前音，不累加声道。切换子页保留音源，失焦/菜单禁用停止，卸载时退订按钮并销毁；不创建跨场景常驻对象，切场可能截断最后短音。

MenuAudioSetup 生成并导入两份 PCM WAV、用 Editor API 接入场景并重载验证；已有资源与接线只校验，不覆盖调参。构建菜单预检加入音频引用检查。G3a 没有游戏内音量/静音/保存项，后续 G3b 再接；素材来源见 AssetSources。

## 主音量与静音（G3b，2026-12-19）

主菜单与暂停菜单复用 SettingsPanel 的应用与返回流程。音量草稿记录 0–100 的整数百分比和独立静音开关。滑块、静音和恢复默认即时预览到 AudioListener.volume，静音保留原百分比。试听复用 MenuAudioFeedback 已绑定的确认音，音源原有音量继续生效。退出设置或卸载时恢复已应用的音量。

GamePreferences 在既有 UnityARPG.Settings.v1 JSON 中保存 volumePercent 和 muted。读取时先填默认值，再覆盖已保存字段，兼容缺少音量的旧记录和显式保存的零。应用显示与音量的组合变更时沿用同一笔显示确认事务，保留设置后一并写盘，取消、超时或失焦一起回滚。AudioSettingsSetup 负责安装两个场景的控件和检查引用，FirstDeliveryBuild 在包含菜单的构建前调用同一检查。

## C1a 首段轻击配置（2026-12-27）

1. 当前单玩家场景中，PlayerAttackController.Awake 通过 PlayerAttackConfigLoader 从 Application.streamingAssetsPath 下的 Config/PlayerAttack.json 读取 UTF-8 文件。R 或菜单重开重载场景并重新读取。每次进入运行时通过 SubsystemRegistration 清除跨局加载器，避免沿用上次运行的缓存。
2. 使用工程已解析的 Newtonsoft.Json 3.2.2 校验数据。schemaVersion 只接受整数 1，省略时按第一版兼容。light1 和 damage 可以缺省，damage 为 null 时使用原资产，数值需为有限非负数。重复键、未知项、错误类型、非法数值或读取错误会提示路径与原因，并返回本次运行上一次完整有效的快照，冷启动回退到资产。
3. PlayerAttackConfig 为只读覆盖值。EvaluateHits 在单次范围查询前调用 ResolveDamage，首刀的段号为 0，其他轻击与段号为 −1 的重击仍返回 AttackDefinition.Damage。DamageReceiver 继续处理免伤和实际扣除。数值 0 沿用原来的零伤害拒收规则。文件只在开局读取，首刀覆盖不修改共享资产、场景或 Inspector 引用。

## C1b 五招伤害配置（2026-12-27）

PlayerAttackConfigLoader 复用 v1 的字段校验规则。五项都验证通过才替换快照，缺省字段从当前招式资产取值，任一项出错保留整份旧快照。第一次加载、有效覆盖值变化和回退时可在日志核对五项来源。

PlayerAttackController.EvaluateHits 把 CurrentKind、CurrentAttackIndex 和当前 AttackDefinition 交给 ResolveDamage。Light 用段号 0、1、2 对应 light1、light2、light3。普通突刺和蓄满突刺段号均为 −1，由最终出招类型 Heavy、ChargedHeavy 分别选择 heavy、chargedHeavy。兼容原轻击查询入口。敌人仍从自身攻击资产取值。

## C1c 五招时序与取消（2026-12-27）

PlayerAttackConfigLoader 在开局或重开时校验每招的可选覆盖项。PlayerAttackConfig.Select 统一选择对应的 AttackOverrides。BeginAttack 确定招式和段号后，ResolveTiming 按字段合并覆盖值与当前 AttackDefinition，生成只读值类型 AttackTiming。蓄满转为强化突刺时重新选择。Definition 仍指向共享资产，保留判定盒和默认值，运行时不克隆或写回资产。

PlayerAttackController.Timing 供阶段推进、跨帧命中、输入缓存到期、结束判断和诊断等待使用，结束或中断时清空。PlayerAttackPresentation 沿用 PhaseProgress 将三段进度采样到动画。PlayerDodgeController 经 CanCancelIntoDodge 查询本帧推进前的窗口，起点包含、终点排除。跨过生效段的帧仍先完成 LateUpdate 命中。蓄力耗时、输入缓存宽度、闪避自身时长和续势期限仍用原配置。

## C1d 闪避、续势与原地敌人（2026-12-27）

CombatConfigJson 统一读取 UTF-8、检查 v1 版本、重复键、未知字段、数值类型与范围。三个控制器通过各自的加载器在 Awake 读取一次，CombatConfigFile<T> 只在该文件完整解析成功时替换最近有效快照，SubsystemRegistration 重置运行会话缓存。PlayerAttackConfigLoader 保留原有入口。当前各文件独立回退。

PlayerDodgeController 持有 PlayerDodgeConfig。有效位移时间与免伤区间合并场景默认值后一并验证。PlayerMotor 仍只消费 FrameDisplacement，DamageReceiver 仍通过 IsInvulnerable 拒绝命中。PlayerAttackController 从现有闪避组件读取两个可选期限，缺省时使用自身字段。自然收招和取消走 OpenContinuation，首次有效闪避可经 TryPreserveThroughDodge 延长截止时刻。ComboContext 仍负责到期与禁止重复续期。

EnemyAttackController 用 EnemyAttackConfig 覆盖侦测距离和间隔，经 AttackOverrides 与绑定的 AttackDefinition 合并阶段时间。PhaseProgress 与命中时序使用同一份 Timing。HitCenter 和 HitHalfExtents 同时供物理查询与 Gizmos 使用，遮挡射线起点随判定盒中心高度变化。玩家先结算、敌人出手后不追踪、多帧只伤害一次的规则保持。

## C1e 单局配置快照（2026-12-27）

当前单玩家灰盒由 PlayerAttackController.Awake（−60）发起一次 CombatConfigLoader.Load。加载器读取三份 UTF-8 文件，分别交给 PlayerAttackConfigLoader.Parse、PlayerDodgeConfig、EnemyAttackConfig 校验。闪避免伤区间校验从 PlayerDodgeController.DefaultWindow 取得反序列化的默认值，无需等待它的 Awake。三份 revision 相同或全部缺省时才构造 CombatConfigSnapshot 并替换 lastValid。

PlayerAttackController 使用 Snapshot.Attacks 和 Snapshot.Dodge，PlayerDodgeController（−45）复用同一引用。EnemyAttackController（−40）经已绑定的玩家读取 Snapshot.Enemy。三处控制器均不在 Update 读取磁盘。独立的 PlayerAttackConfigLoader.Load 保留给既有单文件读取与兼容测试。正式对局只接受整组加载结果。

重开经 CombatSandboxReset 和 SceneTransition 重新创建玩家。最近有效快照保留到本次运行结束，SubsystemRegistration 重置加载器。ConfigVersion 是 v1、可选修订号和三份 JSON 按固定顺序紧凑序列化后得到的 Hash128。UsedConfigFallback 表示本次是否回退。摘要不包含场景默认值或代码，复现应同时核对构建 GUID。首轮失败时使用 v1/defaults，之后修复并重开可恢复。

开发版显式参数 `-unityarpg-validate-config` 启动 FirstDeliveryValidation.Config。验证程序只读取随包配置，通过证据目录的标记与 [外部验证脚本](../Tools/Verify-CombatConfig.ps1) 同步。脚本在独立副本改值，普通启动不执行验证，也不会写回游戏配置。

## 动作许可与中断基线

C2a（2026-12-27）沿用现有组件。PlayerInputReader 采集 Input Actions，PlayerActionRules 统一检查控制状态，按优先级处理同帧请求。攻击和闪避分别维护阶段，ComboContext 只持有连段进度与截止时间。各系统不重复读取物理按键。

| 每帧顺序 | 实际职责 |
|---|---|
| −100 输入，−95 暂停，−90 重开 | 输入先清空快照再采集。暂停清除操作快照，重开成功停用旧输入。两者均先于动作选择 |
| −60 攻击 | 检查游戏输入、硬直和时间步长。按推进前的攻击进度标记本帧取消资格，空闲或闪避时推进续势。ResolveAttackOrStartDodge 先尝试合法闪避，失败后继续处理攻击。蓄力阶段仅推进蓄力或释放 |
| −50 相机，−45 闪避 | 本帧相机更新后，闪避仅在首帧确定方向，随后按位移窗口积分。攻击组件单独停用时，闪避组件仍通过同一规则入口接受请求 |
| −40 原地敌人，0 运动 | 敌人推进阶段。PlayerMotor 统一提交水平运动、闪避和重力 |
| LateUpdate | 攻击先按跨帧区间结算再衔接或收招，闪避在 Motor 提交最后一帧位移后结束。敌人随后判定，表现组件最后采样 |

### 许可与恢复

| 场景 | 规则与调试入口 |
|---|---|
| 闪避请求 | StartBlockReason 按组件、输入、硬直、运动与生命、当前闪避、接地、冷却、攻击取消窗依次报告当前首个阻止原因。CanStartDodge 以 None 为准。CanCancelIntoDodge 仅标记攻击侧窗口，TryCancelIntoDodge 另查完整闪避条件，拒绝保留原攻击与缓存 |
| 同帧攻击 | 合法闪避成功后不再处理轻重击。拒绝闪避则继续考虑重击和轻击。轻重同时按下优先已配置的重击，未配置重击时仍可轻击。轻三不能缓存下一轮轻一，仍可转重击。攻击缓存只留最近的合法请求 |
| 成功受击 | 攻击、闪避和硬直分别监听 DamageReceiver.HitReceived。攻击和硬直共享 CanReact 判断，不依赖回调先后。有效受击清攻击、缓存、连段和闪避，停止水平运动。免伤拒绝命中时不发送事件 |
| 暂停 | 清攻击缓存，取消蓄力，已出手的攻击和闪避冻结，续势截止时间保持。恢复后不补发按住的攻击 |
| 失焦与控制封锁 | 失焦冻结已开始动作，取消未完成蓄力并清空请求。死亡或禁用触发 GameplayDeactivated。硬直和闪避期间不储存被拒的攻击 |

## 轻重击组合输入

C2b（2026-12-27）沿用 LightAttack、HeavyAttack 和现有改键存档。PlayerInputReader 在运行时动作的 performed、canceled 回调记录按下与松开时刻。PlayerActionRules 先处理合法闪避，闪避和蓄力期间不接受新组合。每个 PlayerAttackController 持有独立的 AttackChordResolver，暂存的首键不占用连段或攻击缓存。

| 条件 | 处理 |
|---|---|
| 无接收方、窗口未开或未配置重击 | 新按下直接按原规则处理。当前灰盒没有派生接收方，同时按下仍优先已配置的重击 |
| ChordHandler 的 IsWindowOpen 为真 | 轻重任一键可作首键。两次按下的设备事件间隔以微秒精度比较，包含容差上限。按第二键时首键仍须有效，两次独立点按保留单键语义 |
| 组合成立 | 清首键及攻击缓存，ConsumeAttackChord 消费两键，忽略这次按住与松开，仅调用一次 IAttackChordHandler.OnAttackChord。接收方负责资源和动作，拒绝后也不重放原按键。同帧先松开再重按可发起新请求 |
| 先松开、到期、窗口关闭或攻击本帧结束 | 未配对时提交首键，按原动作许可处理后续请求。空闲时等待的对局时间计入蓄力，已在攻击中则从原缓存寿命扣除，衔接成功后才开始蓄力 |
| 受击打断、合法闪避、暂停、控制失效、禁用攻击、替换接收方或改键 | 丢弃候选，恢复后不补发。改键通过 BindingRevision 识别 |

调试可观察 HasPendingChord、ChordWindowMs、BufferedAttack 和 ChargeElapsed。[PlayerAttack.json](../Assets/StreamingAssets/Config/PlayerAttack.json) 根字段 `chordWindowMs` 接受非负整数毫秒，缺省或 null 取 70。设备时间只用于比较输入事件，等待、缓存与蓄力统一用对局时间。派生入口目前由 PlayMode 测试接收方验证，实际太刀派生在 C5 接入。前摇方向与闪避短缓存留给 C2c。

## 攻击方向与闪避缓存

C2c 沿用攻击 → 镜头 → 闪避 → 运动 → LateUpdate 命中的顺序。PlayerAttackController 出招时把逐招限角交给 PlayerMotor.BeginWindup，每个更新只传递本帧实际经过的前摇时长 WindupStep。PlayerMotor 以起手朝向为中心，先限制目标角，再按原转速转向。地面自由状态读取镜头相对移动方向，锁定状态跟随同一目标，切换或丢失后停止修正。蓄力不转，空中不修正，生效与后摇不再采纳方向输入。判定盒沿用最终角色朝向。

PlayerDodgeController.TryConsumeRequest 只在冷却将结束或非空取消窗将开放时记录一次按下。HasBufferedDodge 标识尚未过期的意图，保持按键或重试均不续期。以对局时间判定截止，恰好到期即失效。真正发动前复核 StartBlockReason，随后用本帧镜头和移动输入取方向。受击、失焦、暂停、改键、运动失效、禁用、重置和成功提交其他动作均清理或使旧请求失效。

攻击推进前的取消资格仍决定本帧能否取消。若本帧跨入窗口，先完成命中判定，下一帧再检查意图和当时条件。攻击缓存仍只留一个请求，闪避成功才清掉攻击缓存与组合候选。

## 体力与偿债

C3a 的 CombatConfigLoader 在原来三份 JSON 之外读取 Player.json。四份文件采用统一 revision，校验全部通过才发布 CombatConfigSnapshot。PlayerResourceConfig 保存上限、恢复与费用。PlayerAttackController 在 Awake 建立独立的 PlayerStamina，角色生命 Reset 时复位，销毁时解订。

- BeginRequest 和实际衔接都检查 CanAct。BeginAttack 在推进连段前按下一刀索引扣费。蓄力占用动作但不扣费，松开或自动蓄满后只为最终突刺付费。中断已出手的动作不退款。
- 闪避资格增加 Exhausted。TryBeginDodge 在取消资格通过后才扣一次。正余额可透支，恢复和 Restore 直接增加真实余额并封顶。HUD 数字对正余额向上取整，负值显示零。
- PlayerMotor 每帧根据能否移动和奔跑意图推进 Step。普通移动允许恢复。攻击、闪避、硬直、失去控制和实际奔跑时不自然恢复。延迟从消耗时起算，可在动作中经过。时间跨越延迟时只计算剩下的部分。奔跑最多消耗现有余额，最后一帧按可支付比例混合目标速度，跑空后停止方向输入或松开奔跑再启动。
- CombatHudController 在运行时沿用生命值标签与轨道创建体力显示，不写回场景。暂停菜单和死亡页共享既有 CanvasGroup 可见性。

## 格挡与破防

C3b 在 PlayerControls 的 Gameplay 下增加 Defense 按钮，默认 F。PlayerInputReader 提供按下、保持状态。BindingSettingsDraft 在原有十二个操作后追加防御，主菜单与暂停页运行时补齐旧场景的第十三行。旧覆盖占用 F 时保留原操作，防御有效路径留空，补配后按原流程保存。新草稿仍拒绝重复键。

PlayerActionRules 先尝试合法闪避，再处理防御，随后处理组合和单键。地面空闲或进入取消窗口才能举刀，提前按住至合法时可转格挡。举刀清攻击缓存，保留自然连段倒计时，普通格挡命中才清连段。灰盒使用突刺准备姿势和左上状态文字，防御可走动，不能奔跑。

EnemyAttackController 的原地攻击带位置调用 DamageReceiver.TryReceiveMeleeDamage。先检查存活和免伤，再由 PlayerDefense 计算水平方向夹角。成功格挡返回已处理，敌人标记本刀已命中，不触发生命扣除或普通硬直。正面体力不足时 TryBlock 只耗尽正余额，保留负债。破防按比例提交一次伤害，PlayerHitReaction 改用独立的破防时长。背后及侧面仍按普通伤害处理，原先无方向的直接扣血入口不自动判为正面攻击。

[Defense.json](../Assets/StreamingAssets/Config/Defense.json) 加入配置组，五份配置统一版号及错误回退。guardAngle 为总角度，guardCost 为原地敌人默认单次格挡消耗，guardRecovery 为每秒恢复，breakDamageRatio 为实际受伤比例，breakStun 单位为秒。

## 弹反与续势刷新

C3c 共用 Defense 动作。PlayerActionRules 在合法闪避之后调用 UpdateDefense。只有当前允许防御的新按下启动弹反，进入窗口后松开仍保留到截止点。持续按住提供普通格挡，无法自动开始第二次弹反。提前按住跨过前摇只能转格挡。失焦、暂停、换键、受击和闪避清正在等待的弹反。

PlayerDefense 只对来自正面的可防近战执行弹反。成功一次即消费窗口、解除失败冷却、恢复体力，调用 ComboContext.RefreshAfterParry。先按实际对局时钟淘汰已过期的下一刀，再把仍有效的截止延长到至少成功后 1.8 秒。原闪避保留标记不重置。左上角显示瞬时成功提示，续势条也读弹反延长期限。默认窗口 0.16 秒，错过后冷却 0.4 秒，恢复 10 点。成功次数通过 SuccessfulParries 读取。敌人架势和玩家战意尚未接入。

## 近战命中采集

C4a 抽出 MeleeHitCollector，攻击双方各持有一个实例。Begin 在实际起手时增加 AttackSequence，蓄力与输入缓存不增加。Advance 检测本帧是否经过生效段，记录相交区间起点的对局时间。查询仍使用本帧角色和碰撞体的位置，没有做历史姿势回放。LastHitTime 仅在实际处理了命中时更新，下次出招前保持可读。

Collect 用 32 个可复用缓冲位查询碰撞体，跳过自身、非指定目标及被障碍遮挡的接触。seen 按受击者对本帧去重，committed 记录本刀已处理的受击者。一个子碰撞体被挡住仍会继续检查其他可见部位。每条 MeleeContact 固定来源、序号、生效时刻、落点对象、来源位置及伤害。免伤拒绝后允许下一生效帧再检查，格挡或弹反成功则消费本刀。中断与新出招清除旧候选。C4a 阶段仍沿用双方原来的 LateUpdate 顺序。

## 同刻命中与练习对战结果

C4b 在玩家启动时建立局部 MeleeExchange，中央主动敌人登记为本场对手。运动完成后，MeleeExchange.LateUpdate（−85）分别取得玩家和敌人的候选。两侧攻击脚本随后只处理收招、衔接和失效。不再由双方各自调用物理命中结算。

1. 采集器按对局时间提供 ContactTime。两者差超过 1 微秒时先提交较早的一侧，再发布该组通知。受击或死亡会结束被打断的攻击并撤销尚未生效的候选。
2. 同刻时两组先分别写入生命和命中计数。DamageNotice 延后分发死亡、受击和破防。首次回调读到双方的最终血量。原先的直接伤害接口同步写入和通知。
3. Outcome 记录 Ongoing、Victory、Defeat 或 MutualDefeat。一次对决最多派发一次 Decided。双方同刻致命时死亡菜单显示“同归于尽”。练习场击败中央敌人后可继续练习，静止靶死亡不代表胜利。重建场景或重置角色可复位。独立挑战结算与持久化将在后续阶段接入。

## 冲击、抗打断与敌人架势

`MeleeHitCollector.Begin` 绑定该次攻击的 `AttackImpact`，敌方攻击还带有来源控制器。按接触时刻查询目标抗打断等级，避免跨帧进入后摇后丢失生效段保护。`DamageReceiver` 分开发出受伤反馈和 `Interrupted` 通知。普通伤害只有冲击等级严格较高才中断，直接伤害保留强制中断。受保护时照常扣生命、结算削架势，致死优先。

中央敌人的 `EnemyAttackController` 持有独立 `EnemyPosture`。受击按招扣减，成功弹反向来源扣一次。稳定时最后一次有效削减重置恢复延迟，跨过延迟的帧只恢复超出的时间。剩余生命高于 75%、50%、25% 和其余区间的恢复倍率分别为 1、0.8、0.6、0.4。清零强制打断并依次进入踉跄、可处决、起身，期间受到攻击不重开窗口，结束或生命重置回满。当前仅有可处决阶段，实际处决动作待接入。锁定中央敌人时 HUD 显示架势，静止靶和玩家没有此条。

## 太刀四连击与踏步

C5a 的 PlayerAttackController 按场景实际绑定给 ComboContext 传入段数，保留旧单刀和三刀场景的兼容路径。第四刀启动时下一段归零，后摇不缓存循环轻击，允许衔接突刺。通过 PlayerAttackConfig 按索引解析逐招参数，PlayerStamina 只在提交时收费。

每帧将 [上一时刻，本帧时刻] 和生效区间求交，用交集占生效时长的比例计算本帧位移。PlayerMotor 先做最后一段前摇转向，再合并重力与踏步，调用一次 CharacterController.Move。接触箱使用移动后的位置，未做沿途连续扫掠。Animator 的 Katana1～4 片段仅驱动武器支点，仍按三个阶段归一化采样，没有根运动。

## 战意收支

FightingSpirit 按本局 SpiritConfig 建立。每次真正起招前读取 ComboContext 的闪避保留和弹反刷新标记，再推进连段。命中采集器仅对已接受的接触通知出手方。每次起招独立创建值类型 SpiritReward，记录本招已给的最高额度。先挡后中补差，先中后挡不再给分，重复碰撞、无敌及空挥不能叠加。格挡比例作用于基础与续接奖励之和，首领实际举剑格挡仍待实现。PlayerDefense 成功弹反单独计入战意。

Current 是余额，Gained 为实际入账，Overflow 为超出三格的量，Spent 记录主动支出。死亡只清掉余额和未完成的招式奖励，生命重置再清统计。TrySpendLevel 余额不足时原样返回。HUD 按余额除以每格点数刷新三个独立填充区，不修改战斗数据。

## 闪避与弹反派生

TechniqueWindow 使用对局时钟，只有闪避自然结束或成功弹反才开放窗口，最近一次实际前置覆盖上一次。新防御、受击中断、重新蓄力、暂停及控制失效清理窗口或缓存。AttackChordResolver 识别后消费两键及相关释放，PlayerAttackController 在地面重新检查控制权和费用。PlayerStamina.TryTechnique 足额时才扣一格战意与相应体力。窗口内等待组合的单键仍服从闪避优先级，已提交单键会清除闪避缓存。

追风斩先由 ComboContext 暂存仍有效的下一刀。实际伤害接触归还段号并标记本次保留已使用，收招只开自然期限。空挥、被格挡或中断不归还。断势斩启动即清空。两招共用原有时序、运动和接触链，战意基础奖励均为零。

## 纳刀与拔刀斩

KatanaStance 分开维护排队、准备、待发。普通轻击中可提前输入，收招后另留 0.6 秒。入姿只检查体力，允许零战意和空挥。排队时保持完整轻击，受击、闪避、防御或暂停丢弃排队。轻击自然结束时先按通用规则开启续势，再进入纳刀，收招后新按组合也可进入。第四刀没有下一段，仍有同样的纳刀窗口。

准备与维持均用对局时间，跨过准备末尾只计算超出部分的维持体力。PlayerMotor 限速且停止奔跑与回体，PlayerAttackController 在准备完成后先判闪避，再处理出刀。拔刀斩独立判定，命中按 FightingSpirit.drawSlash 计奖，恢复后回到持刀姿态。受击打断或失去控制时退出。

## C5e 居合识破

- C14 起，`PlayerAttackController.UpdateStance` 在 `KatanaStance.Ready` 接收新重击，`IaiCounter.Prepare` 记录按下时刻并立即开放普通识破。接触时 `TryIaiCounter` 确认普通出手并奖励战意。短按松开不刷新窗口，提前结束普通等待时用 `StartOffset` 保留已走过的前摇时间。
- 首窗结束且有整格时，`ShouldRelease` 根据持有格数和三个阈值限制可用阶数。蓄势中不保护，松键才由 `Begin` 调用 `FightingSpirit.TrySpendLevels` 扣除所选整格并开释放窗口。普通失误跳过斩击采集，蓄势失误按配置比例结算。统计分为 `IaiNormal`、`Iai1`、`Iai2`、`Iai3`，每种分别计出招、识破、命中和实际扣血。
- 识破窗结束不晚于前摇结束。敌人推进攻击后，`MeleeExchange.ResolveIaiWindow` 对窗内的生效时刻先采样一次。通过 `DamageReceiver` 识破后，`PlayerMotor` 才用实际方向、距离及生效段重叠比例向前踏步。同帧不重复采集这次来击，其他交锋保留在 LateUpdate 按接触时间结算。
- 保护仅从成功接触开始，受保护的后续近战命中被消费。识破和反击命中分开处理，`IaiSlash` 沿用真实判定盒、遮挡和单招去重。敌招的 `canIaiCounter` 只控制能否触发识破。
- `PlayerAttackPresentation` 采样 IaiFlash、IaiCross、IaiTrace，`IaiBladeTrail` 复用三条 LineRenderer，在世界坐标记录最近的刀路，收招消退，中断清空。HUD 只读招式与结果，战斗逻辑不查询动画事件。

## G4a 骨架验证边界

[HumanoidRigValidation](../Assets/_Game/Editor/HumanoidRigValidation.cs) 在独立预览场景读取有效的人形 Avatar、必要关节和渲染器，分别转动双前臂和小腿，对比 BakeMesh 顶点和四肢末端位置，再验证复位。只操作预览实例。[试用包检查入口](../Assets/_Game/Editor/HumanoidRigValidationCheck.cs) 单独处理资源来源、5 个专用刀鞘节点及随包动作。两个工具均在 Editor 目录。

[SamuraiRigTests](../Assets/_Game/Tests/PlayMode/SamuraiRigTests.cs) 从本地预制体实播两套原生动作。C5e 的玩家、动画控制器、PlayerMotor、相机和战斗判定均未改动。后续 G4b 将在表现层绑定人体挂点，避免战斗规则引用试用模型的骨骼名称。

## G4b–G4d 练习场的骨架表现

[PlayerAttackPresentation](../Assets/_Game/Scripts/Combat/PlayerAttackPresentation.cs) 在 Player/Visual 下保留已有 Animator、WeaponPivot 和灰盒刀。Start 默认加载 [KatanaPractice](../Assets/_Game/Resources/KatanaPractice.asset)，创建 Fighter 子节点。命令行传 `-unityarpg-graybox` 或缺失角色引用时沿用灰盒。运行时可通过组件上下文菜单切换，复用已有实例、清理刀光并重新采样步态。骨架模式只关闭灰盒渲染，旧武器支点继续采样，保持既有动画调试入口。受击闪色通过 TargetHitFeedback 的材质属性块传给角色。

1. [KatanaRig](../Assets/_Game/Scripts/Player/KatanaRig.cs) 禁用根运动，采样试用角色原生拔刀的 0.91 归一化时刻，保留握姿、手指和辅助骨参考旋转，随即停止子 Animator。隐藏原模型中五个刀鞘配件。右手、左手与骨盆分别提供握刀、辅助握点和腰鞘位置，刀只在右手与鞘口之间换父节点。
2. [KatanaMotion](../Assets/_Game/Scripts/Player/KatanaMotion.cs) 在 LateUpdate 从实际平面位移计算步相。攻击用 C# 的前摇、有效和收招进度，纳刀用 Stance.Progress，受击和闪避优先。暂停时沿用上次姿态。每次从参考旋转求解躯干、锁骨、肘膝和手脚，限制在实际臂长与腿长内，持刀点和辅助目标用同一局部坐标系测量。
3. PlayerMotor 仍独占位移。角色没有新增碰撞体，刀光按刀身长度采样。命中、踏步、识破、中断和资源扣除沿用既有控制器。换外观时先查 [角色配置](../Assets/_Game/Scripts/Player/KatanaRigProfile.cs) 的预制体、握姿、原配件名、袖骨、握距和腰鞘偏移。不同头身比例还需校准姿态坐标和脚轴，再跑 V14。
4. 开发包仅在配置验证模式固定模拟步长。[验证入口](../Assets/_Game/Scripts/Diagnostics/FirstDeliveryValidation.Config.cs) 采集阶段、相对帧、位置、伤害、体力、战意和中断。[独立副本脚本](../Tools/Verify-CombatConfig.ps1) 复原配置，核对同一构建的两组记录。

## C6a 药剂与重开入口

- [HealingSetup](../Assets/_Game/Editor/HealingSetup.cs) 只在旧版默认绑定与约定 ID 都匹配时迁移输入。Gameplay/Heal 与旧 Control/ResetEncounter 使用不同标识。BindingPreferences 忽略退役 ID，先核对已有覆盖，再检查喝药和防御的默认键冲突。BindingSettingsDraft 允许逐项补配，仍有缺键时不保存。普通玩家继续使用原 v1 存档，Windows 配置验证按独立副本路径隔离存档。
- [PlayerHealing](../Assets/_Game/Scripts/Combat/PlayerHealing.cs) 保存每个角色的当局库存、动作起点和累计实回量。CombatConfigLoader 把 [Healing.json](../Assets/StreamingAssets/Config/Healing.json) 纳入开局快照、revision 与版本摘要，七份配置一起校验或回退。PlayerAttackController 在闪避、防御、组合与攻击请求之后尝试治疗，成功才结束连段、清除派生机会与闪避缓存。PlayerMotor 继续负责位移，喝药期间限速，不进入奔跑。
- 动作进度使用缩放后的游戏时间。DamageReceiver 结算有效来击时先推进药剂至接触时刻，再扣血并中断。没有来击的部分由 PlayerAttackController 在 MeleeExchange 之后的 LateUpdate 补齐。生效时 ActorHealth.Restore 返回封顶后的实际增量，正增量才扣药，单次动作仅提交一次。生效后闪避可打断恢复阶段。Esc 和失焦暂停均冻结时钟，死亡或组件停用会清理动作，整局重开恢复容量。
- KatanaMotion 读取进度，KatanaRig 在左手显示药瓶，右手保留太刀。CombatHudController 左下药量条在动作中显示生效进度，蓄力条移到其上方。CombatSandboxReset 只响应重开请求，暂停页和死亡页共用场景重载入口。

## 失焦与手动继续

2026-12-29 · C6b。本文较早阶段中的失焦清空连段、敌人从头前摇、点击即恢复仅对应旧版。当前练习场由 [PlayerInputReader](../Assets/_Game/Scripts/Input/PlayerInputReader.cs) 接收 Unity 的焦点变化，[PauseMenuController](../Assets/_Game/Scripts/UI/PauseMenuController.cs) 持有暂停状态与进场前的时间倍率。

| 场景 | 行为 |
|---|---|
| 战斗中失焦 | 触发一次 `FocusLost`。PlayerMotor 停止水平速度，TargetLockController 解锁。暂停菜单调用与 Esc 相同的 Open，停用 Gameplay、清空输入快照并释放光标，保存倍率后置零。 |
| 失焦时已经暂停、改键或预览显示设置 | 保持原页面和原倍率记录。关闭菜单输入和提示音，设置页按失焦处理，结束监听或回退未确认的显示变更。 |
| 死亡页、卸载或无暂停菜单 | 死亡页继续拦截战斗输入。转场和重载不另开暂停页。无页面接管时沿用禁用动作、清理战斗状态和点击捕获。 |
| 重新获得焦点 | 仅允许重新接收捕获操作。页面等 Click、Submit、Cancel 全部释放，跨过释放帧后才接受新操作。手动继续才恢复原倍率和战斗捕获。 |

`PrepareForMenuPause` 清空轻重击候选、攻击与闪避缓存、排队纳刀和派生请求，放下格挡并取消尚在蓄力的突刺。普通识破等待或居合蓄势中暂停会撤销这次按键，保留已收刀状态，继续后须重新按键。已发动的轻重击、收刀与居合、喝药、闪避、受击硬直以及敌人动作保留原进度。连段和已取得的派生窗口保留原游戏时间截止点，继续不续期。命中记录不重置。死亡、组件禁用仍是独立中断。

恢复控制时读取运行时绑定的 ButtonControl，按动作等待按住的控件松开，包含移动组合轴和改键。释放帧也不产生动作，并忽略首次鼠标增量。角色位移和战斗结算仍由原组件提交。

## 首领警戒与接近

2026-12-29 · C7a。在练习场的中央敌人上复用 [EnemyAttackController](../Assets/_Game/Scripts/Enemy/EnemyAttackController.cs)、胶囊、生命、架势和攻击表现。默认 `Approach == null`，按原地规则行动。配置开关或 `-unityarpg-boss` 启用每局独立的 [BossApproach](../Assets/_Game/Scripts/Enemy/BossApproach.cs)。该开关用于试玩，完整模式选择和一对一场景隔离留在 C9。

| 环节 | 实际入口与规则 |
|---|---|
| 读数 | [BossApproachConfig](../Assets/_Game/Scripts/Enemy/BossApproachConfig.cs) 读取 EnemyAttack.json 的 bossApproach，可省略。未知键、错误类型或无效边界通过原七份配置整组回退。命令行只启用本进程的接近逻辑，不写入存档 |
| 接战 | 待机时检查双方存活、输入可用、距离和场景遮挡。首次满足时记下游戏时间 StartedAt，离开警戒圈或丢失视线不改写。Elapsed 随暂停冻结，任一方死亡时封存。中央敌人重置恢复出生点和初始朝向，菜单重开建立新实例 |
| 站位 | Step 只在空闲且未硬直、未破势时执行。朝向对齐后按平面距离前进，接近时追至内圈，站定后允许目标移到外圈。受阻、视线丢失时等待重判。保留外部攻击距离上限 |
| 位移 | [BossMotor](../Assets/_Game/Scripts/Enemy/BossMotor.cs) 独占首领根节点的转向和接近。每步取速度积分与剩余路程中的较小值，用预分配数组扫掠竖直胶囊，留下 2 厘米余量，检查平地落点。位移后同步物理变换，以便本帧玩家移动和近战判定读到新位置 |
| 出刀 | 停步、朝向、可见性、出刀范围及攻击间隔满足后，原控制器进入前摇。攻击中不再追随玩家。继续复用 MeleeHitCollector 与 MeleeExchange，收招后重新评估站位。破势和硬直抢占，恢复后沿用本局计时 |

C7a 的接近后单击仍可用于对照。C7b 通过可选配置接入[横断与回锋](#横断与回锋)。侧移、绕障导航、难度权重、正式结算与首领模型不在此节点。

## 横断与回锋

2026-12-29 · C7b。沿用练习场中央敌人、武器层级和碰撞体。原地练习仍由 [EnemyAttackController](../Assets/_Game/Scripts/Enemy/EnemyAttackController.cs) 执行旧攻击。首领接近逻辑有效且 [BossComboConfig](../Assets/_Game/Scripts/Enemy/BossComboConfig.cs) 启用时，控制器创建本局独立的 [BossCombo](../Assets/_Game/Scripts/Enemy/BossCombo.cs)。关掉连招或沿用缺段的旧文件可复现 C7a 单击。

1. 站位、视线和间隔通过后提交横断。控制器从当前段取时序、伤害和判定盒，调用 BeginStrike。两刀各自使用一次 MeleeHitCollector.Begin，各有独立序号与命中集合。
2. Update 推进本刀时钟。MeleeExchange 在敌人的 LateUpdate 之前处理双方接触，沿用同刻结算、居合识破、格挡、弹反、破防和硬直路径。死亡、破势、有效打断或禁用经 CancelAttack 清除当前段。暂停保留当前段和接续检查结果。
3. 横断生效结束后达到 linkDelay 时，仅在该次 LateUpdate 检查实际距离、正面夹角与视线。满足条件即从帧末开启回锋，原地锁向。不检查上一刀有没有命中，不读取玩家输入。拒绝后保留横断剩余收招，期间不会再检查。
4. 回锋没有下一段。完整收招结束后才清空攻击并设置攻击间隔。后续空闲帧恢复转向和接近。低帧率跨过生效段仍按原采集器处理本刀，跨帧剩余时间不会在同一帧额外推进下一刀。

[BossBladeMotion](../Assets/_Game/Scripts/Enemy/BossBladeMotion.cs) 在表现层按阶段进度改变灰盒刀柄位置、水平转角与抬刀角，横断从侧面扫到低位，回锋反向上撩。原有动画只有位置曲线，结束或中断后还需恢复旋转。命中用各段定向盒和遮挡检查，画面未实现贴合刀尖的连续扫掠。

## 首领防守与反击

2026-12-29 · C7c。接近和连招均开启时，[EnemyAttackController](../Assets/_Game/Scripts/Enemy/EnemyAttackController.cs) 按 [BossDefenseConfig](../Assets/_Game/Scripts/Enemy/BossDefenseConfig.cs) 的开关创建本局 [BossDefense](../Assets/_Game/Scripts/Enemy/BossDefense.cs)。站位仍由 BossApproach 管理。防守期间站位状态保持 Committed，攻击阶段为 Idle，战斗诊断还需读取 Defense.State。玩家输入只影响玩家本人。

1. 横断未接续或回锋正常收招后，LateUpdate 在当前朝向上检查距离、正面夹角与视线。条件满足才进入 Guard，先举剑再开放格挡。提前中断或反击收招均跳过本次决策。
2. [DamageReceiver](../Assets/_Game/Scripts/Combat/DamageReceiver.cs) 按攻击来源相对方位与有效接触时间判断正面格挡。生效区间含起点、不含终点。挡住时提交 Blocked，命中采集器消费本次接触。战意沿用原招收益和 blockedRatio，生命、受击计数保持。DamageNotice 发布本招的原始架势伤害。破势先取消动作，其余进入受力阶段 Recoil。
3. MeleeExchange 完成本帧结算后才允许关闭格挡或结束受力。受力结束再验距离、朝向与视线，通过时 BossCombo 仅提交一次 Counter。它使用独立的前摇、判定盒、攻击序号和收招，普通弹反、格挡、识破和打断规则仍生效。没有后续接刀。
4. 未挡到或反击条件失效时进入 Retreat。Update 按撤步进度差计算距离，BossApproach 复用 BossMotor 的胶囊扫掠和地面检查，沿起始朝向反向移动。到达距离或无法继续移动则进入 Settle。防守结束后恢复接近与攻击间隔倒计时。暂停冻结对局时间，受击中断、破势、死亡和禁用清空防守。
5. BossBladeMotion 在原有灰盒刀柄上表现横剑、受力、压低反撩和撤步收刀。脱离防守或攻击后由原动画复位。当前为平地直线动作，未制作首领骨架动画和绕障寻路。

## 首领第一阶段分支

2026-12-29 · C7d。[BossBranchesConfig](../Assets/_Game/Scripts/Enemy/BossBranchesConfig.cs) 解析七份配置中的 EnemyAttack.json。每招使用现有 BossStrikeConfig 读取独立时序、伤害和定向盒，外层配置权重和冷却。未启用连招、缺省分支或关闭分支时不创建 [BossFirstPhase](../Assets/_Game/Scripts/Enemy/BossFirstPhase.cs)。

1. [BossCombo](../Assets/_Game/Scripts/Enemy/BossCombo.cs) 管理出招顺序。首次接战按原路径接近并起手横断。之后攻击间隔结束、视线可用、转向到位时，接近中可选贯阵或坠山，贴身可用崩肩。已经进入停步范围且没有独立起手时用横断。独立起手不续招。
2. 横断后按原规则尝试回锋。连段上限为三时，回锋在自己的接续点只判断一次。MeleeExchange 已处理本帧先后与同刻命中，破势、硬直、死亡优先。仍可行动时将当前水平相对位置交给选招模块。先按正面夹角、距离分区和冷却过滤，再让至多两招与收招按权重竞争。上次分支降权，权重为零的动作排除。无可用招式时保留剩余收招。独立起手只检查可用性，不参与第三招抽选。
3. 每局有独立的 System.Random 和冷却表。只在存在第三招候选时抽样，按分支提交时间开始冷却，暂停不计时，重开时清空并恢复种子。固定种子用于给定构建和相同决策序列的调试，玩家改变位置可以改变候选及后续抽样次数。
4. [EnemyAttackController](../Assets/_Game/Scripts/Enemy/EnemyAttackController.cs) 复用同一攻击时间轴。所有分支各有新序号，第三招和独立起手都必须完成收招或被打断。回天武器旋转，根朝向锁定，近身覆盖由定向盒和最远距离共同限定。其余招式使用独立定向盒，命中仍要通过遮挡与目标去重。
5. BossApproach 在出招时保存朝向和预计行程，按前摇进度差推进。BossMotor 负责胶囊扫掠、地面与头顶检测。坠山根节点在前摇后段按抛物线升降，移动扫掠覆盖脚下到头顶，落地后才进入生效段。中断和死亡经 CancelAttack 先落地。练习场仅支持平地，遇阻缩短行程，不绕墙。
6. 崩肩在 DamageReceiver 内跳过居合识破和弹反。正面持防按体力结算。未防住并实际引发普通硬直时，DamageNotice 在发布命中时提交击退向量。PlayerHitReaction 按硬直时长衰减，PlayerMotor 合并到原有 CharacterController.Move。免伤、格挡和霸体未中断时不推移。BossBladeMotion 只采样武器姿势。

## G4e 首领骨架与双手剑

2026-12-29，C7d 的战斗节点和参数保持原样。开启首领接近后，[EnemyAttackPresentation](../Assets/_Game/Scripts/Enemy/EnemyAttackPresentation.cs) 在 Start 读取 [BossPractice.asset](../Assets/_Game/Resources/BossPractice.asset)。原地练习、缺失引用或 `-unityarpg-graybox` 启动时保留灰盒。运行中可在 AttackPivot 的组件菜单切换首领骨架与灰盒。

1. [BossRigProfile](../Assets/_Game/Scripts/Enemy/BossRigProfile.cs) 保存角色和武器、材质、缩放、胸部与双臂路径、握点、举剑位置和动作引用。两套外观共享同一攻击控制器。新实例挂在 Visual 下，随 ActorLifeState 隐藏，无独立碰撞体，也不改动锁定点。切换时只隐藏旧渲染器，保留灰盒采样。TargetHitFeedback 让骑士躯干参与命中闪色。
2. [BossRig](../Assets/_Game/Scripts/Enemy/BossRig.cs) 根据接近、攻防阶段和硬直选择 Generic 片段，由 LateUpdate 在独立子树上采样。切换时短暂混合局部姿态，步行保留持剑上身。横断和回锋反向取样，沉锋在前摇进度 42% 至 78% 保持举剑，坠山的升降仍只来自 BossMotor。失焦暂停连同触发当帧一起冻结。所有伤害、位移与锁定沿用原有逻辑。
3. [BossSwordGrip](../Assets/_Game/Scripts/Enemy/BossSwordGrip.cs) 以右手朝向和双手中点定位武器，格挡、后撤和肩撞参考 BossBladeMotion。以剑柄本地 Y 上的两个位置为目标，将剑柄移到双臂可达的区域，再根据原肘部弯曲方向计算肩肘旋转。两臂长度、武器缩放和握点相互约束，任意替换模型后须重验。
4. 只换配色时可分别复制并替换 armor 与 steel。改变轮廓需换网格。新角色要保留兼容的蒙皮与动画路径，或另行制作重定向和握点适配。当前验证基于 KayKit Rig_Medium，没有建立跨骨架 Humanoid 动作库。缺失配置时可用 Unity 菜单 `UnityARPG/Character/Install Boss Rig G4e` 生成，已有配置只检查，不覆盖。

## 处决与投技

1. [ExecutionAction](../Assets/_Game/Scripts/Combat/ExecutionAction.cs) 在中央敌人与玩家注册时建立。只有 EnemyPosture 的可处决时段、双方存活、未被其他行为占用、朝向与距离合格且无遮挡，HUD 才显示当前轻击绑定。已锁定其他目标时不会抢走输入。闪避、防御与派生优先。处决中用同一计时器驱动两方姿态和 PlayerMotor 对位。刺入前复核位置和遮挡，结束或取消后直接起身。
2. [BossGrab](../Assets/_Game/Scripts/Enemy/BossGrab.cs) 由近身分支选中。抓取仍走 MeleeHitCollector 的单次攻击序号、碰撞和遮挡。DamageReceiver 在闪避无敌之后、其余防御之前尝试抓取。抓中清除当前攻击、喝药和闪避，PlayerMotor 使用 CharacterController 对位、抬升和落地。动画独立计算首领左手抓点和玩家倒地姿态。两种交互共用 MeleeExchange 的伤害发布和死亡优先逻辑，只有接触或摔落帧可以扣血。普通来击不能穿过交互保护。
3. [BossPhase](../Assets/_Game/Scripts/Enemy/BossPhase.cs) 只在配置启用的首领对局启用。首次降到阈值后进入 Pending，先结算死亡、破势、处决与起身，再计时 Changing。过渡中仍可受伤，若再次破势则暂缓推进。完成后回满架势，保留生命和玩家资源，进入 Second。死亡终止，重新开局恢复 First。

## 二阶段与首领决策

- [BossCombo](../Assets/_Game/Scripts/Enemy/BossCombo.cs) 在合法起手点先问 [BossSecondPhase](../Assets/_Game/Scripts/Enemy/BossSecondPhase.cs)。近身和远距各有两项候选，独立冷却。没有候选时回到原有起手。狂刃各刀重新登记命中，接续复核站位。妖威裂地的爆发留在原落点。血月按前后两帧的波前扫过纵深，天陨用 BossMotor 推进，落地和爆发再检查平面距离与遮挡。弧光和警示圈只用来表现。
- [BossTactics](../Assets/_Game/Scripts/Enemy/BossTactics.cs) 将难度参数绑定到本局的生命、架势、伤害、选招和接续。以游戏时间衰减正面无遮挡的行为观测，暂停不推进。首领从已生效的防御、喝药、攻击和位移取样，不读输入缓存。持续看见喝药后才抽一次追击意愿，丢失视线或动作结束即清除。追击可以提前结束观察，仍受招式冷却、距离、收招和锁向约束。
- [EnemyAttack.json](../Assets/StreamingAssets/Config/EnemyAttack.json) 中 `bossPhase.moves` 配置二阶段招式，`bossTactics` 配置三档初值与观察。普通档默认沿用原生命、架势和狂刃段数。原地练习不创建阶段与行为记忆。

## 训练与挑战

[EncounterSelection](../Assets/_Game/Scripts/Combat/EncounterSelection.cs) 只向下一个场景传递已成功发起的选择。由 CombatSandboxReset 在菜单和战斗组件之前消费一次。直接载入场景默认自由训练，返回主菜单清除选择。重开复用已选难度或训练招式，不传递训练辅助、计时、资源、命中与状态。手动重开仍只有一个场景加载入口。

- [TrainingPanel](../Assets/_Game/Scripts/UI/TrainingPanel.cs) 仅在自由训练暂停时显示。[TrainingOptions](../Assets/_Game/Scripts/Combat/TrainingOptions.cs) 补回本局实际消耗的体力与战意，不修改资源上限和战意获取计数。恢复存活对象只补生命，已倒下的敌人与练习靶通过个体重置恢复。定招重开后由 BossCombo 替换起手，复用警戒、追击、出招接续、碰撞和普通结算，关闭自由选招、阶段转换与防反。
- [ChallengeMenu](../Assets/_Game/Scripts/UI/ChallengeMenu.cs) 选择难度后才请求加载。首领从同一份配置提取选定档，MeleeExchange 在开局停用两侧训练靶。挑战时两方生命已提交后，由任一方死亡打开[挑战结算](../Assets/_Game/Scripts/UI/ChallengeResults.cs)，同一帧只显示一次。沿用死亡菜单的输入释放门槛、焦点和加载失败恢复。计时使用 BossApproach 从首次接战到结束的游戏时间。
- 战斗 HUD 在挑战接战后单独绑定首领，无需锁定。锁定框仍取实际锁定目标。伤害数字使用 [DamageNumberView](../Assets/_Game/Scripts/UI/DamageNumberView.cs) 的 12 个复用位置，订阅 DamageNotice 发布的实际扣血值，不含过量伤害、格挡和闪避。两种显示偏好随现有设置草稿提交，旧记录从训练开、挑战关的默认值补齐。

## 对局统计与战绩

[BattleStatistics](../Assets/_Game/Scripts/Combat/BattleStatistics.cs) 由 MeleeExchange 仅在挑战创建。接战前没有记录，BossApproach.Engaged 建立局号并保存资源基线。MeleeHitCollector 按成功起手和已提交的实际扣血统计，按目标累计伤害，同一刀最多记一次命中。格挡、弹反、识破分开计。投技落地、处决刺入分别取对应交互的实际损失。弹反尝试要求已启动弹反窗且有可弹的前摇或生效招，成功但未提前记到的机会补计一次。闪避、弹反和追风斩保留的同一进度不随刷新重复增加机会。接战至觉醒完成归第一阶段，其余用时归第二阶段。双死按两方已经提交的生命判定，重试和退出可重复请求收尾。

[BattleArchive](../Assets/_Game/Scripts/Combat/BattleArchive.cs) 在 Application.persistentDataPath/BattleRecords 下按局号写入，编辑器使用 Editor 子目录，自动验证使用独立输出目录。临时文件成功写完后在同目录发布，失败保留进程内待保存数据。结算页和难度页都可重试。[BattleHistory](../Assets/_Game/Scripts/Combat/BattleHistory.cs) 读取 JSON，根据模式、版本、难度、终局、时间和局号筛选，按难度分别累计。中止记录只参加导出，同归于尽只计挑战。CSV 保留逐招数组和配置版本，使用带 BOM 的 UTF-8。

## 太刀动作与战斗反馈

[KatanaMotion](../Assets/_Game/Scripts/Player/KatanaMotion.cs) 以当前动作、阶段和阶段进度取样。[KatanaCombatPoses](../Assets/_Game/Scripts/Player/KatanaCombatPoses.cs) 负责第三刀撩斩、第四刀下劈、追风斩、断势斩、格挡、弹反、受击和有方向的闪避，输出髋、躯干、脚和握点的局部目标。普通与蓄力突刺共用起势，满蓄加深压身与踏步。骨架由 KatanaRig 求解，实际位移仍由 PlayerMotor 提交。被抓、处决和药剂沿用独立交互进度。灰盒和武士均不依赖骨骼事件判定伤害。

[CombatFeedback](../Assets/_Game/Scripts/Combat/CombatFeedback.cs) 由 PlayerAttackPresentation 初始化。生效阶段按攻击序号播放挥空声。MeleeHitCollector.Resolved 提供双方已接受的接触结果和实际扣血，架势耗尽由 Broken 发出，投技落地和处决刺入由 MeleeExchange.InteractionLanded 发出。12 条线段按需启用，同帧破势优先显示，火花以防御者身前为近似中心。音效使用统一监听器音量。暂停清空火花并停止音源，新对局重置连弹和序号，销毁时取消订阅。敌方预警还要覆盖没有阶段控制器的固定招式训练，BossHazardView 读取当前招式与判定范围。

[独立版运行采样](../Assets/_Game/Scripts/Diagnostics/FirstDeliveryValidation.FrameTiming.cs) 仅在开发版配置验证的重启流程执行。进入困难挑战警戒范围后暂时取消固定时间步和垂直同步，按 30、60、120 FPS 请求依次采样，再恢复原始设置。结果保存在 Relaunch.json 的 challengeFrames。后续固定步长的动作对照不使用这三段时间。

## 战斗模块关系

C11d 的主要数据流如下。实线表示输入、动作或结算数据的传递，虚线表示从已提交状态取样。玩家与首领各自持有攻击时序和命中收集器，最终由同一个 MeleeExchange 处理接触的先后顺序。

```mermaid
flowchart TD
    Menu["训练与挑战菜单"] --> Mode["EncounterSelection<br/>训练招式或挑战难度"]
    Mode --> Boss["EnemyAttackController<br/>接近、选招与攻击阶段"]
    Config["七份 JSON 配置快照"] --> Boss
    Config --> Hero["PlayerAttackController<br/>攻击、防御、药剂、战意"]
    Input["PlayerInputReader"] --> Rule["PlayerActionRules<br/>动作许可与组合输入"]
    Rule --> Dodge["PlayerDodgeController"]
    Rule --> Hero
    Input --> Motor["PlayerMotor"]
    Hero --> Motor
    Dodge --> Motor
    Hero <--> Combo["ComboContext<br/>段数、续势与截止时间"]
    Hero --> Hits["双方 MeleeHitCollector"]
    Boss --> Hits
    Hits --> Duel["MeleeExchange<br/>排序与双人交互"]
    Duel --> Health["DamageReceiver 与 ActorHealth<br/>防御、实际扣血与通知"]
    Duel --> Stats["BattleStatistics<br/>仅记录挑战接战后的对局"]
    Hits --> Stats
    Stats --> Record["BattleJournal 与 BattleArchive<br/>单局保存、历史和导出"]
    Hero -.-> Pose["角色姿态与 HUD"]
    Boss -.-> Pose
    Health -.-> Pose
    Hits -.-> Fx["CombatFeedback"]
    Duel -.-> Fx
```

## 太刀动作转换

下图按玩家操作归纳正常路径。各状态分散在攻击、闪避、防御与交互组件中。图中的“自由操作”包括可移动状态。战意、体力、地面与动作窗口均由实际规则校验。轻击派生可以提前排队，纳刀要等轻击收招完成。

```mermaid
stateDiagram-v2
    state "自由操作" as Free
    state "重击蓄力" as Charge
    state "攻击前摇" as Windup
    state "生效与命中采集" as Active
    state "收招" as Recovery
    state "防御与短弹反窗" as Guard
    state "闪避" as Dodge
    state "纳刀准备" as Enter
    state "已收刀" as Ready
    state "普通识破等待" as IaiWait
    state "居合蓄势" as IaiCharge
    state "处决" as Execute
    state "喝药" as Heal
    [*] --> Free
    Free --> Windup: 轻击或合法战意派生
    Free --> Charge: 按住重击
    Charge --> Windup: 松开突刺或蓄满强化突刺
    Windup --> Active
    Active --> Recovery
    Recovery --> Windup: 可用的缓存攻击
    Recovery --> Charge: 缓存重击仍按住
    Recovery --> Free: 收招完成
    Free --> Enter: 轻击后组合输入且体力足够
    Recovery --> Enter: 轻击收招完成且纳刀已排队
    Enter --> Ready: 准备完成
    Ready --> Windup: 新轻击拔刀
    Ready --> IaiWait: 新重击按下
    IaiWait --> Windup: 已识破、松开或无整格且窗口结束
    IaiWait --> IaiCharge: 首窗结束仍按住且有整格
    IaiCharge --> Windup: 松开，蓄成才按阶扣费并开释放窗口
    IaiWait --> Dodge: 合法闪避
    IaiCharge --> Dodge: 合法闪避
    IaiWait --> Free: 体力耗尽
    IaiCharge --> Free: 体力耗尽
    Ready --> Free: 无法维持体力
    Free --> Guard: 按下防御
    Recovery --> Guard: 合法取消
    Guard --> Free: 松开且弹反窗结束
    Free --> Dodge: 闪避请求通过
    Recovery --> Dodge: 合法取消
    Ready --> Dodge: 准备完成后闪避
    Dodge --> Free: 恢复结束
    Free --> Heal: 可治疗且无待定组合
    Heal --> Dodge: 允许取消时闪避
    Heal --> Free: 动作结束
    Free --> Execute: 破势正面满足条件时新按轻击
    Execute --> Free: 交互结束且存活
```

[动作入口](../Assets/_Game/Scripts/Combat/PlayerAttackController.cs)在被抓与处决期间跳过常规请求。受击是否中断由命中时刻的抗打断等级、硬直与生命状态决定。暂停冻结推进。死亡和重开按各自的生命周期清理。连段资格由 [ComboContext](../Assets/_Game/Scripts/Combat/ComboContext.cs) 单独维护，回到自由操作后仍可能保留下一刀。

## 命中与结算

下图对应 [MeleeExchange](../Assets/_Game/Scripts/Combat/MeleeExchange.cs) 与 [DamageReceiver](../Assets/_Game/Scripts/Combat/DamageReceiver.cs)。这里的“提交”指写入实际结果，“发布”指把结果通知给其他组件。同刻先完成双方提交，再检查胜负，避免先收到死亡通知的一方丢失同刻命中。

```mermaid
flowchart TD
    Start["MeleeExchange.LateUpdate"] --> Pair{"投技或处决进行中"}
    Pair -->|是| Resolve["只推进本次交互的命中点"]
    Resolve -->|产生结果| Publish["Publish 检查已提交的双方生命"]
    Pair -->|否| Collect["采集双方当帧有效接触"]
    Collect -->|有接触| Order{"双方时间差不超过一微秒"}
    Order -->|是| Batch["两方作为同一批"]
    Order -->|否或仅一方| Single["按时间先后逐批处理"]
    Batch --> Stage["逐个检查攻击序号、目标与去重"]
    Single --> Stage
    Stage --> Defense["TryStageMelee 校验生命、交互和无敌"]
    Defense -->|接受抓取| Grab["建立抓取，摔落时才扣血"]
    Defense -->|接受常规接触| Rule["保护与识破、敌方格挡、玩家弹反或格挡"]
    Rule -->|未防住或破防| Damage["按实际损失提交扣血"]
    Rule -->|抵消生命伤害| Other["保留对应资源与架势结果"]
    Damage --> Result["标记已命中并发出 Resolved"]
    Other --> Result
    Grab --> Result
    Result -->|本批提交完毕且有通知| Publish
    Publish -->|终局| Finish["区分胜、负和同归于尽，收尾统计"]
    Publish -->|仍在交战| Notify["DamageNotice 发布架势、死亡与受击反应"]
    Finish --> Notify
    Notify -->|仍有后一批| Stage
```

拒绝的目标不消费命中机会。只有防御结果且没有待发布通知时，仍会产生接触反馈。居合识破另有一次提前检查，已采集的敌招在同帧跳过重复采集。首领抓取绕过格挡、弹反与居合，天陨和延迟地裂不走玩家普通防御分支。

## 近身镜头与终局动作

[PlayerCameraController](../Assets/_Game/Scripts/Camera/PlayerCameraController.cs) 保持鼠标与锁定的基础旋转。临近主动对手时，[DuelFraming](../Assets/_Game/Scripts/Camera/DuelFraming.cs) 依据水平距离、是否正对及锁定对象调整横向取景。投技和处决使用双方方向决定侧视角，挑战结束后降低取景中心。构图只包围一次 CinemachineBrain.ManualUpdate 调用，用 finally 恢复移动参考点，避免影响 PlayerMotor。普通原地练习不加近身构图。

[ActorLifeState](../Assets/_Game/Scripts/Combat/ActorLifeState.cs) 在收到死亡通知时立即禁用原 Visual、碰撞与指定行为。只有已启用骨架的角色把无碰撞外观临时挂在角色根节点下。[DefeatMotion](../Assets/_Game/Scripts/Combat/DefeatMotion.cs) 以死亡时姿态为起点，在 0.9 秒内驱动关节和武器。武士后仰屈膝再倒地，摔击时已经倾倒则直接衔接贴地姿态。首领将当前骨姿混入 Death_A，剑单独落地。生命重置时停止倒地推进，恢复原父节点、局部变换及外观控制。无外观时保留灰盒隐藏行为。

挑战结算在致命帧写入战绩、阻断战斗并释放光标，画面留出 0.9 秒后用 0.22 秒显示结算页。淡入期间不接受结果按钮，结束后仍需先释放之前按住的确认。普通训练沿用即时死亡菜单。终局表现和菜单统一按游戏时间推进，计时不计入战绩。

## 出招说明与演示目录

[CombatHelpLayout](../Assets/_Game/Scripts/UI/CombatHelpLayout.cs) 在 MainMenuController 初始化时扩展原有帮助页，使用菜单已有字体与字号层次，无需修改场景资产。绑定列表和组合提示均读取当前 InputActionAsset 副本，行动名说明不依赖某个物理按键。按键更改或布局刷新后从统一入口重建文本。

[Prepare-Playtest.ps1](../Tools/Prepare-Playtest.ps1) 接收骨架版验证目录，核对构建标识、验证结果与主程序、运行库、配置文件摘要后生成独立目录。排除 Unity 标记的调试目录，附带试玩说明和灰盒入口。仅准备本机文件，不执行分发。

## C12 收刀容错与命中表现

- [PlayerAttackController](../Assets/_Game/Scripts/Combat/PlayerAttackController.cs) 在普通轻击中开放输入，完整收招后再留 `sheatheWindow` 秒。连段和闪避仍使用原有截止点。[AttackChordResolver](../Assets/_Game/Scripts/Combat/AttackChordResolver.cs) 按事件时刻检查新按键的交叠，另识别一直按着本刀轻击再补重击的手势。对比轻击时刻和改键版本，避免沿用旧按压。无完整战意且本刀已过命中段时，单键仍可立即提交。
- [KatanaStance](../Assets/_Game/Scripts/Combat/KatanaStance.cs) 保存排队状态，C14 起移除整格门槛，体力不足通知 HUD。闪避、受击、暂停等中断清除排队意图。主菜单和 [CombatHudController](../Assets/_Game/Scripts/UI/CombatHudController.cs) 按实际绑定显示收刀、拔刀和居合。
- [MeleeHitCollector](../Assets/_Game/Scripts/Combat/MeleeHitCollector.cs) 在已接纳的接触上记录本次目标，再触发 Resolved。[CombatFeedback](../Assets/_Game/Scripts/Combat/CombatFeedback.cs) 结合冲击等级、实际扣血和防御结果，复用火花和音源。处决与摔击走原有 InteractionLanded。破势优先保留，同帧多目标共用一组火花。屏幕边缘由 [DamageVignette](../Assets/_Game/Scripts/UI/DamageVignette.cs) 根据生命下降淡入后衰减，重置或回血时清除。
- [PlayerAttackPresentation](../Assets/_Game/Scripts/Combat/PlayerAttackPresentation.cs) 提前采样挥刀前半段，使普通刀势在生效点接近目标。在同招生效段内按力度停留约 38 或 58 毫秒，不改对局时钟。拔刀和居合维持各自的采样。近战冲击仅在 Cinemachine 采样时施加，随后恢复跟踪基准。
- [DuelFraming](../Assets/_Game/Scripts/Camera/DuelFraming.cs) 根据与中央对手的距离和朝向平滑切换近身构图，训练和挑战共用。[EnemyWindupView](../Assets/_Game/Scripts/Enemy/EnemyWindupView.cs) 在骨架或灰盒姿态采样后沿剑锋绘制蓄力和约 85 毫秒的实际轨迹。投技跟随伸手位置，地面爆发沿用原有范围提示。颜色和音效不参与判定。

## C13 双方的攻击距离和踏步

- [PlayerAttackConfig](../Assets/_Game/Scripts/Combat/PlayerAttackConfig.cs) 在开局快照中解析武器加长量、停步间距和逐招步长、前端、半宽。`ResolveVolume` 保留招式资产的近端与高度，优先取显式前端，缺省时使用资产远端加刀长。判定和选中角色时的 Gizmos 共用这份数据。实际攻击仍由 [MeleeHitCollector](../Assets/_Game/Scripts/Combat/MeleeHitCollector.cs) 按生效时间、判定盒和遮挡收集接触。
- [PlayerAttackController](../Assets/_Game/Scripts/Combat/PlayerAttackController.cs) 计算前后两帧累计踏步进度之差。轻击与突刺在前摇后段启动，生效段的 60% 处走完。追风斩用完整生效段，居合沿用自己的追击。仅 [PlayerMotor](../Assets/_Game/Scripts/Player/PlayerMotor.cs) 提交角色位移，依据前方活目标、地面与碰撞缩短步幅，不记录欠下的距离。
- [EnemyAttackController](../Assets/_Game/Scripts/Enemy/EnemyAttackController.cs) 在起手时记录方向和本次步长上限，按对手当前纵向间距进一步限位。普通出刀在前摇的后 39% 前送，沉锋在后 22% 前送。首领复用接近用的 `BossMotor`，练习单击独立持有同类移动器。已有突进或双人对位的招式不叠加这段位移。
- 太刀和鞘只修改运行时网格副本，骑士剑在独立握点下延长。骨架按出刀时机调整躯干、脚步和挥刀，灰盒 Animator 按实际阶段采样。近身镜头给高举的长剑留空间，抓投、处决与终局保留专用构图。参数和口径见[分招距离表](CombatDesign.md#c13-攻击范围与脚步)。

## C14 两种居合的动作表现

- [IaiCounter](../Assets/_Game/Scripts/Combat/IaiCounter.cs) 持有本次输入的时间、蓄势进度、选定阶数和识破结果。配置由 [FightingSpirit.json](../Assets/StreamingAssets/Config/FightingSpirit.json) 提供，首窗和释放窗均不能超过前摇，三个蓄势阈值严格递增。兼容旧配置的 `remainderBonus` 字段，当前结算不读取该倍率。动作转换见[太刀动作转换](#太刀动作转换)。
- [PlayerMotor](../Assets/_Game/Scripts/Player/PlayerMotor.cs) 在单键等待收刀组合确认期间暂停步行和自然回体。识破后只通过现有运动入口按累计进度之差推进，三阶用前快后慢的曲线。灰盒和骨架共用判定、运动和耗费。
- [KatanaMotion](../Assets/_Game/Scripts/Player/KatanaMotion.cs) 按蓄势进度调整下压与扭身，用刀刃过身前的中间姿势固定出刀方向。二阶翻腕时 [IaiBladeTrail](../Assets/_Game/Scripts/Combat/IaiBladeTrail.cs) 分别保留去程与回程。三阶在后摇对齐鞘口，回到持刀时不开放新的收刀窗口。
- [KatanaAfterimage](../Assets/_Game/Scripts/Player/KatanaAfterimage.cs) 在三阶生效初段和进度达到 42% 时各烘焙一次全身蒙皮。两个网格复用，重算包围盒后保持采样世界位置与朝向，使用 [IaiEcho](../Assets/_Game/Resources/IaiEcho.shader) 在 0.28 秒内淡出。没有受击组件，中断和切换外观会清理。主角资源仍使用现有验证模型。

## C15 轻击与命中表现

- [Player.json](../Assets/StreamingAssets/Config/Player.json) 与 [EnemyAttack.json](../Assets/StreamingAssets/Config/EnemyAttack.json) 为本次平衡修改入口。仍按局读取，保持原有缺字段和回退策略。武器加长量驱动现有骨架和灰盒尺寸，正面判定中心与半深各增加 0.06 米，后缘保持原位。
- [KatanaMotion](../Assets/_Game/Scripts/Player/KatanaMotion.cs) 表现斜斩和横扫，[KatanaCombatPoses](../Assets/_Game/Scripts/Player/KatanaCombatPoses.cs) 表现上撩和重劈。使用前摇末段开始过刃，后摇先定势再恢复。根节点继续由 PlayerMotor 驱动。骨架版 [LightBladeTrail](../Assets/_Game/Scripts/Combat/LightBladeTrail.cs) 用刀身和刀尖的历史位置生成透明短弧，复用一个网格，按出招编号截断。
- [LightSequenceView](../Assets/_Game/Scripts/UI/LightSequenceView.cs) 使用 CurrentAttackIndex 和实际出招状态显示当前段，独立于 ComboContext 的下一段与续势时限。UI 从 CombatFeedback 读取本刀是否有实际伤害。闪避、中断或收招后不保留段数。
- [CombatFeedback](../Assets/_Game/Scripts/Combat/CombatFeedback.cs) 订阅命中结算。首个实际扣血目标触发本刀的姿势停留，后续目标不续期。轻击按生效进度重映射，默认一、二段目标停留约 56 毫秒，三段约 78 毫秒，四段约 95 毫秒，晚接触会缩短，生效段结束即退出。保持攻击时钟与取消点。格挡和破势仍有独立反馈。
- [CombatStroke](../Assets/_Game/Resources/CombatStroke.shader) 供轻击轨迹与接触亮线共用。命中方向决定切口角度，闪色和首领上身短暂后仰由 TargetHitFeedback 与 BossRig 表现，起手中减轻幅度。CombatSounds 继续使用本地合成的非音乐音效。

## C16 界面与战斗反馈

- 主菜单与暂停控制器先构造动态页面，MenuResources 选取现有中文系统字体，再由 MenuTheme 装配配色、装饰和动画。场景按钮、输入动作、改键和结算放行仍由原控制器管理。装饰图元关闭射线命中。
- MoonlitPass 在画布重建时用局部固定种子绘制山景和武士。WindLeaves 用独立网格绘制飘叶与刀光。InkSurface 为原 Image 生成边角、渐变和细线。没有更换场景资源或新增贴图、插件。
- MenuFocus 根据选择、指针与按下状态调整字色、位移和菱形标记。MenuReveal 只移动标题并展开横线，结算页等待原 CanvasGroup 开始显现。两者使用不受暂停影响的时间，标题和标签移动时可交互矩形保持静止。
- CombatHudController 在 LateUpdate 写入实值，随后 HudMeters 读取填充比例。生命与架势减少时，独立浅色层停留 0.10 秒，再用 0.32 秒追上实值。切换目标、面板隐藏或回复时移除旧残影。锁定框、按键提示、LightSequenceView 刀次标记随战斗时间更新，未接入任何伤害或输入判定。
