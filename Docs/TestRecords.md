# 测试记录

## 2026-10-29：第 1 段初始化验证

### 环境与方法

- Windows 本机，Unity 6000.3.24f1（4e7b9b5b6244），工程 E:\UnityProjects\ACT。
- 实际执行 Unity Editor 批处理导入、C# 编译和初始化校验，不是仅静态代码检查。
- 使用 `-batchmode -quit -projectPath "E:\UnityProjects\ACT" -buildTarget Win64 -executeMethod UnityARPG.Editor.ProjectInitialization.ConfigureAndValidate`，日志输出至 Logs。
- 该方法会重新应用第 1 段的配置，后续若已调整设置，不应当作无副作用的检查命令随意重跑。

### 实际结果

| 检查 | 预期 | 实际结果 | 结论 |
|---|---|---|---|
| 编辑器打开、导入与编译 | 无阻断错误，正常退出 | 最终进程退出码 0，日志含 Exiting batchmode successfully now，无 error CS | 通过（批处理） |
| 固定版本 | 四项依赖匹配计划 | 注册包与锁文件均为 URP 17.3.0、Input System 1.20.0、Cinemachine 3.1.7、Test Framework 1.6.0 | 通过 |
| URP | 默认管线资产有效 | GraphicsSettings.defaultRenderPipeline 为 PC_RPAsset | 通过 |
| 模板场景 | 可打开，无丢失脚本 | Assets/Scenes/SampleScene.unity 打开成功，递归检查无丢失脚本 | 通过；不等同于所有资源和画面验收 |
| 工程设置保存 | 产品名和命名空间 UnityARPG，1920×1080、Mono、New Input System、Force Text、Visible Meta Files | 退出后读取持久化配置，值与预期一致；activeInputHandler=1，m_SerializationMode=2 | 通过 |
| .meta 完整性 | Assets 下资源与目录有对应 .meta | 扫描缺失数为 0 | 通过 |
| Git 与忽略规则 | 缓存被忽略、工程资产可跟踪、不自动提交 | Library/Logs/Temp/UserSettings/Builds 被忽略，代码及 .meta、manifest、锁文件和 ProjectVersion 未被忽略；main 无提交 | 通过 |
| 新增文本文件 | UTF-8 编码，无行尾空白 | 检查本次编写的 8 个文件，未发现编码或行尾空白问题 | 通过 |
| 图形界面打开与画面 | 用户打开工程检查 | 尚未人工验收 | 未验证 |
| 实际键鼠和战斗交互 | 后续分段实现后测试 | 当前没有对应运行时功能 | 未实施、未验证 |
| Windows Player 构建及性能 | 第 6 段验证 | 本段未构建或测量 | 未验证 |

### 问题与复测

1. 初次模板创建的沙盒进程发生 Licensing Client IPC 超时并反复重连，停止了本次进程。授权环境重试后成功解析许可证。
2. 首次校验脚本编译报 CS0104，PackageInfo 在两个 Unity 命名空间中重名；使用 `UnityEditor.PackageManager.PackageInfo` 类型别名后重新编译通过。
3. 最终日志仍有 `Access token is unavailable; failed to update` 诊断；随后许可证解析与校验成功，进程返回 0。不将该日志描述为完全没有诊断信息；未验证在线服务。

原始本机日志为 Logs/Initialization.log、Logs/InitializationValidation.log、Logs/InitializationValidation-Retry.log；Logs 被 Git 忽略，本记录保存检查方法及结果摘要。没有生成模拟截图或虚构性能数据。

### 用户验收步骤

1. 在 Unity Hub 中添加 E:\UnityProjects\ACT，选择 6000.3.24f1 打开；如 Hub 需要登录或激活，按本机账号正常完成。
2. 等待导入完成，打开 Assets/Scenes/SampleScene.unity，确认 Scene/Game 视图正常；此时仅为模板场景。
3. 检查 Console 是否有新的红色错误，Package Manager 中四项版本是否匹配，并核对 Project Settings 的输入后端和产品名。
4. 将实际结果反馈后补充人工验收结论，再安排第 2 段。未收到反馈前保持“未验证”。

## 2026-10-29：第 2 段灰盒场景验证

### 环境与操作

- Unity 6000.3.24f1，URP 17.3.0，Windows 本机，Windows64 目标。
- 使用 `-batchmode -quit -projectPath "E:\UnityProjects\ACT" -buildTarget Win64 -executeMethod UnityARPG.Editor.CombatSandboxBuilder.CreateAndValidate` 创建和验证。
- 首次记录 Logs/CombatSandbox-Creation.log；重复执行记录 Logs/CombatSandbox-RepeatValidation.log。日志属于本机生成内容，不纳入 Git。
- 初次创建前已有资源、Package 和 ProjectSettings 共 65 个文件记录了 SHA-256 基线。创建后共 88 个文件，第二次运行再次比对哈希。

### 实际结果

| 检查 | 实际结果 | 结论与限制 |
|---|---|---|
| 编译与创建 | 两次批处理均退出 0，无 C# 编译错误；场景、玩家预制体与五个材质生成成功 | 通过 |
| 场景重载 | 每次调用从磁盘重新打开两次，均完成验证 | 通过 |
| 资产与引用 | 无丢失脚本、损坏对象引用或无效材质；玩家保持预制体连接 | 通过 |
| 结构与碰撞体 | 20×20 米地面、四面围墙、1 个玩家 CharacterController、3 个静止目标；显示子对象无重复碰撞体 | 通过 |
| 物理射线 | 地面 1 项、围墙 4 项、目标 3 项，共 8 项命中预期碰撞体 | 通过；不代表玩家运动或高速碰撞测试 |
| 相机与灯光 | 唯一 AudioListener、有效方向光，三个目标瞄准点均在画面内 | 通过 |
| 实际渲染 | URP SingleCameraRequest 生成 1920×1080 图片，已查看蓝色玩家、三个橙色目标和完整围墙布局 | 通过；编辑器渲染，不是人工 Play Mode 截图 |
| 旧资源保护 | 首次创建前已有的 65 个文件哈希均未变化 | 通过 |
| 重复执行保护 | 日志确认跳过场景创建和截图覆盖，创建后的 88 个文件无新增或哈希变化 | 通过 |
| 元数据与版本管理 | Assets 下缺失 .meta 数为 0；场景、.meta 和证据图片没有被 Git 忽略 | 通过；未创建提交 |
| 运行时控制、碰撞、性能、Windows 构建 | 尚未实现相应分段，未测试 | 未验证 |
| 用户图形界面验收 | 等待用户反馈 | 未验证 |

两次日志仍有许可证访问令牌更新诊断，随后许可证解析与执行成功。未把日志描述为完全没有诊断，也未测试在线服务。

真实证据：[CombatSandbox 第 2 段渲染图](Evidence/CombatSandbox-Stage2.png)。

### 用户验收步骤

1. 用 Unity 6000.3.24f1 打开工程，再打开 Assets/_Game/Scenes/CombatSandbox.unity。
2. 在 Game 视图选择 16:9 或 1920×1080，检查蓝色玩家、左中右三个橙色目标、地面和四面围墙正常显示，无粉色材质。
3. 在 Hierarchy 查看 Player：根对象只有 CharacterController 承担碰撞；Visual/Capsule 和 FacingMarker 无 Collider，另有 CameraTarget；每个目标根对象只有一个 CapsuleCollider。
4. 如需重跑检查，先保存手动修改，再选择 UnityARPG > Graybox > Validate CombatSandbox。检查会打开磁盘中的场景，但不会保存或修复场景；若结构有意变化，先评估基线，不通过重新创建覆盖修改。
5. 本段相机固定，按键没有角色行为属于预期。反馈场景显示和结构检查结果后，再安排第 3 段输入与移动。

## 2026-10-30：第 3 段输入与移动

### 环境与执行

- Unity 6000.3.24f1，Input System 1.20.0，Test Framework 1.6.0，Windows Editor 的真实 Play Mode。
- 执行 PlayerLocomotionSetup.InstallAndValidate 接入输入/移动，并回归第 2 段的引用和物理射线检查；首次与重复安装均退出 0。
- 功能测试命令参数：`-batchmode -projectPath "E:\UnityProjects\ACT" -runTests -testPlatform PlayMode -testFilter UnityARPG.Tests.PlayerLocomotionTests -testResults <报告路径> -logFile <日志路径>`。运行测试时不加 `-quit`，由 Test Runner 完成后退出。
- 模拟键鼠通过 Input System 事件队列输入，实际运行场景的组件和 CharacterController；测试固定模拟时间步长 1/60 秒，不代表显示设备实际帧率或性能结果。
- 临时输入设置允许无焦点批处理环境处理模拟设备；测试结束恢复原设置、时间步长及后台运行配置。没有持久化测试专用 InputSettings。

### 最终结果

最终 Unity 进程退出码 0，**6 项通过、0 项失败、0 项跳过**。原始结果留档：[Play Mode XML](Evidence/PlayerLocomotion-PlayMode-2026-10-30.xml)。

| 用例 | 检查内容 | 结果 |
|---|---|---|
| WalkSprintAndDiagonalHaveExpectedSpeeds | 匀速步行和斜向移动：1 秒位移 3.5 米±0.12；奔跑 5.5 米±0.15；松开 Ctrl 恢复步速 | 通过 |
| AccelerationBrakingAndTurningAreGradual | 加速、制动和转向不瞬变；停止后无持续水平漂移 | 通过 |
| MovementUsesProjectedCameraDirection | 相机 yaw=90、pitch=70 时，W 沿世界 X 正方向移动，忽略镜头俯角的垂直分量 | 通过 |
| GravityGroundWallAndTargetCollisionsWork | 从 3 米高落地并识别 grounded；奔跑被东墙阻挡；向前移动被中心目标阻挡 | 通过 |
| FocusLossAndDisableClearMotionAndRecaptureConsumesClick | 失焦立即清除输入和惯性；重新聚焦需点击；捕获点击被消费，后续普通点击正常读取；输入禁用/重启后可恢复 | 通过 |
| ReservedKeysDoNotMovePauseOrUnlock | Esc、Shift、Tab、Q/E、中键和右键不执行未实现行为；绑定符合约定，时间缩放保持 1 | 通过 |

两次安装验证均通过灰盒回归；安装后 110 个资产和配置文件在重复安装后哈希无变化，确认不重写已有参数与输入绑定。

### 问题与修正记录

1. 第一轮 6 项均在 SetUp 的捕获步骤失败：批处理未聚焦 Game 视图，默认输入策略未把模拟点击交给玩法。修正测试专用后台与编辑器输入策略后，输入和运动断言正常执行。
2. 第二轮 5 项通过、1 项在 TearDown 失败：Input System 在替换 HideAndDontSave 默认配置时自动销毁了待恢复对象。测试暂时保护原对象、完成后还原 hideFlags，最终全部通过。没有忽略清理异常或跳过断言。
3. 固定编辑器版本首次进入 Play Mode 后自动将 PC_RPAsset 序列化版本 12 更新为 13。旧内容与本机原始模板哈希完全一致，保留 Unity 输出并在重复安装时确认稳定。

本机诊断日志：Logs/PlayerLocomotion-Setup.log、PlayerLocomotion-RepeatSetup.log、PlayerLocomotion-PlayMode.log、PlayerLocomotion-PlayMode-Retry.log、PlayerLocomotion-PlayMode-Final.log。早期失败报告保留在 Logs，最终通过报告已复制到 Evidence。许可证令牌更新诊断不影响本次成功执行，未验证在线服务。

### 人工验收与未验证项

1. 打开 CombatSandbox 并进入 Play Mode；点击 Game 视图，按 WASD，确认屏幕方向与移动方向一致、斜向不更快、转向与起停平滑。
2. 按住 Left Ctrl 奔跑，松开恢复步行；分别走向四面墙和三个目标，确认没有穿透或异常爬升。
3. 切换到其他窗口，返回时确认角色没有继续水平移动；首次点击恢复操作，之后 WASD 正常。编辑器自身的快捷键不属于游戏菜单实现。
4. Esc 不打开菜单，Shift 不闪避，中键不锁定，鼠标移动不旋转相机；这些后续行为尚未实施。检查 Console 无新的红色异常。
5. 如需调整手感，在 PlayerMotor Inspector 修改参数；修改键位使用 PlayerControls.inputactions。重复安装不用于恢复默认参数。

实体键鼠与真实 OS 焦点切换、操作手感、完整坡道/台阶、所有方向碰撞边界、30/60/120 实际帧率比较、性能及 Windows Player 构建仍待后续验收。当前第 3 段完成后停止，等待用户反馈。

## 2026-10-30：第 4A 小段相机验证

- 环境：Unity 6000.3.24f1，Cinemachine 3.1.7，Windows Editor Play Mode。
- 安装入口 FreeCameraSetup.InstallAndValidate：编译、保存后重载、跟踪/输入/Brain/移动参考引用检查通过，Unity 退出 0。
- 使用与第 3 段相同的真实场景输入测试夹具执行 PlayerLocomotionTests。**9 项通过、0 失败、0 跳过**，Unity 退出 0。[原始测试报告](Evidence/FreeCamera-4A-PlayMode-2026-10-30.xml)。

| 新增用例 | 实际断言与结果 |
|---|---|
| FreeCameraFollowsWithoutTurningIdlePlayer | 100 像素水平增量产生约 12 度转角；静止玩家朝向不变；移动后 Rig 跟随 CameraTarget，稳定距离约 3.5 米，相机朝向与 Rig 一致；通过 |
| CameraClampsPitchAndIgnoresLookWhileUnfocused | 大幅鼠标输入被限制在 -30 与 65 度；失焦后鼠标输入不改变镜头方向；通过 |
| CameraMouseDeltaIsIndependentOfTimeStep | 分别使用 1/30、1/120 秒模拟步长，20 像素增量均产生约 2.4 度转角；通过，这不是实际帧率性能测量 |

原有 6 项运动与输入回归全部通过。相机相对移动用例改为暂停相机控制器、转动当前 Rig 参考，以继续验证运动方向的水平投影；未跳过该检查。

本机日志为 Logs/FreeCamera-4A-Setup.log 和 Logs/FreeCamera-4A-PlayMode.log。当前没有新运行截图，Evidence 中第 2 段图片仅代表当时固定镜头布局。

人工验收：打开 CombatSandbox，进入 Play Mode 并点击 Game 视图，移动鼠标检查左右/上下视角，WASD 检查方向与跟随，站立时转镜头检查玩家没有被强制转身。可在 PlayerCameraRig 调整灵敏度与俯仰范围，在 FreeCamera 调整距离和阻尼。

4A 不验收避障：目前 AvoidObstacles 关闭，靠墙或朝地面观察可能穿镜。4B 需完成障碍层过滤、近墙/墙角/地面处理、收缩恢复阻尼及人工手感回归。锁定和构建仍属于后续分段。本轮完成 4A 后停止。

## 2026-10-30：第 4B 小段避障与相机回归

### 环境和执行结果

- Unity 6000.3.24f1、Cinemachine 3.1.7、Input System 1.20.0、Test Framework 1.6.0，Windows Editor 批处理与真实场景 Play Mode。
- 安装命令方法：`-batchmode -quit -executeMethod UnityARPG.Editor.FreeCameraSetup.InstallObstaclesAndValidate`，使用本工程 projectPath。首次执行编译、保存、重载及引用/层过滤检查通过；重复执行仅验证，均退出 0。
- 运行 PlayerLocomotionTests 全组，**13 项通过、0 失败、0 跳过，Unity 退出 0**。[原始 XML 报告](Evidence/FreeCamera-4B-PlayMode-2026-10-30.xml)。
- 新用例仍通过 Input System 模拟事件驱动真实组件，主要模拟时间步长 1/60 秒；墙角和近地面用例包含瞬间转角边界。这不是实际帧率或实体键鼠手感测量。
- 本机日志：Logs/FreeCamera-4B-Setup.log、FreeCamera-4B-PlayMode.log、FreeCamera-4B-Repeat.log。没有新截图；历史截图不代表本轮视角。

| 用例/检查 | 步骤与预期 | 实际结果 |
|---|---|---|
| CameraAvoidsWallAndRecoversGradually | 水平视角向南墙后退奔跑，逐帧检查实体间距与近裁剪面；贴墙距离小于 1 米，转向空旷方向后逐渐恢复约 3.5 米 | 通过；恢复初段没有瞬间拉到全距离，后续距离单调恢复 |
| CameraAvoidsCornerDuringFullOrbit | 玩家位于东北角 (9.45,0,9.45)，镜头每次旋转 15 度，完成一圈；逐帧检查镜头与近裁剪面，朝墙角时缩短到 1 米以内 | 通过 |
| CameraAvoidsGroundAndRestoresDistanceAtHighPitch | 输入达到 -30 度俯仰下限，检查镜头离地至少 0.24 米且距离已缩短；切到 65 度后检查恢复 | 通过；最终距离约 3.5 米 |
| CameraIgnoresCharactersAndTriggerVolumes | 将已有目标移到玩家与镜头之间并用射线确认确实挡路，再放置 CameraObstacle 层 Trigger；相机仍保持约 3.5 米 | 通过；CurrentObstacle 为空，目标和 Trigger 未导致收缩 |
| 原有 9 项回归 | 速度、斜向、转向、地面/墙体/目标碰撞、失焦/禁用/点击恢复、预留输入，以及 4A 相机与时间步长检查 | 全部通过 |
| 保存后重载 | 相机组件、Brain 手动更新、移动参考、五个环境实体层、角色排除均正确 | 通过 |
| 重复安装保护 | 重复运行不得改变既有资产与参数 | 通过；Assets/Packages/ProjectSettings 共 115 个文件无新增，SHA-256 无变化 |

间距检查使用半径 0.23 米的球体，为配置的 0.25 米保留数值容差；近裁剪面检查从镜头中心向四角发出线段，墙体测试宽高比设为 16:9。通过范围限于当前灰盒和参数，不代表所有几何形状或自定义镜头设置。

### 用户人工验收（尚未验证）

1. 打开 CombatSandbox，Game 视图设为 16:9，进入 Play Mode 后点击捕获鼠标。检查 WASD、Ctrl 奔跑、自由旋转和静止时角色朝向正常。
2. 镜头调到接近水平，背向围墙持续后退；相机应留在墙内侧。转向空旷方向或离开墙边，观察镜头能否平滑拉远。
3. 移动到墙角，缓慢与快速转动镜头；再把俯仰推到两端，观察地面和墙边是否有可见穿模、抖动或突跳。
4. 切换到其他窗口，再返回并点击恢复。检查没有残留移动或视角跳转，Console 无新的红色异常。
5. 反馈贴墙时玩家胶囊是否遮挡视野，以及恢复速度是否舒适。若调整距离、阻尼、FOV 或近裁剪面，需要重新检查边缘穿模；无需重跑安装器恢复参数。

当前不包含角色显示模型淡出、动态目标避障及锁定相机。实体键鼠、真实窗口焦点、极贴墙观感、实际 FPS/性能和 Windows 构建仍未验证。本段实现与自动化验证完成后停止，第 5 段另行安排。

## 2026-10-30：第 5 段锁定、切换与回归

### 环境和执行

- Unity 6000.3.24f1、Cinemachine 3.1.7、Input System 1.20.0、Test Framework 1.6.0，Windows Editor 批处理与 Play Mode。
- `TargetLockSetup.InstallAndValidate` 首次安装：编译、场景保存和重载引用检查通过，进程退出 0。再次执行仅验证，退出 0；124 个资产/配置文件无新增、SHA-256 无变化。
- 测试继续运行 `UnityARPG.Tests.PlayerLocomotionTests`，新增锁定用例位于同一个 partial 测试类，复用实际场景与模拟键鼠夹具。
- 首轮 **21 通过、1 失败**：SwitchingUsesDirectionCooldownAndDoesNotWrap 用模拟帧数等待 unscaledTime 冷却，等待不够真实 0.25 秒。改用 WaitForSecondsRealtime(0.3) 等待冷却后，完整复测 **22 通过、0 失败、0 跳过，Unity 退出 0**。[最终原始 XML](Evidence/TargetLock-Stage5-PlayMode-2026-10-30.xml)。
- 首轮报告保留于 Logs/TargetLock-Stage5-PlayMode.xml；复测日志为 Logs/TargetLock-Stage5-PlayMode-Retest.log。安装与重复执行日志分别为 Logs/TargetLock-Stage5-Setup.log、TargetLock-Stage5-Repeat.log。

| 新增用例 | 步骤与预期 | 实际结果 |
|---|---|---|
| LockSelectsCenterAndUnlockPreservesCameraAngle | 中键选中中间目标；纵向大幅移动不改变锁定视角；再次中键解锁，视角不跳回；随后自由鼠标转角正常 | 通过 |
| LockRejectsMissingOffscreenDistantAndOccludedTargets | 依次验证无有效目标、16 米目标、背后目标、实体遮挡；移除遮挡后可获取 | 通过 |
| LockBreaksScreenPositionTiesByDistance | 两个瞄准点放在相同屏幕位置，较远者先登记；关闭其碰撞以隔离可见性，仍须选距离更近者 | 通过 |
| SwitchingUsesDirectionCooldownAndDoesNotWrap | 中间→右；冷却中反向大输入不积压；右侧无候选不循环；冷却后向左依次选中间、左边 | 复测通过 |
| SwitchAccumulatorClearsOnStopAndDirectionChange | 小于阈值后停止再拨动不沿用累计；换向重新计数，连续 40+39+1 像素达到 80 才切换 | 通过 |
| LockRetainsOccludedTargetButRejectsOccludedSwitch | 已锁定目标受遮挡仍保持；对应方向候选被挡则拒绝切换 | 通过 |
| LockUnlocksForDisabledDestroyedOrDistantTarget | 锁后移动到 16 米保持，21 米解锁；目标组件禁用、对象关闭、对象销毁均释放 | 通过 |
| LockedMovementFacesTargetAndAllowsSprintStrafeAndRetreat | Ctrl+D 侧移达到奔跑速度，S 后退增大距离；角色保持面向目标，停步后镜头水平方向跟上目标 | 通过 |
| FocusLossClearsLockAndPartialSwitchGesture | 未完成的拨动后失焦解锁；点击恢复不自动锁回，不残留累计；禁用锁定组件释放目标 | 通过 |

原 13 项自由相机、避障、输入和运动测试全部通过。预留键用例不再把中键作为无行为输入，保留其他预留动作检查。没有删除或跳过既有用例来获得通过结果。

### 用户验收步骤（尚未人工验证）

1. 打开 CombatSandbox、进入 Play Mode 并点击 Game 视图。在初始位置按鼠标中键，检查角色与镜头跟踪中间目标；再次按下应解锁，视角不突然跳回。
2. 锁定时左右拨动鼠标，在三个目标间切换；轻微拨动、纵向移动和冷却内重复拨动不应误切换。最左／最右端继续向外拨动应保持，不循环。
3. 按住 Ctrl 配合 A/D 侧移、S 后退，检查仍朝目标，镜头平滑跟随且围墙避障有效；解锁后恢复自由转镜与朝移动方向转身。
4. 在 Play Mode 的 Hierarchy 中禁用或删除当前目标，确认安全解锁；退出 Play Mode 不保存这些测试性改动。超距与遮挡可按上表布置场景验证，临时实体要放在可检测层。
5. Alt+Tab 切到其他窗口，再返回点击一次；应已解锁且无残留移动，恢复点击不触发攻击。Esc 仍不打开菜单或释放光标，Shift 不执行闪避，Tab 不锁定。
6. 如需调参，修改 Player/TargetLockController 的距离、阈值和冷却，或 PlayerCameraRig/PlayerCameraController 的锁定平滑与俯仰偏移；无需重跑安装器。当前通过镜头与角色朝向观察锁定，没有单独标记 UI。

限制：测试模拟输入与焦点生命周期，并非硬件鼠标或真实 OS 焦点切换；尚未验收快速切换观感、近距离模型遮挡、所有窗口宽高比和实际帧率。没有新截图、性能测量、Windows 构建或运行证据。第 5 段完成后停止，第 6 段再进行综合验证与构建。

## 2026-10-30：第 6 段综合验证与 Windows 首期交付

### 结论与证据

| 验收项 | 实际结果 |
|---|---|
| Editor 编译与 Play Mode 全组 | 26 通过、0 失败、0 跳过；Unity 退出 0，[原始 XML](Evidence/FirstDelivery-PlayMode-2026-10-30.xml) |
| Windows x86-64 Mono 构建 | 成功，开发版，83.4078 秒，171410510 字节；错误 0、警告 1，[构建报告](Evidence/FirstDelivery-Build-2026-10-30.json) |
| 实际独立程序运行 | 启动生成的 EXE，CombatSandbox 正确加载，模拟输入、帧率位移与锁定恢复检查通过，退出 0，[运行报告](Evidence/FirstDelivery-Run-2026-10-30/PlayerRun.json) |
| 真实渲染 | 程序内通过 URP 当前相机输出 1920×1080 图片，已查看蓝色玩家、三个目标、地面围墙及阴影，[运行渲染图](Evidence/FirstDelivery-Run-2026-10-30/LockedView.png) |
| 实体键鼠与真实 OS 窗口焦点 | 未验证，等待用户按下方步骤试玩，不记为通过 |
| 发布版性能、长时间稳定性与完整 Profiler 分析 | 未执行；没有据此宣称所有情况下稳定 1080p、60 FPS |

程序路径：`E:\UnityProjects\ACT\Builds\Windows\UnityARPG-20261030-054723-117\UnityARPG.exe`。构建 GUID 为 `d107d156a4344ccfab6245fddd6dabc5`，与运行报告一致。EXE SHA-256：`30D4B41A85303ABF83C686F06B75AB1681471C79B9DC7FE530EAD09099FDF63D`。PE Machine 为 0x8664，MonoBleedingEdge 存在，测试程序集 UnityARPG.PlayModeTests.dll 不在产物中。

### 自动化覆盖与模拟步长结果

原有 22 项全部回归，包括无目标、阈值和快速切换、无候选不循环、遮挡、超距、组件/对象禁用及销毁、失焦/点击恢复、运动与相机避障。新增 4 项：跨模拟步长匀速位移、反复中键锁定开关后无残留累计、AimPoint 关闭/销毁后解锁，以及 Tab/Esc/Shift 等预留键保持当前锁定并验证失焦后的镜头恢复。

| 模拟步长对应 Hz | W 匀速一秒位移 | W+Ctrl 匀速一秒位移 | W+D 匀速一秒位移 |
|---|---|---|---|
| 30 | 3.500000 m | 5.500000 m | 3.500001 m |
| 60 | 3.500000 m | 5.500000 m | 3.500001 m |
| 120 | 3.500000 m | 5.500000 m | 3.500001 m |

每次先等待加速进入匀速，再测量 1 秒，使用实际 CharacterController；跨步长差满足不超过 5%。该表来自 captureDeltaTime，仅说明时间步长下的行为一致性。

### 独立程序实际帧率与运动测量

环境：Unity 6000.3.24f1、URP 17.3.0、Input System 1.20.0、Cinemachine 3.1.7，Windows64 Mono 开发版，PC 质量档，Direct3D11；CPU 为 i7-12650H，GPU 为 RTX 4060 Laptop，系统内存报告 16088 MB，显存 7956 MB。窗口缓冲尺寸为 1920×1080，批处理图形运行，没有使用 `-nographics`。

条件：运行实例 VSync=0，captureDeltaTime=0，逐次请求目标帧率；每种条件预热 2 秒，再移动 0.6 秒进入匀速，随后采样至少 2 秒。起点位于无水平障碍通道，采样期间检查无侧面碰撞。真实 FPS 按采样帧数/真实秒数计算；两秒等效位移按原始位移×2/实际游戏秒数计算，保留原始数据供复核。

| 请求 FPS | 模式 | 实测平均 FPS | 游戏采样秒数 | 原始位移 m | 两秒等效位移 m |
|---|---|---|---|---|---|
| 30 | 步行 | 30.039 | 2.000253 | 7.000886 | 7.000000 |
| 30 | 奔跑 | 29.989 | 2.000028 | 11.000154 | 11.000000 |
| 60 | 步行 | 59.994 | 2.000368 | 7.001287 | 7.000000 |
| 60 | 奔跑 | 59.984 | 2.000333 | 11.001831 | 11.000000 |
| 120 | 步行 | 119.925 | 2.001076 | 7.003766 | 7.000000 |
| 120 | 奔跑 | 119.961 | 2.000698 | 11.003839 | 11.000000 |

跨帧率等效位移相对差：步行约 0.00000681%，奔跑在报告精度下为 0%；均低于 5%。原始位移差分别约 0.0411%、0.0335%，原始采样时长并非完全相同。这里是六段短时间灰盒测量，不外推为稳定帧率保证、发布版性能或所有硬件结果。

### 构建、运行与资源诊断

- 构建警告为 Unity Services 项目未关联云端 ID。本次离线灰盒未启用相关在线服务，构建和运行仍通过；没有为了消除提示绑定账号或服务。
- 运行报告错误列表为空。开发版退出日志包含 Unity 原生内存统计，本次没有开展长期泄漏分析，不能据此声称无泄漏。
- 图片是实际独立程序相机的渲染输出，非人工操作截图；不包含桌面窗口边框。中间目标部分被玩家胶囊遮挡，近身构图、模型淡出和锁定标记 UI 仍未处理。
- 本机日志：Logs/FirstDelivery-PlayMode.log、FirstDelivery-Build.log、FirstDelivery-Player.log。原有资源和配置共 124 个，本段已有文件哈希变化为构建场景列表，以及 Unity 重新序列化的 ProjectSettings.asset、UnityConnectSettings.asset、PC_RPAsset.asset、DefaultVolumeProfile.asset、UniversalRenderPipelineGlobalSettings.asset；没有重建 .meta、修改玩法场景或升级包。

### 复现与人工验收

1. 保留完整构建目录，双击 UnityARPG.exe。无需安装 Unity Editor 即可运行；不要只移动 EXE。该步骤的实体键鼠效果仍待用户反馈。
2. 点击窗口后使用 WASD、Left Ctrl、鼠标转镜头；中键锁定／解锁，锁定时左右拨动切换目标，检查侧移和后退仍面向目标。测试墙边与墙角是否有明显穿镜或抖动。
3. Alt+Tab 切换窗口，再回来点击一次；确认无残留移动、已经解锁，恢复点击不当作攻击。Esc 不打开菜单、不释放光标；Left Shift 不闪避，Tab 不锁定。
4. 观察近身构图与锁定切换手感，记录操作步骤及实际表现。当前没有退出菜单，可使用 Alt+F4 结束程序。
5. 重新构建使用 UnityARPG > Build > Build First Delivery Windows64。工具输出新目录，保留旧产物；它只检查并使用既定 Mono 后端，不升级编辑器或依赖。
6. 自动运行验证时，在该 EXE 后传入 `-batchmode -screen-fullscreen 0 -screen-width 1920 -screen-height 1080 -unityarpg-validate -validationOutput "新的绝对输出目录" -logFile "日志绝对路径"`。使用新目录保留旧证据；正常试玩不要传入验证参数。结果必须重新读取 JSON 与退出码，不能沿用本次结论。

首期实现、自动化、构建与实际程序验证交付完成，本轮停止。人工键鼠验收、长时间性能及已列出的显示问题保持待验证／待改进状态，后续基础攻击另行安排。

## 2026-10-30：阶段 2A 单次轻击

### 环境、执行与结论

使用既定 Unity 6000.3.24f1、URP 17.3.0、Input System 1.20.0、Cinemachine 3.1.7、Test Framework 1.6.0，在实际 CombatSandbox 运行 Play Mode 测试。沿用模拟键鼠、临时 InputSettings 和 1/60 秒 captureDeltaTime；跨窗口测试单独使用 0.32 秒时间步长。未把模拟步长当作实际帧率测量。

| 检查项 | 实际结果与结论 |
|---|---|
| 首次批处理启动 | 退出 198，许可证无效，在导入前停止；用户已在 Unity Hub 恢复许可证 |
| 重新安装与编译 | 退出 0，参数、Animator、武器显示和三靶子的引用在场景保存重载后校验通过 |
| 首轮 Play Mode | 33 项中 32 通过、1 失败；闪色恢复使用精确浮点比较，不是动作或命中失败 |
| 修正断言后全组复测 | 33 通过、0 失败、0 跳过，退出 0；[原始通过 XML](Evidence/BasicAttack-2A-PlayMode-2026-10-30.xml) |
| 恢复颜色原始误差 | 四通道距离 4.21468478e-8，低于断言容差 1e-6；共享材质原色精确不变检查通过 |
| 重复安装保护 | 退出 0，157 个资产/配置文件无新增且 SHA-256 均不变；已有参数未保存重写 |
| 实体键鼠、实际 Alt+Tab、近身挥刀观感 | 未验证，待用户按下方步骤验收 |
| 包含轻击的 Windows 构建与运行 | 本段未执行；第 6 段旧 EXE 与截图不包含轻击 |

本机日志为 `Logs/BasicAttack-2A-Setup.log`（许可证失败）、`BasicAttack-2A-Setup-Retry.log`、`BasicAttack-2A-Setup-Repeat.log`、`BasicAttack-2A-PlayMode.log` 及 `BasicAttack-2A-PlayMode-Retest.log`，均保留。本轮只调整新测试中的颜色比较，未改变运行时反馈规则。

相对实施前 131 个 Assets/Packages/ProjectSettings 文件，已有变化仅为 `PlayerMotor.cs` 和 `CombatSandbox.unity`；新增 26 个代码、配置、动画和 `.meta` 文件。原输入资产、Player.prefab、材质、依赖与 ProjectSettings 哈希未变。未创建提交。

### 新增自动化覆盖

以下 7 项均执行实际场景中的输入读取、Update/LateUpdate、碰撞查询与 Animator；原有 26 项移动、相机、锁定、焦点和模拟步长回归也全部通过。

| 场景与步骤 | 预期 | 实际 |
|---|---|---|
| 正面接近中央靶子，为同一目标增加第二个碰撞体，执行两次独立轻击 | 前摇无伤害，经过 Active/Recovery 回 Idle；武器姿态变化后恢复，每次只算一次 | 通过，第一次命中 1 次、伤害 10，第二次命中累计 2 次 |
| 按住左键 90 帧，再在后续一次攻击中反复点击 | 按住不连发，忙碌点击不缓存，完成后不自动追加攻击 | 通过 |
| 空中移动奔跑后轻击，持续按方向键 | 水平位移与转向停止，仍下落；动作结束恢复移动 | 通过 |
| 靶子分别置于背后、超出范围和前方有墙位置，再移除墙 | 背后、远处与被环境遮挡的目标不受伤；移除墙后正面靶子受伤 | 通过 |
| 前摇时失焦，再恢复捕获；再次前摇时禁用攻击组件 | 立即取消，无延迟命中；捕获点击不攻击，重新启用后可正常轻击 | 通过 |
| 出手后将模拟时间步长改为 0.32 秒，跨过整个 Active 区间 | 仍结算一次，随后动作结束，没有漏判或重复结算 | 通过 |
| 命中后检查属性块颜色、共享材质和恢复颜色 | 发生闪色，结束后恢复，共享 Target.mat 不改变 | 通过；恢复色采用明确浮点容差 |

当前测试不验证刀刃连续扫掠、动态敌人高速穿过判定盒、超过 32 个重叠碰撞体、人形动画混合或受击死亡；这些尚未实现。固定盒覆盖与显示刀刃可能存在偏差，需在正式动画接入时再验收。

### 人工试玩与复现

1. 使用 Unity Hub 打开工程，进入 `Assets/_Game/Scenes/CombatSandbox.unity` 的 Play Mode。第一次点击 Game 视图仅捕获控制；本次轻击需要在 Editor 试玩，旧 Windows EXE 没有此功能。
2. 可先中键锁定中央靶子，再用 WASD 靠近到约 1.4 米，松开方向键，单击左键。预期灰盒刀经历准备、挥动和收回，靶子短暂变黄。选中对应目标的 DamageReceiver，查看 Hit Count 每次增加 1、Total Damage 增加 10。
3. 按住左键、在攻击中重复点击，确认动作结束后不会自行再出手。移动或奔跑时出手，确认攻击期间停步并保持出手方向，结束后恢复；锁定镜头仍跟随。
4. 面向空处或距离过远时出手不增加靶子计数；前摇时 Alt+Tab，回来第一次点击只恢复控制，不应补发攻击。已在生效阶段结算的伤害不会回滚。
5. 观察贴近目标的刀刃显示、锁定构图与停步手感，记录具体操作及实际现象。当前没有命中数 UI、生命条、锁定标记或退出菜单，不把这些视为已经实现。
6. 调整 `Assets/_Game/Data/Combat/LightAttack1.asset` 的阶段时长、伤害、Hit Center 和 Hit Half Extents；PlayerAttackController 的环境阻挡层已设为 CameraObstacle。无需重新安装来调参。当前没有重击、蓄力或三段连击。
7. Test Runner 的 PlayMode 页运行 PlayerLocomotionTests 可复测全组。菜单 `UnityARPG > Combat > Install Basic Light Attack 2A` 已执行，重复运行只验证配置，不恢复默认值。

2A 的实现与自动化留档完成，本轮停止，等待人工反馈或下一小段指令。没有新增真实运行截图、性能测量或独立程序测试结论。

## 2026-10-30：阶段 2B 三段轻击与缓存

### 执行环境与结论

环境仍为 Unity 6000.3.24f1、URP 17.3.0、Input System 1.20.0、Cinemachine 3.1.7、Test Framework 1.6.0。使用真实 CombatSandbox、模拟键鼠和临时 InputSettings；普通用例采用 1/60 秒 captureDeltaTime，跨完成点用例采用 0.32 秒。没有修改包或工程配置，没有进行实际帧率测量。

| 验收项 | 实际结果 |
|---|---|
| Editor 编译、安装、保存重载 | 退出 0，三份攻击参数与四个 Animator 状态引用校验通过 |
| 完整 Play Mode 回归 | 首轮 41 通过、0 失败、0 跳过，退出 0；[原始 XML](Evidence/LightCombo-2B-PlayMode-2026-10-30.xml) |
| 三击结算 | 同一目标每击一次，共 3 次、40 点；同目标额外碰撞体不重复结算 |
| 重复安装 | 退出 0，171 个 Assets/Packages/ProjectSettings 文件无新增且 SHA-256 无变化 |
| 第一击与无关资源保护 | LightAttack1.asset、LightAttack1.anim、Idle.anim、PlayerMotor、输入、Prefab、材质、包及 ProjectSettings 哈希未变 |
| 实体键鼠节奏、实际 Alt+Tab、挥刀观感 | 未验证，等待用户试玩反馈 |
| 包含 2B 的 Windows 构建和独立程序运行 | 未执行；第 6 段旧 EXE 不含攻击功能，旧截图不作为连段证据 |

本机日志：`Logs/LightCombo-2B-Setup.log`、`LightCombo-2B-Setup-Repeat.log`、`LightCombo-2B-PlayMode.log`。相对段前 157 个文件，已有内容变化为 PlayerAttackController.cs、PlayerAttackPresentation.cs、BasicAttackSetup.cs、PlayerLocomotionTests.Attack.cs、CombatSandbox.unity、PlayerAttack.controller；新增 14 个源代码、攻击参数、动画及对应元数据文件。未修改既有 `.meta`，未创建 Git 提交。

### 新增用例与回归

新增 8 项，原 33 项回归保留；其中旧“忙碌点击不缓存”测试改为当前约定的“按住不连发、过早缓存过期”，没有再要求合法窗口内的点击被丢弃。

| 操作与场景 | 预期 | 实际 |
|---|---|---|
| 近身出第一击，在每次收招前再次点击；目标增加额外碰撞体 | 按 1→2→3 进入对应动画，每击一次，合计伤害 40 | 通过 |
| 第一击结束前连续点击两次，然后不再输入 | 只缓存一个后续动作，不排队到第三击 | 通过，共 2 次、22 点 |
| 第一击结束后短暂停留再点击，第二击结束后等待 0.5 秒再点击 | 窗口内续第二击，超时后回第一击；动作 Idle 与连段记忆独立 | 通过，伤害顺序 10／12／10 |
| 第三击收招前按住左键，直到动作结束后仍按住 | 不缓存、不自动开始第四击；释放后重新点击从第一击开始 | 通过，重新点击后累计伤害 50 |
| 已缓存下一击时失焦，再返回点击捕获 | 清空缓存和连段，无补发；已结算伤害保留，后续新点击从第一击开始 | 通过 |
| 已缓存下一击时禁用攻击组件，等待后重新启用 | 不补发缓存，进度归零，可以重新正常出手 | 通过 |
| 在收招前缓存，下一帧时间步长增至 0.32 秒并越过完成点 | 按完成点判断缓存，仍接第二击；两击各算一次 | 通过，共 22 点 |
| 空中空挥，持续按方向与奔跑键，并缓存第二击 | 无命中也能续段；衔接期间无水平运动和转向空隙，重力继续，最后恢复移动 | 通过 |

原输入、移动、镜头、避障、锁定、焦点、预留键、模拟步长、闪色、遮挡与轻击去重检查均通过。三段武器动画以 Animator 状态及已有姿态检查验证，未拍摄本段真实渲染截图；没有据此声称正式动画手感已验收。

### 参数与人工验收步骤

| 参数 | 当前初值 |
|---|---|
| 第一击前摇／生效／后摇、伤害 | 0.18／0.12／0.30 秒，10 |
| 第二击前摇／生效／后摇、伤害 | 0.16／0.14／0.28 秒，12 |
| 第三击前摇／生效／后摇、伤害 | 0.24／0.16／0.42 秒，18 |
| Input Buffer Duration | 0.20 秒，一个槽位，新点击刷新期限 |
| Combo Continuation Window | 完整收招后 0.35 秒，超时回到第一击 |

1. 在 Editor 打开 CombatSandbox 并进入 Play Mode，点击 Game 视图捕获控制。靠近并朝向一个靶子，可先中键锁定；当前需在 Editor 试玩，旧 Windows 包没有本段内容。
2. 点击左键出第一击，在武器接近收回时再点击，第二击同样操作，预期斜斩→横斩→终结斩。全程保持约 1.4 米距离，观察靶子三次闪色；DamageReceiver 的 Hit Count 累计增加 3、Total Damage 增加 40。
3. 先只打一击，收招后短暂停留再点击，应接第二击；等待明显超过 0.35 秒再点击，应回第一击。空挥同样允许续段，不要求命中。
4. 尝试按住左键、出手后立即快速双击、收招前重复点击：按住应只出一次，过早的缓存应失效，合法时段的重复点击只保留一个后续动作。第三击中点击或按住不应自动开启新一轮。
5. 在已经准备续击时 Alt+Tab，返回后的首次点击仅恢复捕获；随后新点击应从第一击开始。测试攻击中持续按 WASD／Ctrl，确认缓冲衔接时仍停步，结束后恢复移动。
6. 在 `Assets/_Game/Data/Combat/LightAttack1.asset` 至 `LightAttack3.asset` 调整每击时长、伤害和判定盒；在场景 Player 的 PlayerAttackController 调整缓存及续段期限。无需重新安装来调整参数，记录手感问题对应的参数与复现步骤。
7. Test Runner 的 PlayMode 页运行 PlayerLocomotionTests 可复测全组。菜单 `UnityARPG > Combat > Install Three Light Combo 2B` 已执行，重复运行只验证，遇部分配置或路径冲突时停止而不覆盖。

当前不验证重击、蓄力、闪避取消、受击死亡、人形动作混合、高速动态目标扫掠或长时间性能；这些未在本段实现。低帧率下新一击从实际观察到完成的帧末开始，存在帧量化误差，不能把跨完成点用例当作整套攻击帧率无关的证明。2B 留档后停止，等待人工反馈或继续指令。

## 2026-10-30：阶段 2C1 普通重击突刺

### 环境、结果与证据

使用既定 Unity 6000.3.24f1、URP 17.3.0、Input System 1.20.0、Cinemachine 3.1.7、Test Framework 1.6.0，在真实 CombatSandbox 中运行 Play Mode。沿用模拟键鼠、临时 InputSettings 和 1/60 秒模拟步长，重击跨步长用例使用 0.32 秒；本段未测实际帧率。

| 检查项 | 实际结果 |
|---|---|
| 编译、资源创建、场景保存重载 | 退出 0，重击参数、武器位置曲线、五个 Animator 状态及原轻击引用验证通过 |
| 完整 Play Mode 回归 | 首轮 50 通过、0 失败、0 跳过，退出 0；[原始 XML](Evidence/HeavyAttack-2C1-PlayMode-2026-10-30.xml) |
| 普通重击范围与结算 | 2.6 米前方目标可命中，侧后方不误伤，多碰撞体只结算 22 点一次 |
| 武器表现与根对象 | 测试观察到武器前伸超过 0.5 米并回到初始局部位置，角色无水平突刺位移 |
| 重复安装保护 | 退出 0，179 个资产/配置文件无新增且 SHA-256 全部相同 |
| 既有资源保护 | 三份轻击参数、三份轻击动画、Idle、ComboContext、PlayerMotor、输入绑定、Prefab、材质、包与 ProjectSettings 哈希未变 |
| 实体键鼠、实际 Alt+Tab、动作节奏与视觉观感 | 未验证，待人工反馈 |
| 蓄力与包含攻击的新 Windows 构建 | 未实施；2C2 和 2D 分别处理，旧首期 EXE 不含攻击 |

本机日志为 `Logs/HeavyAttack-2C1-Setup.log`、`HeavyAttack-2C1-Setup-Repeat.log`、`HeavyAttack-2C1-PlayMode.log`。相对段前 171 个资产/配置文件，已有变化为 PlayerAttackController.cs、PlayerAttackPresentation.cs、PlayerInputReader.cs、LightComboSetup.cs、PlayerLocomotionTests.cs、CombatSandbox.unity 和 PlayerAttack.controller；新增 8 个代码、参数、动画及元数据文件。没有改写原 `.meta` 或创建 Git 提交。

### 新增 9 项用例

原 41 项继续回归，其中预留键检查移除已经实现的右键，Esc／Shift／Tab／Q／E 仍执行原检查。

| 操作与场景 | 预期 | 实际 |
|---|---|---|
| 玩家正前方 2.6 米放目标，先轻击，再重击；另置侧后方目标并为正面目标增加碰撞体 | 第一轻击够不到，重击只命中正面一次；可见武器前伸并复位 | 通过，正面 1 次、22 点，侧后方 0 次 |
| 在重击与目标间放 CameraObstacle 墙，移除后以 0.32 秒步长再次出手 | 墙体阻挡伤害，移除后跨大步长也只结算一次 | 通过 |
| 轻击 1 → 缓存重击 → 缓存轻击，同时持续按方向和奔跑键 | 从轻击第一段重新开始，衔接无空闲运动帧，武器位置复原 | 通过，共 3 次、42 点 |
| 第一击尾部依次输入重、轻；第二轻击尾部依次输入轻、重 | 每次只执行最后合法请求，不形成多动作队列 | 通过，实际顺序轻 1、轻 2、重，共 44 点 |
| 三段轻击后缓存重击 | 终结击可以转重，随后轻击上下文归零 | 通过，共 4 次、62 点 |
| 同帧按左右键并保持，之后尝试过早再次按重击 | 同帧只出重击，按住不连发，过早缓存会过期 | 通过 |
| 重击收招前缓存轻击，再分别失焦、禁用攻击组件，之后恢复 | 清空动作和缓存，武器复位，无延迟补发；再次重击可用 | 通过，已命中伤害未回滚 |
| 恢复捕获时保持左键，再按右键，随后仅释放左键，最后全释放 | 捕获阶段两种攻击都不触发，全释放后新右键正常出重击 | 通过 |
| 空中奔跑时重击 | 水平移动与转向停止，重力继续，攻击结束恢复移动 | 通过 |

该验证不证明真正刀刃扫掠、动态高速目标完整碰撞、所有帧率下攻击总时长一致、架势伤害或正式人形动画。没有新运行截图或独立程序证据，不复用旧首期图片证明突刺表现。

### 参数与人工试玩

普通重击参数资产为 `Assets/_Game/Data/Combat/HeavyAttack.asset`：前摇 0.32 秒、生效 0.14 秒、后摇 0.46 秒、伤害 22；盒中心 (0,1,1.55)，半尺寸 (0.35,0.55,1)。共享缓存期限仍为 0.20 秒；第一、二轻击收招后的续段期限仍为 0.35 秒。参数均为灰盒初值。

1. 在 Editor 打开 CombatSandbox 并进入 Play Mode，点击 Game 视图捕获。靠近并朝向目标，单击右键，应先准备再突刺并收回；命中时目标闪黄，DamageReceiver 命中次数加 1、伤害加 22。当前右键按下即普通重击，按住不会蓄力或自动连发。
2. 在近身约 1.4 米处，依次于收招前输入左键、右键、左键，检查轻 1 → 重 → 轻 1，合计 42 点。尝试三轻击后接重击，合计 62 点；观察是否有多余动作、意外前冲或武器偏移残留。
3. 拉开到约 2.6 米再比较第一轻击和重击；转身或移到目标侧方检查窄判定。判定仍是固定盒近似，手感与显示范围需要人工评价。
4. 在收招前先按轻后按重，或先按重后按轻，检查只接最后合法请求。同帧左右键按下应优先重击；第三轻击中的轻击请求不缓存到新一轮，但允许转重击。
5. 攻击中持续按 WASD／Ctrl，检查停步、重力与结束后恢复。Alt+Tab 返回时，捕获点击不能攻击；如果左右键仍按着，应先松开再重新输入。实际 OS 焦点结果请按观察反馈。
6. 阶段时长、伤害和盒范围在 HeavyAttack.asset 调整，共享缓存时间在场景 Player 的 PlayerAttackController 调整。无需重新执行安装器；当前没有生命、死亡或架势系统。
7. Test Runner 的 PlayMode 页运行 PlayerLocomotionTests 可复测全组。`UnityARPG > Combat > Install Normal Heavy Attack 2C1` 已执行，重复运行只检查现有配置。请使用 Editor 试玩，旧 Windows 程序不含攻击。

2C1 的实现、自动化与留档完成后停止。2C2 蓄力尚未实施，人工手感、真实窗口焦点、新构建和性能结果不记为通过。

## 2026-11-03：阶段 2C2 蓄力重击初版（历史记录）

本节保留“蓄满等待松开”初版的真实测试与验收步骤，已由下方“蓄满自动出招”修订替代，不作为当前操作说明。

### 环境、执行与证据

使用 Unity 6000.3.24f1、URP 17.3.0、Input System 1.20.0、Cinemachine 3.1.7、Test Framework 1.6.0，在真实 CombatSandbox 场景运行 Play Mode；通过测试设备注入鼠标和键盘事件。默认模拟步长 1/60 秒，阈值用例分别切换为 1/30、1/60、1/120 秒。不是实体键鼠试玩或实际帧率性能测试。

- 首次受限环境安装：许可证 IPC 拒绝连接，编辑器崩溃，退出码 -536870911。日志 `Logs/ChargedHeavy-2C2-Setup.log`；此运行未完成安装，不计成功。
- 正常用户环境安装：许可证授权解析成功，编译、资源创建、场景保存及重载验证完成，退出码 0。日志 `Logs/ChargedHeavy-2C2-Setup-User.log`。
- 完整 Play Mode：**60 项，60 通过、0 失败、0 跳过，Unity 退出码 0**。保留原 50 项回归，仅将原双键长按测试改为“蓄满等待松开、释放强化、按住不连发”的新语义；新增下表 10 项。
- 测试日志 `Logs/ChargedHeavy-2C2-PlayMode.log`，结果 `Logs/ChargedHeavy-2C2-PlayMode.xml`，留档 [测试 XML](Evidence/ChargedHeavy-2C2-PlayMode-2026-11-03.xml)。该组第一次执行即全部通过，无失败重跑。
- 重复安装：退出码 0，明确走已有配置只验证分支；前后 187 个 Assets／Packages／ProjectSettings 文件 SHA-256 完全一致。日志 `Logs/ChargedHeavy-2C2-Setup-Repeat.log`。
- 本轮既有资产／配置文件变化仅有三个运行时脚本、一份旧重击测试、CombatSandbox 场景和 PlayerAttack.controller。新增安装器与测试脚本、强化参数与动画以及其 .meta；已有 .meta、原轻重参数／动画、Player.prefab、Input Actions、材质、Packages 与 ProjectSettings 未改动。

### 新增用例及实际结果

| 用例 | 步骤与预期 | 实际结果 |
|---|---|---|
| ChargeThresholdUsesGameTimeAt30And60And120Steps | 三种模拟步长下在阈值前松开为普通；达到阈值后松开为强化 | 通过；阈值时间见下表 |
| ChargedThrustHasLongerReachOneHitAndContinuousPreparation | 目标距 3.2 米，普通打不到；满蓄等待不伤害，松开姿态连续；多碰撞体只命中一次，侧后方不命中 | 通过；36 点一次，武器最大前伸大于 0.9 米，结束回位，无角色水平位移 |
| BufferedHoldStartsChargeAfterRecoveryThenBranchesToFirstLight | 轻击后摇缓存按住；收招后才计时；强化后接轻击第一段 | 通过；轻 1 → 强化 → 轻 1 共 3 次、56 点，无空闲衔接帧 |
| ExpiredHeldRequestDoesNotStartLateOrAttackOnRelease | 轻击前期按住导致缓存过期，继续按住及之后松开均不补发，重新点击才执行 | 通过；原轻击一次，重新点击后累计 32 点 |
| ChargeBlocksMovementAndLightRequestsButKeepsGravity | 空中按移动／奔跑并蓄力，蓄力中按左键 | 通过；水平／转向受限，重力继续，左键不缓存，出招结束恢复移动 |
| ChargeCancellationClearsStateAndRequiresFreshPress | 满蓄分别显式取消、禁用攻击组件、禁用输入，再恢复并松开 | 通过；无延迟伤害，计时／缓存／连段清空，武器回位，新按下可再次攻击 |
| FocusLossCancelsFullChargeAndRecaptureDoesNotReleaseAttack | 满蓄失焦，恢复时左右键共同保持，再分别松开 | 通过；捕获期间无蓄力，松开不攻击，新点击普通伤害 22 |
| NewLightRequestReplacesBufferedHoldWithoutDelayedCharge | 后摇先按住右键，再按轻击覆盖，同时继续保持右键 | 通过；仅续第二轻击，两击共 22 点，不延迟蓄力 |
| SameFrameRightTapProducesOneNormalHeavy | 同一输入更新内按下与释放右键 | 通过；普通重击一次 22 点，不卡蓄力 |
| ChargedThrustChecksWallAndLargeFrameOnlyHitsOnce | 满蓄隔墙释放；移除墙后再次释放，步长 0.32 秒跨生效区间 | 通过；墙阻挡时零次，移除后一次 36 点，无重复命中 |

| 模拟步长 | 蓄满阈值 | 实测游戏时间（包括开始观察前已累计时间） |
|---|---|---|
| 1/30 秒 | 0.75 秒 | 0.766667 秒 |
| 1/60 秒 | 0.75 秒 | 0.766667 秒 |
| 1/120 秒 | 0.75 秒 | 0.758333 秒 |

时间来自测试 XML 输出。边界按帧采样，包含浮点累计误差；用例容差为两个模拟步长。这组数据不代表真实 FPS、物理鼠标响应时延或帧率无关的完整连招总时长。

### 人工验收步骤与未验证项

1. 用指定 Unity 打开 CombatSandbox，进入 Play Mode 并点击 Game 视图恢复控制。走近中央目标，短按右键后松开，预期普通突刺一次 22 点；按住约 0.75 秒以上再松开，预期强化突刺一次 36 点。观察 DamageReceiver 的命中数与累计伤害。
2. 蓄满后继续按住，预期武器保持回拉姿态、目标不受伤；松开后才出招。比较普通与强化的范围、前伸和后摇，评价短按延迟及蓄力风险是否合适。当前没有蓄力进度 UI。
3. 尝试轻击收招前短点右键接普通重击，或收招前按住右键在收招后开始蓄力；观察蓄力时间从实际进入准备姿态后开始。过早按住使缓存过期时应松开再按，不能一直按住自动续招。
4. 蓄力时按 WASD／Ctrl 和左键，预期不移动、不转向、不缓存轻击；松开后完成动作再恢复移动。强化收招前按左键，预期接第一轻击，轻 1 → 强化 → 轻 1 合计 56 点。
5. 满蓄时 Alt+Tab 离开，再返回点击捕获；预期蓄力已取消，捕获及松开不攻击。真实 OS 焦点、设备输入与窗口切换须用户实际操作后反馈，目前只完成模拟检查。
6. 蓄满时间在 PlayerAttackController 的 Full Charge Duration 调整；伤害、阶段和范围在 ChargedHeavyAttack.asset 调整。安装器已经执行，无需重跑；重复执行只验证，不恢复默认值。
7. 需要复测时在 Test Runner 的 PlayMode 页运行 PlayerLocomotionTests。当前仍须在 Editor 试玩；旧 Windows 程序不含任何攻击，包含攻击的新构建属于下一小段 2D。

本段没有新 Windows 构建、独立运行、真实截图、实际 FPS／Profiler 测量或正式美术适配。人工体验和 2D 未完成，保留待验收状态。2C2 的实现、自动化与留档到此停止。

## 2026-11-03：2C2 蓄满自动出招修订（当前行为）

用户明确选择“松开出招，蓄满后自动出招”。本节及 README 替代上方初版的操作步骤，原测试与 XML 留作历史证据，不覆盖或改写旧结论。

### 验证结果

使用相同 Unity 6000.3.24f1 及既定依赖，在正常用户环境运行真实 CombatSandbox 的完整 PlayerLocomotionTests：**60 项、60 通过、0 失败、0 跳过，Unity 退出码 0**。本次编译及第一次复测即成功。结果为 `Logs/ChargedHeavy-2C2-Auto-PlayMode.xml`，日志为同名 `.log`，留档 [当前测试 XML](Evidence/ChargedHeavy-2C2-Auto-PlayMode-2026-11-03.xml)。

| 检查 | 实际结果 |
|---|---|
| 阈值前松开 | 30／60／120 模拟步长均为普通重击 |
| 蓄满不松开 | 自动进入 ChargedHeavy 的 Windup；游戏时间分别为 0.766667／0.766667／0.758333 秒，配置阈值 0.75 秒，用例容差两个步长 |
| 自动出招的表现与判定 | 准备姿态衔接无回到待机的跳变，仍经过前摇才命中；3.2 米目标一次 36 点，侧后方不命中，多碰撞体不重复 |
| 持续按住与后续释放 | 双键同时按下优先蓄力，持续按住 150 帧只自动攻击一次；结束后松开不补发普通重击，新按下仍可攻击 |
| 后摇缓存 | 按住缓存从收招后才计时，自动强化后可衔接第一轻击；过期或被轻击覆盖的按住请求不会延迟蓄力 |
| 临界蓄力取消 | 接近阈值时显式取消、禁用攻击或输入，恢复后继续按住超过阈值也不出招；松开不补发，武器复原 |
| 失焦与捕获 | 分别在接近蓄满和已经自动进入前摇时失焦，无延迟命中；返回捕获期间按住左右键、之后释放均不攻击，新点击有效 |
| 其他回归 | 原轻击、普通重击、运动、相机、锁定、墙体遮挡、同帧短按及大帧跨生效检查全部通过 |

本次仅改两个运行时脚本（其中表现脚本只更新说明注释）、两份测试及相关文档；对比任务开始的 SHA-256，场景、动画、攻击参数、输入绑定、材质、预制体、全部 .meta、Packages 和 ProjectSettings 未改动。没有重新安装资源的必要，故未重复运行安装器。

### 当前人工验收步骤

1. 在 Unity Editor 打开 CombatSandbox 并进入 Play Mode，靠近目标。右键短按后松开应出普通突刺，伤害 22；持续按住约 0.75 秒应自动进入强化突刺，随后命中 36 点，无需松开。
2. 自动出招后继续按住数秒，预期只攻击一次；之后松开，预期不补发第二击。再次按下并松开，可正常执行下一次普通重击。
3. 在轻击收招前按住右键，预期完整收招后才开始蓄力计时，蓄满自动强化；强化收招前可接轻击第一段。尝试过早输入和轻击覆盖缓存，检查不会延迟触发蓄力。
4. 分别在蓄力中和强化突刺前摇时 Alt+Tab 离开，再返回点击捕获，检查无延迟出招及恢复点击误攻击。真实窗口焦点与实体鼠标仍需反馈，不把模拟输入结果当作人工验收。

阈值和攻击参数位置未变，当前不新增蓄力 UI 或玩法取消窗口。没有新 Windows 构建、独立运行、截图或真实性能测量；旧 Windows 包仍不含攻击。停在 2C2 修订，下一小段仍为 2D。

## 2026-11-08：阶段 2D 综合验证与 Windows 基础攻击交付

### 环境、范围与自动化结果

固定 Unity 6000.3.24f1、URP 17.3.0、Input System 1.20.0、Cinemachine 3.1.7、Test Framework 1.6.0。Play Mode 仍加载真实 CombatSandbox，使用模拟设备和可控步长。完整回归 **63 项，63 通过、0 失败、0 跳过，Unity 退出码 0**；本段第一次执行即通过，证据 [Play Mode XML](Evidence/BasicCombat-2D-PlayMode-2026-11-08.xml)，日志 `Logs/BasicCombat-2D-PlayMode.log`。

| 新增用例 | 步骤与预期 | 实际结果 |
|---|---|---|
| SwitchingLockDuringAttackKeepsStrikeDirectionUntilRecoveryEnds | 锁定中央目标，轻击期间切到右侧；出手方向保持，收招后恢复朝向新目标 | 通过；攻击中角度差小于 0.01°，收招后转向大于 10° |
| DisabledReceiverAndDestroyedTargetDoNotProduceHitsOrStuckActions | 禁用接收者时攻击不命中；再次前摇中销毁目标；无目标时蓄满自动出招 | 通过；禁用时零命中，动作正常结束，释放不补发 |
| LosingLockedTargetWhileChargingFinishesWithoutRetargeting | 蓄力时禁用锁定目标，等待自动强化结束 | 通过；安全解锁、蓄力继续、不自动换目标、其他目标未受伤 |

其余 60 项覆盖输入、运动、相机、锁定、轻重衔接、缓存、焦点与取消、遮挡和跨帧判定。随后完善独立程序的截图方式，经过重新编译构建及实际 Player 复测；没有改变已测试的玩法逻辑或参数。

### 最终构建与身份

| 项目 | 实际结果 |
|---|---|
| 入口 | [UnityARPG.exe](../Builds/Windows/UnityARPG-20261107-183101-342/UnityARPG.exe)，需完整同级目录 |
| 平台／后端 | Windows x86-64／Mono，Development Build |
| 构建结果 | Succeeded；Unity 退出码 0；0 错误、1 警告 |
| 警告 | 工程未关联 Unity Services 项目 ID，未为此修改配置或关联外部项目 |
| 体积／耗时 | 171459499 字节／14.9877312 秒，取自 BuildReport |
| Build GUID | `74ce9a30eb7b41359aa389bb517d6ae5`，与实际 PlayerRun JSON 一致 |
| EXE SHA-256 | `30D4B41A85303ABF83C686F06B75AB1681471C79B9DC7FE530EAD09099FDF63D` |
| UnityARPG.Runtime.dll SHA-256 | `51436006D226C7C4D1B938B783822E20C235559E5738BE25E0BDB8A2FBFB2894` |
| globalgamemanagers SHA-256 | `4E619C8DF4548776DF43223C2AA6DF766BD44DC93E4B46660C5793467A9DB94D` |
| 测试程序集 | 构建 Managed 目录中无 UnityARPG 测试程序集 |

构建目录使用 UTC 时间，因此目录为 20261107，上海本地交付日期为 2026-11-08。EXE 是 Unity 启动器，可能与同引擎旧版本哈希相同；版本身份同时核对 Build GUID、运行时 DLL 和数据文件，不只凭 EXE 哈希判断内容。

最终报告：[Build JSON](Evidence/BasicCombat-2D-Build-Final-2026-11-08.json)，日志 `Logs/BasicCombat-2D-Build-Final.log`。首轮构建及其证据也保留在 `UnityARPG-20261107-182624-719` 和 `Evidence/BasicCombat-2D-Build-2026-11-08.json`；当前交付以上方最终入口为准。

### 实际独立运行

最终 EXE 以图形批处理模式运行，1920×1080、D3D11、PC 质量档，CPU 为 i7-12650H、GPU 为 RTX 4060 Laptop GPU，系统内存 16088 MB、显存 7956 MB（SystemInfo 报告）。临时关闭实例 VSync，Time.captureDeltaTime 为 0，按请求帧率运行并读取真实时间与游戏时间；未修改项目设置。

Player 退出码 **0**，JSON 的 `passed=true`、`combatRequested=true`、`combatValidated=true`、`errors=[]`，记录 **91 条流程与断言检查**。这些检查条目不等于 91 个独立测试用例。原始证据：[PlayerRun.json](Evidence/BasicCombat-2D-Run-Final-2026-11-08/PlayerRun.json)，日志 `Logs/BasicCombat-2D-Player-Final.log`。

| 请求 FPS | 攻击采样实际平均 FPS | 三轻击观察时长（秒） | 自动强化蓄力时长（秒） | 最大帧时间（毫秒） | 命中／伤害 |
|---|---|---|---|---|---|
| 30 | 29.9919 | 2.100522 | 0.766960 | 33.8320 | 5 次／98 点 |
| 60 | 59.9788 | 2.050921 | 0.750106 | 17.5841 | 5 次／98 点 |
| 120 | 119.9338 | 2.025436 | 0.750623 | 8.6882 | 5 次／98 点 |

每组执行三轻击（40 点）、普通重击（22 点）和自动强化（36 点），检查继续按住不连发、结束后松开不补发。三轻击观察时间包含输入采样和逐帧动作起止；当前保留帧量化，未把该时间要求为完全一致。蓄力计时容差使用实际采样最大帧时间的两倍与 0.1 秒中的较大值。

| 请求 FPS | 步行实际 FPS／两秒等效位移 | 奔跑实际 FPS／两秒等效位移 |
|---|---|---|
| 30 | 30.0100／7.000000 米 | 29.9961／10.999999 米 |
| 60 | 59.9449／7.000000 米 | 59.9521／11.000000 米 |
| 120 | 119.9059／7.000000 米 | 119.9134／11.000001 米 |

六组测量段均无水平碰撞，步行与奔跑跨帧率等效位移差均小于 5%。同时检查独立程序中的中键锁定、左右切换、失焦回调、恢复点击、蓄力取消和恢复后新攻击。模拟焦点回调不等于真实操作系统窗口切换。

真实图像：[锁定场景](Evidence/BasicCombat-2D-Run-Final-2026-11-08/LockedView.png)、[强化突刺生效阶段](Evidence/BasicCombat-2D-Run-Final-2026-11-08/ChargedThrust.png)，均为 1920×1080。突刺图在所有计时样本完成后，通过正常鼠标输入旋转游戏相机再采集；已查看图片，武器和目标可见。未生成模拟画面充当证据。

首轮独立运行同样通过，但截图被玩家挡住，60 FPS 样本含截图读回／PNG 编码，最大帧时间为 94.3078 毫秒。最终版把截图移出计时并改用侧面视角，重新构建运行；首轮 JSON 和图片保留在 `Evidence/BasicCombat-2D-Run-2026-11-08/`。两次 60 FPS 样本条件不同，不能用来声称性能优化幅度。

### 复现与人工验收

1. 双击上方最终 EXE，不加验证参数即可正常试玩。WASD 移动、Left Ctrl 奔跑、中键锁定／解锁、锁定时鼠标左右切目标。靠近靶子，左键检查三段轻击，右键短按松开检查普通突刺，按住约 0.75 秒检查自动强化。
2. 自动强化后继续按住数秒，确认不连发；松开不补发，再次按下可攻击。攻击中换锁定目标，角色应保持出手方向，收招后再朝新目标转向。攻击结束后移动应恢复。
3. 尝试近身、边缘距离、贴墙攻击与轻重衔接，评价命中范围、后摇、镜头和手感。独立程序目前没有伤害数字 UI，数值可查自动运行 JSON，或在 Editor 的 DamageReceiver Inspector 查看。
4. 蓄力和攻击期间分别 Alt+Tab，返回后点击捕获；检查没有残留移动、延迟出招或捕获点击误攻击。Esc／Shift／Q／E 仍仅预留。关闭程序使用 Alt+F4。
5. 复测 Editor：Test Runner 的 PlayMode 页运行 PlayerLocomotionTests。重新构建：`UnityARPG > Build > Build Basic Combat Windows64`。产物生成于新的 UTC 时间戳目录，不覆盖旧 EXE。
6. 复测自动独立验证：对新 EXE 传入 `-batchmode -screen-fullscreen 0 -screen-width 1920 -screen-height 1080 -unityarpg-validate-combat -validationOutput "新的绝对目录" -logFile "新的日志绝对路径"`。每次使用新目录，重新读取退出码、JSON 的 passed 和 errors；不能沿用本次结论。

本次实现与工具验证完成。人工键鼠、真实窗口焦点、长时间 Profiler／性能、极贴墙观感、正式美术和完整战斗仍未验收／未实现；本机短时结果不代表所有场景保证 1080p 60 FPS。没有更新玩法参数、Package 或 ProjectSettings，也没有创建 Git 提交。2D 留档后停止，阶段 3 另行分段。

## 2026-11-08：阶段 3A 生命、死亡与战斗重置

### 环境与结果

Unity 6000.3.24f1，URP 17.3.0、Input System 1.20.0、Cinemachine 3.1.7、Test Framework 1.6.0，Windows 正常用户环境批处理。加载真实 CombatSandbox，使用模拟键鼠与可控游戏步长；这不是实体输入或实际 FPS 测量。

最终完整 Play Mode **73 项，73 通过、0 失败、0 跳过，Unity 退出码 0**。原 63 项全部回归通过，新增 10 项见下表。原始证据：[3A Play Mode XML](Evidence/Health-3A-PlayMode-2026-11-08.xml)，最终日志 `Logs/Health-3A-PlayMode-Final.log`，源结果 `Logs/Health-3A-PlayMode-Final.xml`。

首轮结果为 72/73，失败项 IndividualHealthResetClearsStatisticsFlashAndRestoresLivingTarget 的预期/实际颜色显示一致，但严格浮点相等失败。将该断言改为颜色向量距离小于 0.00001 后完整复测通过；没有为通过测试改写闪色实现。首轮日志/结果保留在 `Logs/Health-3A-PlayMode.*`，不把首轮记成全通过。

### 新增用例

| 用例 | 步骤与预期 | 实际结果 |
|---|---|---|
| DamageClampsHealthRejectsInvalidValuesAndKillsOnce | 拒绝零/负/NaN/无穷伤害；100 生命先受 30 再受 999；死亡后再次受伤 | 通过；生命 70→0，累计实际扣血 100、两次命中、死亡事件一次，后续拒绝 |
| FatalLightAttackRemovesCollisionAndLockWithoutRetargeting | 将已锁定靶子降到 10 血并增加第二碰撞体，以真实轻击命中；再攻击尸体位置 | 通过；一次致命命中，全部碰撞关闭、Visual 隐藏、安全解锁且不换目标，后续不计伤害 |
| IndividualHealthResetClearsStatisticsFlashAndRestoresLivingTarget | 受伤后个体重置，再杀死并恢复，然后重新锁定 | 复测通过；满血、清计数/闪色、恢复显示与碰撞及反馈，可重新锁定 |
| IndividualResetPreservesPreviouslyDisabledComponents | 预先禁用额外碰撞体、反馈与 Visual，死亡后个体恢复 | 通过；原禁用状态保留，原启用的根碰撞恢复 |
| DisabledHealthOrReceiverRejectsDamageWithoutChangingCounters | 分别禁用玩家接收者和生命组件并尝试伤害，再恢复 | 通过；禁用时无扣血/计数，恢复后正常受伤 |
| PlayerDeathCancelsChargeMovementAndLockUntilReset | 锁定且蓄力中注入致命伤害，继续输入奔跑和鼠标；个体恢复后重新轻击 | 通过；玩法输入清空、蓄力取消、停止移动/旋转并解锁，恢复不补发旧攻击，新轻击可用 |
| PlayerDeathDiscardsBufferedAttackAndCombo | 第一轻击收招缓存下一击时死亡，个体恢复并等待 | 通过；缓存和连段清空，不延迟出招，新轻击从第一段开始 |
| ResetKeyReloadsFullEncounterAndConsumesConcurrentAttack | 改变位置/镜头、杀死目标、伤害玩家，R 与左右攻击同帧输入 | 通过；旧场景卸载，位置/生命/计数/显示/镜头恢复，无携带攻击，可重新锁定 |
| ResetKeyWorksAfterPlayerDeathAndHoldingDoesNotReloadAgain | 玩家蓄力中死亡后 R，跨重载持续按住，再松开重新按下 | 通过；死亡后可重置，长按不重复重载，再按可再次重置 |
| ResetKeyIsIgnoredWhileUnfocusedAndBeforeClickRecapture | 失焦时按 R；回焦未点击时再按；捕获后再按 | 通过；前两次不重载，点击恢复后可正常重载 |

玩家死亡通过测试直接调用 DamageReceiver 注入伤害，未伪称已有敌人攻击；靶子致死用例走输入→攻击判定→扣血完整链路。个体恢复 API 用于诊断，正常 R 通过整个场景重载恢复，不在多个组件中写角色位置。

### 场景、资源与重复安装

HealthSetup 最终安装及磁盘重载检查通过，日志 `Logs/Health-3A-Setup-Final.log`，退出 0。此前前提检查阻止安装，原因是 Unity 在加载场景时自动为原有 DamageReceiver 补入 ActorHealth；工具调整为复用依赖并保留其参数后成功。初次失败与诊断日志分别为 `Logs/Health-3A-Setup.log`、`Logs/Health-3A-Setup-Diagnostic.log`。

再次运行安装器，输出已有配置只校验并退出 0，日志 `Logs/Health-3A-Setup-Repeat.log`。前后核对 Assets、Packages、ProjectSettings **201 个文件 SHA-256，零修改、零新增、零删除**。相对本段开始，变更限定于 5 个已有代码、CombatSandbox 和 PlayerControls；新增 5 个代码及 .meta。所有旧 .meta、攻击参数/动画、Player.prefab、Packages、ProjectSettings 保持不变；场景与新 .meta 由 Unity 生成。没有 Git 提交。

### Editor 人工验收（待反馈）

1. 用固定 Unity 版本打开 `Assets/_Game/Scenes/CombatSandbox.unity`，Play 后点击 Game 捕获。靠近靶子，按节奏轻击或重击；在 Inspector 的 ActorHealth 查看 Current，DamageReceiver 查看 HitCount/TotalDamage。
2. 每个靶子初始 100 血。一套三轻击加普通及强化重击共 98 点，仍剩 2；再命中应死亡。检查显示消失、不再挡路、不再能锁定，若它正被锁定则自动解锁，不自动切到另一靶子。
3. 按 R，检查玩家回到出生点、三个靶子恢复、生命与计数重置、相机恢复初始方向。继续按住 R 不应反复重载；松开再按可再次重置。攻击或蓄力期间也可重置，旧攻击不能带入新场景。
4. Alt+Tab 后按 R 不应重置；返回后先点击恢复捕获，该次点击不攻击，再按 R 应正常。真实 OS 焦点效果仍需此人工步骤，自动化仅模拟回调。
5. 可在非 Play 状态调整各 ActorHealth 的 Maximum，或 Input Actions 的 Control/ResetEncounter 绑定。安装工具已执行，无需为了调参重跑。R 重载会丢弃未保存的运行时场景修改。

本段没有新的 Windows 构建、独立运行、截图或性能结论；现有 2D EXE 不含生命/死亡/R 重置。没有自然玩家受伤来源、敌人 AI、受击硬直、无敌帧、闪避、血条或死亡动画。3A 留档停止，下一小段再接入敌人攻击与受击反馈。

## 2026-11-08：阶段 3B1 原地敌人攻击

### 环境、范围与结果

固定 Unity 6000.3.24f1、URP 17.3.0、Input System 1.20.0、Cinemachine 3.1.7、Test Framework 1.6.0。Windows 正常用户环境，批处理 Play Mode 加载真实 CombatSandbox，模拟输入设备与可控游戏步长。没有升级依赖或改 ProjectSettings。

完整回归首次执行 **81 项，81 通过、0 失败、0 跳过，Unity 退出码 0**。证据：[3B1 Play Mode XML](Evidence/Enemy-3B1-PlayMode-2026-11-08.xml)；源结果 `Logs/Enemy-3B1-PlayMode.xml`，日志 `Logs/Enemy-3B1-PlayMode.log`。未出现编译错误、空引用或缺失引用异常。

新增 8 项显式启用场景里的 EnemyAttackController，通过实际 Update/LateUpdate、碰撞查询和 DamageReceiver 扣血。既有 73 项在公共 SetUp 中停用敌人自主攻击，保留原静态靶子测试前提，原断言不修改/跳过；新增死亡/R 用例同时核对新加载场景的敌人默认启用。基础独立诊断也明确隔离敌人，普通运行不受影响；本段没有运行新的独立诊断。

### 新增用例

| 用例 | 步骤与预期 | 实际结果 |
|---|---|---|
| EnemyAttackHasVisiblePhasesSinglePlayerHitAndCooldown | 玩家近身并增加第二碰撞体，将另一靶子放入范围，观察武器/阶段和两轮攻击 | 通过；前摇无伤害且武器偏移，生效/后摇正常，单轮仅扣 10，其他目标和敌人不受伤，根不移动，武器复位且有独立间隔 |
| MovingOutOfEnemyStrikeAvoidsDamageAndAttackDoesNotTrack | 前摇开始后用 D 实际横向移动，检查出手方向及根位置 | 通过；攻击期间方向保持，玩家移出范围后零命中，远离不再攻击，敌人不追击 |
| WallBlocksEnemyActiveHitAndFurtherAttackStarts | 前摇中在两者之间放 CameraObstacle 实体墙，等待生效/后续间隔，再移除墙 | 通过；既有出手被挡且不再隔墙启动，移墙后可正常攻击一次 |
| KillingEnemyDuringWindupCancelsStrikeAndDisableRestoresWeapon | 敌人余 10 血前摇时用玩家真实轻击杀死；个体恢复后禁用正在前摇的敌人，再启用 | 通过；致命轻击取消敌人伤害并隐藏，禁用不补发且武器复原，重新启用可正常攻击 |
| EnemyFatalHitCancelsPlayerChargeAndResetRestoresBothActors | 玩家预置余 10 血，敌人前摇中开始蓄力，由实际敌人攻击致死，再按 R 并重新靠近 | 通过；致命扣血取消玩家蓄力及敌人攻击，尸体不继续计数，R 恢复双方/场景，默认敌人仍可再次扣血 |
| FocusLossDuringEnemyWindupOrActiveRequiresFreshFullWindup | 分别在敌人前摇/生效时模拟失焦，回焦但不点击，随后点击恢复 | 通过；攻击立即取消且不追加命中，未捕获时不攻击，恢复从间隔与全新前摇开始 |
| ResetDuringEnemyWindupDiscardsPendingHitAndRestoresScene | 敌人前摇中按 R，等待旧对象卸载及新场景稳定 | 通过；待生效伤害丢弃，玩家满血零命中、位置/镜头复原，敌人默认启用但远处不出招 |
| EnemyHitIsSingleAtThirtyAndOneTwentyAndAcrossLargeTimeStep | 分别用 1/30、1/120 和 1 秒 captureDeltaTime 运行一次敌人攻击 | 通过；每轮一击扣 10，1 秒步长跨过整个 Active 仍命中一次，无需观察到 Active 帧 |

上述 30/120/大步长是模拟游戏时间，不能写成真实 FPS 或性能数据。致命伤害用例提前通过统一接口把角色降至 10 血以缩短测试，最后一击仍走真实攻击判定；未用直接调用伤害接口代替被验证的攻击。武器提示只验证真实 Animator 位置变化和恢复，画面可读性仍待人工验收。

### 场景接入与资源保护

首次 `EnemyAttackSetup.InstallAndValidate` 编译、资源创建、场景保存及重载校验通过，退出 0，日志 `Logs/Enemy-3B1-Setup.log`。菜单为 `UnityARPG > Combat > Install Stationary Enemy Attack 3B1`；已接入，无需重复运行来调参数。

重复执行只校验、不保存，退出 0，日志 `Logs/Enemy-3B1-Setup-Repeat.log`。前后比较 Assets/Packages/ProjectSettings **218 个文件 SHA-256，零改动、零新增、零删除**。相对本段开始，原工程文件只改变 CombatSandbox、PlayerLocomotionTests.cs 公共 SetUp 和 FirstDeliveryValidation.cs 诊断隔离；新增四份源码、独立敌人参数、两份动画及控制器，由 Unity 生成对应 .meta 和 Enemy 目录 .meta。旧 .meta、原玩家攻击资源、输入、Player.prefab、Packages 和 ProjectSettings 均保持，未删除文件、未提交 Git。

### Editor 人工验收（待反馈）

1. 打开 CombatSandbox，Play 并点击 Game。中央目标有方块武器，左右仍为静态靶子。走近中央目标约 1–2 米站定，观察武器先后撤抬起、再前伸、再收回；它应在原地出招且有攻击间隔。
2. 在 Player 的 ActorHealth Inspector 查看 Current，或 DamageReceiver 看命中次数/实际伤害；每次完整命中扣 10，同一生效段不连续扣血。敌人伤害/时长/判定盒位于 `Assets/_Game/Data/Combat/EnemyAttack.asset`，侦测距离 2.2 米和间隔 0.8 秒位于中央目标的 EnemyAttackController。
3. 前摇时横移或后退离开范围，检查空挥且方向不追踪，远离后敌人不追击。在收招时尝试反击；当前非致命命中不会打断双方攻击，属于本段预期，受击硬直留到 3B2。
4. 打死中央敌人应停止其攻击、隐藏并退出锁定。也可站定承受攻击至玩家死亡，检查玩家不能继续移动或攻击；按 R 后双方满血、角色/镜头/计数复原。攻击/前摇期间按 R 也不应在新场景产生残留命中。
5. 敌人前摇时 Alt+Tab，回到窗口先点击恢复；敌人应重新等待间隔并从前摇开始，不能立即补发旧攻击。真实 OS 焦点与提示手感仍需人工确认，自动化仅模拟焦点回调。

本段实现与自动化完成，停在 3B1。没有新增 Windows 构建、图形截图或性能测量；旧 2D EXE 不含阶段 3。玩家受击闪色/硬直、追击寻路、击退、无敌帧、闪避、血条及正式美术均未实现；下一小段为 3B2。

## 2026-11-08：阶段 3B2 玩家受击与短硬直

### 环境与自动化结果

Unity 6000.3.24f1、URP 17.3.0、Input System 1.20.0、Cinemachine 3.1.7、Test Framework 1.6.0。Windows 正常用户环境，批处理 Play Mode 加载真实场景，模拟键鼠及游戏步长。完整首轮 **89 项，89 通过、0 失败、0 跳过，Unity 退出码 0**；既有 81 项没有削弱或跳过断言。

证据：[3B2 Play Mode XML](Evidence/PlayerHit-3B2-PlayMode-2026-11-08.xml)，与 `Logs/PlayerHit-3B2-PlayMode.xml` 内容核对一致；日志 `Logs/PlayerHit-3B2-PlayMode.log`。没有编译、空引用或缺失引用异常。新增 8 项如下：

| 用例 | 步骤与预期 | 实际结果 |
|---|---|---|
| EnemyHitInterruptsChargeFlashesPlayerAndKeepsLockAndEnemyActive | 锁定后近身蓄力，启用真实敌人等待命中，观察生命/硬直/颜色/锁定及松开输入 | 通过；扣 10、取消蓄力并硬直，保持锁定与敌人行动，实例闪色但共享材质不变；结束恢复原色，旧重击松开不补发，新轻击从首段开始 |
| HitStunStopsHorizontalMotionAndTurningButKeepsGravity | 空中移动时注入非致命命中，硬直中反向输入，随后继续等待 | 通过；水平惯性立即清零，水平位置与朝向保持，下落继续，到期后按当前输入恢复运动和转向 |
| HitClearsBufferedComboAndDiscardsInputsDuringStun | 收招缓存轻击时受伤，硬直中按住左右攻击，结束后松开再新按 | 通过；原缓存和连段清空，硬直输入不缓存、长按不延迟出招，松开不补发，新轻击从第一段开始 |
| RepeatedHitsRefreshStunWithoutAddingDurationsOrInvulnerability | 硬直接近结束时先尝试非法伤害，再接受第二次合法伤害 | 通过；非法伤害不刷新，第二击继续扣血并刷新至 0.3 秒、不累加，随后正常到期 |
| DeathDuringStunCannotRestoreDeadControlsAndIndividualResetClearsState | 硬直中致死，等待超过硬直时长，个体恢复后再次受击和重置 | 通过；死亡优先清硬直/颜色，到期不复活或恢复控制；个体重置清残留并可重新攻击 |
| FocusLossAndActorDisableClearStunFlashAndDoNotReplayAttack | 蓄力受伤后失焦，再恢复；再次受伤时禁用/启用玩家对象 | 通过；计时/闪色清除，恢复不重放旧攻击，新点击可正常出招 |
| ResetDuringStunRestoresLifeMotionAndDefaultEnemy | 受伤硬直中按 R，加载新场景并重新捕获、移动 | 通过；生命/位置/相机/计数恢复，硬直与闪色清空，敌人默认启用，移动正常 |
| HitStunDurationUsesGameTimeAtThirtySixtyAndOneTwentySteps | 1/30、1/60、1/120 秒模拟步长下从命中计时到硬直结束 | 通过；均在 0.3 秒阈值至一帧量化容差内结束；不等同于真实 FPS 测量 |

真实伤害来源联测使用敌人实际攻击链；其他边界测试直接调用统一 DamageReceiver，以稳定隔离重复命中、死亡和计时条件，不冒充实体键鼠或完整对战验收。

### 接入与资源保护

`PlayerHitSetup.InstallAndValidate` 首次编译、场景接入及重载验证成功，退出 0，日志 `Logs/PlayerHit-3B2-Setup.log`；重复执行只校验并退出 0，日志 `Logs/PlayerHit-3B2-Setup-Repeat.log`。重复前后 Assets/Packages/ProjectSettings **224 文件 SHA-256 全部一致**，无增删。

段前后仅改变 PlayerAttackController、PlayerMotor、TargetHitFeedback、EnemyAttackSetup（开放内部校验复用）及 CombatSandbox；新增 PlayerHitReaction、PlayerHitSetup、新测试 partial 和三个 .meta。旧 .meta、输入、玩家/敌人攻击参数及动画、材质、Player.prefab、Packages 和 ProjectSettings 保持。场景经 Editor API 保存，无 Git 提交。

### Editor 人工验收（待反馈）

1. Play CombatSandbox 并捕获控制，靠近中央敌人。被击中时玩家胶囊应短暂闪红、扣 10 血并短暂停住；在 Player 的 ActorHealth Inspector 可查看生命。锁定和镜头应继续正常，敌人不能因玩家非致命受伤而停止行动。
2. 分别在轻击、连段缓存和蓄力时承受攻击；受击应取消动作。硬直中按住攻击，结束后不应自动补发，松开再按可重新出招。移动输入在硬直结束后恢复；当前无击退和无敌帧。
3. 硬直中按 R 或切出窗口再返回，检查无残留闪色、卡住动作或延迟出招。死亡后等待不会自行恢复控制，R 可恢复。真实焦点切换仍需人工执行。
4. 硬直时长在 Player/PlayerHitReaction 的 Stun Duration 调整，闪色参数在 Player/TargetHitFeedback；默认 0.3 秒和 0.15 秒仅为初值。已执行安装菜单 `UnityARPG > Combat > Install Player Hit Reaction 3B2`，调参无需重跑。

实现及工具验证完成，停在 3B2，下一小段为 3B3 联合验证。尚未验证实体手感、长期性能或真实 FPS；没有新截图或 Windows 包，旧 EXE 仍为 2D。敌人硬直、闪避、击退、无敌帧、血条和追击仍未实现。

## 2026-11-08：阶段 3B3 攻击与受击联合验证

### 环境与总结果

Unity 6000.3.24f1，URP 17.3.0、Input System 1.20.0、Cinemachine 3.1.7、Test Framework 1.6.0，Windows 正常用户环境批处理 Play Mode，加载真实 CombatSandbox。使用模拟键鼠和游戏步长，没有实体输入、独立程序或实际 FPS 测量。

完整首轮 **97 项，97 通过、0 失败、0 跳过，Unity 退出码 0**；既有 89 项不修改断言。证据：[联合验证 XML](Evidence/CombatJoint-3B3-PlayMode-2026-11-08.xml)，源结果 `Logs/CombatJoint-3B3-PlayMode.xml`，日志 `Logs/CombatJoint-3B3-PlayMode.log`，未发现编译/空引用/缺失引用异常。新增 8 项如下：

| 用例 | 步骤与预期 | 实际结果 |
|---|---|---|
| JointSameFrameNonfatalStrikesBothLandThenPlayerIsInterrupted | 双方前摇中跨越各自生效起点，记录两个接收者的命中事件 | 通过；帧 9109 先敌人受伤再玩家受伤，各扣 10，玩家硬直且保留锁定，动作与缓存被取消 |
| JointSameFrameKillingEnemyPreventsItsPendingFatalStrike | 双方预置余 10 血，同帧跨入命中判定 | 通过；帧 8990 玩家先杀死敌人，敌人攻击取消，玩家仍剩 10 血，安全解锁；没有强制双方同时死亡 |
| JointSameFramePlayerDeathKeepsEarlierEnemyDamageAndStopsBothActors | 玩家余 10 血、敌人满血，同帧判定 | 通过；帧 9228 敌人先扣 10，随后玩家死亡，双方停止攻击，玩家不因计时结束恢复控制 |
| LiveEnemyCancelsLightNormalAndChargedWindupsBeforePlayerDamage | 沿用真实默认时长，分别使轻击、普通重击、满蓄强化处于前摇时遭敌人命中 | 通过；三类出招都被取消且不补判伤害，硬直/释放结束后新轻击从第一段开始并正常扣 10 |
| TwoLiveEnemyHitsAllowRecoveryCounterattackAndRetreat | 实际承受第一击，硬直恢复后反击，再承受第二击并持续后退奔跑 | 通过；玩家累计两击剩 80，反击对敌人扣 10，恢复后移出范围，不再追击或追加命中 |
| FocusRecaptureWithBothButtonsCannotResumeLiveEnemyOrPlayerAttack | 实际受击硬直中失焦，回焦不点击，再同时按左右键捕获并分次释放 | 通过；旧攻击/硬直清理，未捕获时不受新伤，双键捕获不误攻击；敌人从新前摇正常再次命中 |
| RepeatedResetDuringChargeAndStunRebindsLiveEncounter | 第一轮在蓄力中 R，第二轮在真实受击硬直中 R，两次同时夹带攻击输入 | 通过；旧敌人卸载，新场景只有一个敌人控制器，生命/位置/相机/计数恢复，无残留攻击；重新锁定与实际受击正常 |
| DestroyingEnemyDuringPlayerStunUnlocksAndResetRestoresCombat | 实际受击后销毁锁定敌人，等待硬直恢复并空挥，最后 R 重载 | 通过；解锁后硬直正常到期，无失效引用/追加伤害，普通突刺可结束，重载恢复敌人 |

同帧用例用一次 0.7 秒 captureDeltaTime 使双方跨过生效起点，随后恢复 1/60；断言实际命中帧相同及事件先后，不通过反射改动作阶段、不修改攻击配置。死亡前预置血量仅用于准备，致命一击仍来自真实攻击。上述帧号仅属于本次运行；大步长不是真实低帧率性能结论。其余用例按 1/60 模拟步长运行，交错时机以当前默认参数安排，未来调参后需核对相应测试前提。

### 变更与验证边界

没有发现需要修改玩法代码的问题。工程仅新增 CombatJoint 测试 partial 及 Unity 生成的 .meta。对比段前 SHA-256，Assets/Packages/ProjectSettings **224 个旧文件全部一致**，当前 226 个文件，无删除；场景、配置、输入、全部运行时/编辑器源码、旧 .meta、玩家/敌人参数和动画均未改变。没有新安装任务，不为验证重复执行安装器，也没有 Git 提交。

### Editor 人工联合验收（待反馈）

1. 开启 CombatSandbox，靠近中央敌人，在其前摇临近结束时分别尝试轻击、右键短按和满蓄出招。检查玩家被击中后动作取消、没有延迟伤害，恢复后的新攻击可以生效；实际胜负取决于本次出手时序。
2. 承受一击后等待硬直结束，尝试在敌人后摇期间反击，再后退离开范围。检查受击提示、恢复时长及敌人间隔是否清晰；当前敌人不追击，非致命受伤不硬直。
3. 在双方交战或玩家硬直中切出窗口，返回后点击捕获；连续两次按 R 重置并重新接近敌人，检查没有残留动作、镜头错位、无法锁定或重复伤害。实体窗口焦点不能由模拟回调结论代替。

本段实现与工具验证完成，停在 3B3；3B 的人工手感仍待反馈。没有新 Windows 包、图形截图或性能数据，现有 2D EXE 不含阶段 3。后续进入闪避分段，位移/取消窗口/无敌规则另行细化，尚未实现；血条、追击、击退和正式美术也仍缺失。

## 2026-11-09：阶段 3C1 地面方向闪避

### 环境、首轮问题与复测

Unity 6000.3.24f1，URP 17.3.0、Input System 1.20.0、Cinemachine 3.1.7、Test Framework 1.6.0；Windows 正常用户环境批处理 Play Mode，加载真实 CombatSandbox，使用模拟键鼠、CharacterController 与既有相机/战斗组件。沿用原测试隔离方式，普通用例停用中央敌人，实际受击用例显式启用。

首轮 **108 项：107 通过、1 失败、0 跳过，退出码 2**。`DodgeRejectsAirAttackChargeAndStunButWinsLegalSimultaneousAttack` 在传送到空中后立即按 Shift，CharacterController.isGrounded 仍保留上次 Move 的接地快照，导致空中前提不成立。修正测试准备：传送后先运行两帧并断言未接地，再发送按键；未修改运行时逻辑来迎合测试。首轮原结果和日志为 `Logs/Dodge-3C1-PlayMode.xml`、`Logs/Dodge-3C1-PlayMode.log`，保留未覆盖。

完整复测 **108 项全部通过、0 失败、0 跳过，Unity 退出码 0**；未发现编译、空引用或缺失引用异常。最终证据：[闪避 Play Mode XML](Evidence/Dodge-3C1-PlayMode-2026-11-09.xml)，源结果 `Logs/Dodge-3C1-PlayMode-Retest.xml`，日志 `Logs/Dodge-3C1-PlayMode-Retest.log`。原 97 项回归继续执行；两个“预留键”用例移除已启用的 Shift 输入组合，保留原 Dodge 绑定断言，其余原断言未削弱。

### 新增 11 项及结果

| 用例 | 步骤与预期 | 复测实际结果 |
|---|---|---|
| DodgeWithoutDirectionBackstepsAndPreservesFacingThroughRecovery | 改变角色面向后只按 Shift，检查后撤、恢复期与重新移动 | 通过；按角色后方位移 3 米、面向不变；恢复期无水平位移，贴地且结束后可走动 |
| DodgeUsesSameFrameCameraDirectionAndCommitsNormalizedDiagonal | 同帧旋转镜头 90 度并按斜方向+奔跑+闪避，中途改镜头和方向 | 通过；采用本帧相机基准，归一化方向不受斜向/奔跑加速，途中不改轨迹，总距离 3 米 |
| LockedLateralDodgeAndBackstepKeepTargetFacing | 锁定中央目标，侧闪结束后个体重置冷却，再无方向后撤 | 通过；保持原目标和面向，侧闪与后撤各 3 米 |
| DodgeRejectsAirAttackChargeAndStunButWinsLegalSimultaneousAttack | 空中、攻击、蓄力、硬直中按 Shift；地面空闲同帧按 Shift/双攻击，持有再松开 | 通过；非法闪避丢弃；合法同帧闪避优先，闪避中攻击不缓存，保持/释放不补发 |
| DodgeHoldDoesNotRepeatAndCooldownPressIsDiscarded | 长按超过冷却，重新按下再次发动，再在冷却中按住至到期 | 通过；长按只一次，冷却按下不延迟发动，释放后新按可用 |
| DodgeStopsAtWallAndTargetWithoutSinking | 分别向东墙和中央目标闪避 | 通过；墙前 x 在 9.5–9.75、目标前 z 在 4.1–4.5 米，不穿透或下沉 |
| LiveEnemyHitDamagesAndInterruptsDodgeWithoutInvulnerability | 真实敌人前摇末向其闪避，等待实际攻击判定命中 | 通过；玩家从 100 扣到 90，闪避立即取消且本帧位移清零，进入硬直，无残留移动 |
| FocusLossAndComponentDisableCancelDodgeWithoutHeldKeyReplay | 闪避中失焦、保持 Shift 重新捕获，再次发动后禁用/启用闪避组件 | 通过；取消后不继续位移，捕获不误攻击，保持旧按键不重放闪避 |
| DeathAndEncounterResetClearDodgeAndCooldown | 闪避中注入致命伤害，个体恢复后再次发动，再按 R 重载 | 通过；死亡停止位移；个体恢复清冷却；R 恢复生命/场景/动作与零冷却 |
| DodgeDistanceMatchesThirtySixtyOneTwentyAndLargeTimeSteps | 分别设置 1/30、1/60、1/120 与 1 秒 captureDeltaTime，从空旷位置后撤 | 通过；四组实际水平距离均为 3.000000 米，仍贴地；不是实际 FPS 测量 |
| DodgeDoesNotResetOrExtendNaturalComboContinuation | 第一轻击结束后立即闪避，检查发动和结束后的连段上下文 | 通过；发动不立即清掉尚有效的连段，但 0.35 秒自然期限继续消耗，0.45 秒完整闪避后下一轻击从首段开始 |

以上位移通过实际 Input System → Dodge → Motor → CharacterController 执行；受击联测使用实际敌人攻击链路。死亡和个体恢复用例直接调用统一生命/伤害接口准备边界条件，不冒充实体键鼠操作。模拟步长误差断言为 0.02 米；本段未测真实 FPS、独立 Player、图形表现或长期性能。

### 场景接入与资源保护

`PlayerDodgeSetup.InstallAndValidate` 首次接入和场景重载通过、退出 0，日志 `Logs/Dodge-3C1-Setup.log`。重复执行只校验已有组件，退出 0，日志 `Logs/Dodge-3C1-Setup-Repeat.log`；重复前后 Assets/Packages/ProjectSettings **232 文件 SHA-256 全部一致**，无增删。

与段前相比，仅修改 PlayerAttackController、PlayerMotor、PlayerHitSetup 的内部校验可见性、两个旧预留键测试及 CombatSandbox；新增 PlayerDodgeController、PlayerDodgeSetup、Dodge 测试 partial 与三份 Unity 生成的 .meta。场景经 Editor API 保存，原 .meta、Input Actions、玩家/敌人攻击配置和动画、材质、Player.prefab、Packages、ProjectSettings 保持。没有 Git 提交或新 Windows 构建。

### Editor 人工验收（待反馈）

1. 打开 `Assets/_Game/Scenes/CombatSandbox.unity`，Play 后点击 Game 捕获。在空旷处用 WASD+Left Shift 尝试各方向；不按 WASD 只按 Shift，应沿角色朝向后撤并保留面向。锁定中央目标后侧闪与后撤，应继续面向该目标。
2. 向围墙和静止目标闪避，应受碰撞阻挡、不穿墙或下沉。持续按住 Shift 不应连续发动；攻击、蓄力、硬直或冷却中按 Shift 不应缓存到结束后补发。冷却结束后松开重按可发动。
3. 靠近中央敌人，在其出手前尝试闪开判定范围；仍在判定范围时会正常扣血并打断闪避，当前没有无敌帧。闪避中切出窗口、返回点击或按 R，检查无残留位移和攻击；真实窗口焦点需人工验证。
4. 数值在场景 Player/PlayerDodgeController 调整，默认 Distance=3、Move Duration=0.3、Recovery Duration=0.15、Cooldown=0.35；无需重跑已执行的安装菜单。记录位移距离、恢复和冷却是否合适，目前只是胶囊滑移，没有翻滚动画。

本段实现、自动化和留档完成，停在 3C1。下一小段再接无敌窗口，攻击取消及续势后续统一设计。尚未人工验收、未生成新截图或 Windows 包，旧 2D EXE 不含阶段 3；不将已有 2D 性能数字用于本段。

## 2026-11-09：阶段 3C2 闪避无敌窗口

### 环境与总结果

Unity 6000.3.24f1，URP 17.3.0、Input System 1.20.0、Cinemachine 3.1.7、Test Framework 1.6.0；Windows 正常用户环境批处理 Play Mode，加载实际 CombatSandbox，使用模拟键鼠和游戏步长。首轮 **116 项，116 通过、0 失败、0 跳过，Unity 退出码 0**，未发现编译、空引用或缺失引用异常。

证据：[无敌窗口 Play Mode XML](Evidence/DodgeInvulnerability-3C2-PlayMode-2026-11-09.xml)，源结果 `Logs/DodgeInvulnerability-3C2-PlayMode.xml`，日志 `Logs/DodgeInvulnerability-3C2-PlayMode.log`。新增 8 项；原 108 项继续执行，其中 3C1 的真实敌人受击用例更名为 `LiveEnemyHitAfterInvulnerabilityDamagesAndInterruptsDodge` 并提前发动闪避，使命中落在窗口外，扣血/硬直/中断断言保留。该调整对应新增玩法，而非跳过失败用例。

### 新增用例

| 用例 | 步骤与预期 | 实际结果 |
|---|---|---|
| InvulnerabilityIncludesStartExcludesEndAndNeverCoversRecovery | 临时设置实例窗口为 [4/64,16/64)，按 1/64 秒步长在第 3、4、15、16、21 帧注入统一伤害 | 通过；起点和窗口末端之前拒绝伤害，起点前、恰好终点、恢复阶段扣血并硬直；计数和事件一致 |
| ProtectedDamageHasNoHealthCounterFlashStunOrDeathSideEffects | 窗口内连续尝试普通、致命及非法伤害，同时对独立靶子扣血 | 通过；玩家生命 100、命中/累计伤害/事件均为零，不闪红或硬直，碰撞仍启用；靶子正常扣 10 |
| LiveEnemyActiveWindowCanBeFullyDodgedThenNextAttackHits | 真实敌人前摇末向其闪避并受碰撞阻挡，留在攻击范围，窗口覆盖整段生效；继续等待下一击 | 通过；第一击零伤害、零硬直，下一击正常扣 10，未把拒绝伤害延迟结算 |
| LiveEnemyRetriesRejectedHitAfterWindowAndAppliesDamageOnlyOnce | 较早发动闪避，敌人开始生效时仍免伤，但其生效段延续到窗口结束 | 通过；先零伤害，结束免伤后同一攻击扣 10 一次并打断闪避，持续重叠不重复扣血 |
| FocusAndDisabledDodgeOrMotorImmediatelyRemoveProtection | 窗口内分别失焦、禁用 Dodge、禁用 Motor，随后尝试合法伤害及致命伤害 | 通过；无需等待下一帧就解除保护；恢复不残留，伤害恢复生效，死亡清除闪避 |
| IndividualAndSceneResetRemoveProtectionAndRebindNextDodge | 无敌期间个体恢复、再次发动后 R 重载，重新捕获并发动 | 通过；重置清窗口与冷却，新场景恢复正常；新的 DamageReceiver 正确关联新 Dodge，致命伤害被窗口拒绝 |
| InvulnerabilityTimingAndDamageGateMatchThirtySixtyAndOneTwentySteps | 1/30、1/60、1/120 秒步长下观察首次免伤、逐帧尝试扣血，再在窗口外命中 | 通过；窗口内逐帧拒绝，窗口外正常扣 10；观察时间在配置边界至一个更新步长内，数据见下表 |
| LargeFrameCrossingBothWindowsUsesDamageTimeWithoutLingeringProtection | 正处于无敌时用 0.3 秒大步长同时跨过敌人生效点和免伤终点，玩家仍在判定范围 | 通过；按结算时进度扣 10 一次，闪避中断，无整帧免伤或残留保护 |

准确边界用例使用可精确表示的二进制步长和**临时运行时实例参数**，未改场景资产默认 0.05/0.25。真实敌人用例经实际输入、位移、碰撞和敌人 LateUpdate 命中链路；其余边界用例直接调用 DamageReceiver 隔离状态与事件，不冒充实体键鼠操作。敌人仍按既定隔离策略只在相应用例中启用。

| captureDeltaTime | 首次观察到免伤的闪避进度 | 首次恢复受伤的闪避进度 |
|---|---|---|
| 1/30 秒 | 0.066667 秒 | 0.266667 秒 |
| 1/60 秒 | 0.050000 秒 | 0.250000 秒 |
| 1/120 秒 | 0.050000 秒 | 0.250000 秒 |

以上为模拟游戏更新步长，不是实际 FPS 测量。默认窗口 [0.05,0.25) 在每帧结算时采样；起止观察存在帧量化，大帧不回溯连续时间接触。未验证独立 Player、实体键鼠、真实窗口焦点、图形表现或长期性能。

### 场景接入与保护

`PlayerDodgeSetup.InstallInvulnerabilityAndValidate` 首次运行通过，退出 0，日志 `Logs/DodgeInvulnerability-3C2-Setup.log`；新字段通过 Editor API 保存至场景并重载验证。重复运行保留已有数值，退出 0，日志 `Logs/DodgeInvulnerability-3C2-Setup-Repeat.log`，前后 Assets/Packages/ProjectSettings **234 文件 SHA-256 全部一致**，无增删。该入口会保存场景，不宣称只读。

段前后仅修改 DamageReceiver、PlayerDodgeController、PlayerDodgeSetup、PlayerLocomotionTests.Dodge 及 CombatSandbox；新增 Invulnerability 测试 partial 和 Unity 生成的 .meta。其他运行时代码、旧 .meta、输入绑定、玩家/敌人攻击资源、动画、材质、Player.prefab、Packages、ProjectSettings 保持。没有 Git 提交、新截图或 Windows 构建。

### Editor 人工验收（待反馈）

1. 打开 CombatSandbox 并 Play，点击 Game 捕获控制。靠近中央敌人观察前摇，在出手前适时按 Shift，检查窗口内不扣血、不闪红或硬直；生命与命中计数在 Player 的 ActorHealth、DamageReceiver Inspector 查看。无方向后撤和有方向闪避规则保持。
2. 尝试过早或过晚闪避，仍在判定范围时应正常受击；若敌人攻击持续到免伤结束，也可能被同一击命中一次。窗口内仍会被墙和角色阻挡，不能穿透。记录默认窗口与敌人前摇是否容易理解和操作。
3. 闪避中切出窗口、重新点击捕获或按 R，检查无残留免伤、卡住动作或延迟攻击。当前无攻击取消窗口，攻击和蓄力期间仍不能用 Shift 取消；受击硬直本身不提供无敌。
4. 在场景 Player/PlayerDodgeController 调整 Invulnerability Start/End，默认 0.05/0.25 秒，范围限定在 Move Duration 内；起点包含、终点不包含，两值相等为空窗口。安装已完成，正常调参无需重跑工具。

3C2 实现、自动化和留档完成，停在此段等待人工验收。下一小段为 3C3 攻防联合验证；阶段 3 构建另行安排，旧 Windows EXE 仍为 2D。攻击取消、续势、正式闪避动画和其他后续玩法未提前实现。

## 2026-11-10：阶段 3C3 攻防联合验证

### 环境与总结果

Unity 6000.3.24f1，URP 17.3.0、Input System 1.20.0、Cinemachine 3.1.7、Test Framework 1.6.0；Windows 正常用户环境批处理 Play Mode，加载实际 CombatSandbox，通过模拟输入执行现有玩法。首轮 **122 项，122 通过、0 失败、0 跳过，Unity 退出码 0**。日志未见编译、空引用或缺失引用异常。

证据：[攻防联合 Play Mode XML](Evidence/DefenseJoint-3C3-PlayMode-2026-11-10.xml)，源结果 `Logs/DefenseJoint-3C3-PlayMode.xml`，日志 `Logs/DefenseJoint-3C3-PlayMode.log`。原 116 项及断言保持，新增六组连续操作如下。

| 用例 | 步骤与预期 | 实际结果 |
|---|---|---|
| LockedDodgeCounterattackAndRetreatWorkAtThreeTimeSteps | 三种模拟步长下锁定中央敌人，前摇末向前闪避，结束后轻击反击，再无方向后撤并等待 | 通过；均免伤首击，反击只扣敌人 10，后撤 3 米脱离范围且保持锁定/面向，随后不再受击 |
| SwitchingAndDestroyingLockTargetDuringDodgePreservesCommittedMotion | 侧闪中拨鼠标切到右目标，销毁当前目标，解锁后继续旋转镜头，最后 R | 通过；切换/销毁不改变闪避已选方向，总位移 3 米；安全解锁，自由镜头按输入旋转 12 度，R 恢复所有目标和动作 |
| LiveHitDuringDodgeDiscardsHeldRetryThenFreshBackstepEscapes | 较早闪避，实际敌人命中窗口外收尾，硬直中按住 Shift 直到冷却结束，再释放重按 | 通过；扣 10 并打断，长按不补发或残留位移；新按下后撤 3 米脱离，生命保持 90，锁定不丢失 |
| FocusLossDuringLiveProtectedDodgeConsumesMixedRecaptureInputs | 交战免伤期混入 Shift/左右攻击并失焦，回焦等待，再双按钮点击捕获；之后承受新攻击并反击 | 通过；双方旧动作、免伤和锁定清理，未捕获时不受伤；捕获不误发攻击/闪避，敌人从新攻击正常扣 10，恢复后新轻击也正常扣敌人 10 |
| RepeatedResetDuringLiveDodgeProtectionAndRecoveryClearsMixedRequests | 分别在真实交战的免伤期、恢复期混入左右攻击并按 R，连续两次恢复捕获，最后接近敌人 | 通过；旧玩家/敌人卸载，状态和冷却清空，新实例只有一个 Dodge，生命/位置/镜头/计数恢复，无补发动作，新敌人可正常命中 |
| FatalLiveHitAfterProtectionEndsStopsEncounterUntilReset | 预置玩家剩 10 血，较早闪避先挡住敌人生效起点，窗口结束后遭真实致命命中，再保持移动/闪避输入并 R | 通过；免伤内保留 10 血，结束后死亡；双方停止动作，玩家输入/碰撞/移动关闭，无残留无敌或自动复活，R 正常恢复 |

联合流程使用真实的玩家攻击、敌人判定和 CharacterController 位移，不用直接调用伤害代替待验证攻击。致命用例仅在准备阶段用统一伤害入口将玩家降至 10 血，等待硬直消失后启用敌人；最终致命一击来自敌人。其他用例沿用既有参数，通过当前前摇/无敌时长安排输入，不修改攻击资产、动画或时序配置。

### 模拟步长结果

| captureDeltaTime | 完成反击撤离后玩家生命 | 敌人受击次数/实际扣血 | 无输入后撤距离 |
|---|---|---|---|
| 1/30 秒 | 100 | 1 次 / 10 点 | 3.000000 米 |
| 1/60 秒 | 100 | 1 次 / 10 点 | 3.000000 米 |
| 1/120 秒 | 100 | 1 次 / 10 点 | 3.000000 米 |

这里比较的是一次完整操作流程在不同游戏步长下的生命、伤害与位移，未测实际 FPS、输入设备延迟或图形性能；其他五组用例按 1/60 秒模拟步长执行。实际窗口焦点由测试回调模拟，不能代替操作系统切换验收。

### 范围与资源保护

本次未发现需要修改玩法的问题。对比段前 SHA-256，Assets/Packages/ProjectSettings **234 个旧文件全部一致**，仅新增 `PlayerLocomotionTests.DefenseJoint.cs` 及 Unity 生成的 `.meta`，当前 236 文件，无删除。原 116 项测试源码、运行时/编辑器代码、场景、Input Actions、玩家/敌人配置、动画、材质、Player.prefab、旧 .meta、Packages、ProjectSettings 均未改变。没有安装任务，不重复执行安装器，也没有 Git 提交。

### Editor 人工联合验收（待反馈）

1. Play CombatSandbox 并捕获控制，锁定中央敌人后接近。在其前摇末尝试闪避，完整收招后轻击反击，再不按 WASD 只按 Shift 后撤；检查敌人提示、免伤时机、反击恢复和后撤手感，生命/命中计数在 Inspector 查看。过早或过晚闪避仍可能受击。
2. 侧向闪避过程中左右拨动鼠标切换锁定目标，检查闪避方向不突然改变，角色仍朝当前目标。尝试手动解锁或在 Play 模式下禁用当前目标，检查自由镜头恢复与 R 重载。
3. 在交战闪避时切出窗口，返回后点击捕获；在无敌期和恢复期分别按 R。检查旧动作和免伤消失、捕获不误攻击、重置后生命/位置/镜头/目标恢复，重新靠近敌人可继续交战。
4. 被敌人打断闪避后持续按住 Shift，硬直及冷却结束不应自动闪避；松开再按可发动。死亡后不应因计时结束自行恢复，R 才恢复场景。当前无攻击取消窗口、续势或正式翻滚动画。

3C3 自动化与留档完成，停在此段等待人工验收。本轮没有新 Windows 包、截图或真实性能数据；旧 EXE 仍为 2D。下一小段先进行阶段 3 Windows 构建，独立程序实际运行另行验收，不把 Editor 测试通过当成构建或实体键鼠验收完成。

## 2026-11-10：阶段 3D1 Windows 构建与产物核对

### 环境、步骤与预期

Windows，本机 Unity 6000.3.24f1，URP 17.3.0、Input System 1.20.0、Cinemachine 3.1.7、Test Framework 1.6.0；Mono、StandaloneWindows64、Development Build，唯一打包场景 CombatSandbox。按小段安排，本段只构建并检查产物，不启动程序。

1. 检查工程状态、固定 Unity/后端/Windows64 支持和输出目录，保留用户文件及旧构建。
2. 批处理执行 `UnityARPG.Editor.FirstDeliveryBuild.BuildCombatLoopWindows`，从磁盘打开场景，复用 PlayerDodgeSetup → PlayerHitSetup → EnemyAttackSetup → HealthSetup → ChargedHeavySetup 校验；预期引用与参数有效，且不执行安装或重写配置。
3. BuildPipeline 输出新的 UTC 时间戳目录，保存 CombatLoop-3D1 报告；预期 Succeeded、无编译或构建错误。
4. 检查 EXE、引擎/Mono 运行库、场景数据和运行时程序集存在且非空，核对三个原生 PE 文件为 AMD64，并比较工程文件哈希。实际键鼠和图形启动不属于本段结论。

### 实际构建结果

**成功，Unity 退出码 0，0 错误、1 警告。** 构建前五段校验全部 PASS。新入口：[阶段 3 UnityARPG.exe](../Builds/Windows/UnityARPG-20261109-183649-733/UnityARPG.exe)，证据：[原始构建报告副本](Evidence/CombatLoop-3D1-Build-2026-11-10.json)。源报告 `Logs/CombatLoop-3D1-BuildResult.json`，完整日志 `Logs/CombatLoop-3D1-Build.log`。

| 指标 | 实际值 |
|---|---|
| milestone / validationScope | CombatLoop-3D1 / CombatLoop |
| 构建 GUID | 3edf714e057b4fb09953f79a65f8e6a4 |
| 平台 / 后端 | StandaloneWindows64 / Mono |
| Development | true |
| 报告大小 | 171488879 字节，约 163.54 MiB；不是压缩包大小 |
| BuildReport 构建耗时 | 16.4145582 秒；不代表整次任务或完整 Editor 启动耗时 |
| 报告 UTC | 2026-11-09T18:37:06.4332749Z，北京时间 2026-11-10 02:37:06 |
| 错误 / 警告 | 0 / 1 |
| 新程序启动 | 未执行 |

唯一警告来自 `Unity.Services.Core.Editor.ProjectUnlinkBuildWarning`：未关联 Unity 云项目 ID，使用 Dashboard 服务前需关联。构建本身成功；本轮未请求云服务，也未修改项目 ID、账户关联、依赖或设置去清除此提示。

### 静态产物检查

以下文件均在新输出目录内实际存在且非空，读取文件而未启动程序：

| 相对输出目录的文件 | 字节数 | 格式检查 |
|---|---|---|
| UnityARPG.exe | 667136 | MZ / PE 签名有效，Machine=0x8664（AMD64） |
| UnityPlayer.dll | 84391344 | MZ / PE 签名有效，Machine=0x8664 |
| UnityARPG_Data/globalgamemanagers | 241460 | 数据文件存在 |
| UnityARPG_Data/level0 | 17372 | 场景数据存在 |
| UnityARPG_Data/Managed/UnityARPG.Runtime.dll | 63488 | 托管运行时程序集存在 |
| MonoBleedingEdge/EmbedRuntime/mono-2.0-bdwgc.dll | 7828904 | MZ / PE 签名有效，Machine=0x8664 |

EXE SHA-256：`30d4b41a85303abf83c686f06b75ab1681471c79b9dc7fe530ead09099fdf63d`。UnityARPG.Runtime.dll SHA-256：`1dcc8cd9f7b8e87bd78fae8084aab0ef3bb371aea5b8be6b3eaa05e8ecbb88aa`。两者结合构建 GUID/目录用于下一段确认版本，不以 EXE 引擎启动器哈希单独区分所有玩法版本。这只是关键文件检查，不等于依赖加载、渲染或交互已经成功。

### 资源保护与验证边界

构建前后 Assets/Packages/ProjectSettings 共 236 文件，仅修改 FirstDeliveryBuild.cs 和 PlayerDodgeSetup.cs；其余 234 文件 SHA-256 一致，无增删。所有运行时和测试源码、场景、输入、攻击与闪避参数、动画、材质、Prefab、.meta、Packages、ProjectSettings 保持。新产物写入独立目录，旧 2D 与首期构建保留，无 Git 提交或外部发布。

两份编辑器改动已通过实际编译、配置校验和构建。由于运行时/测试/资产未改，本段未重新执行 122 项 Play Mode；该数字仍来自上方 3C3 首轮记录，不作为本段新测试成绩。没有新运行截图、真实 FPS、输入延迟、实体键鼠或操作系统焦点切换结论。

### 交付与下一段

构建入口为 `UnityARPG > Build > Build Combat Loop Windows64`。新包无需测试参数即可尝试普通启动；分发或移机须复制整个 `UnityARPG-20261109-183649-733` 目录，不能只复制 EXE。当前没有退出菜单，可用 Alt+F4 退出；这些是操作步骤，本段没有实际执行。

3D1 构建与留档完成并停止。3D2 再启动新版本，验收实际攻击/敌人/受击/闪避/无敌/死亡/R/焦点链路，记录真实运行证据和限制。旧基础诊断默认停用敌人，不能直接把该入口通过视作完整阶段 3 验收；届时需补足阶段 3 验证路径。若下一段因验证工具改动而重新构建，必须单独记录新 GUID、产物和运行结果，不沿用本报告冒充新构建。

## 2026-11-10：阶段 3D2 独立程序运行验证

### 修改与 Editor 回归

在开发版诊断器增加 `-unityarpg-validate-encounter` 和 Encounter partial。基础移动/攻击测量先隔离敌人，对战段再通过 R 重载原场景，恢复默认敌人并走真实输入/动作/碰撞/伤害路径。仅诊断对象跨场景保留并重新绑定玩家；普通启动无诊断对象。采样使用真实时间，截图另行采集，单项等待 5 秒、完整流程上限 300 秒，失败不会记为通过。

完整 Play Mode 首轮 **122/122 通过，0 失败、0 跳过，Unity 退出 0**；[回归 XML](Evidence/CombatLoop-3D2-PlayMode-2026-11-10.xml)，源结果和日志 `Logs/CombatLoop-3D2-PlayMode.xml`、`.log`。本段没有新增或修改测试用例，新增诊断随后由实际 Player 验证。

### 新构建与身份核对

新增诊断需要重新构建，使用 `UnityARPG.Editor.FirstDeliveryBuild.BuildCombatLoopValidationWindows`，保留 3D1 版本。新入口：[UnityARPG.exe](../Builds/Windows/UnityARPG-20261109-203808-871/UnityARPG.exe)，[构建报告](Evidence/CombatLoop-3D2-Build-2026-11-10.json)，日志 `Logs/CombatLoop-3D2-Build.log`。

| 指标 | 本次结果 |
|---|---|
| Unity / 平台 / 后端 | 6000.3.24f1 / StandaloneWindows64 / Mono，Development |
| Build GUID | ac29f171514b4adc991ab8fadfd77f3e，与实际 PlayerRun 相同 |
| 构建结果 | Succeeded，退出 0，0 错误、1 条未绑定 Unity 云项目 ID 的警告 |
| 报告大小 / 构建阶段耗时 | 171500791 字节 / 15.7002708 秒 |
| UnityARPG.Runtime.dll SHA-256 | `22ae50bb70b2b067f73c87c235ac40935545ba0878143efb5cd7b3e4f06055d0` |
| globalgamemanagers SHA-256 | `2f1a64cfe09146b39ed3027fed15cd25222be21f5ad0f7fd8782b77ee1e96ef0` |
| EXE SHA-256 | `30d4b41a85303abf83c686f06b75ab1681471c79b9dc7fe530ead09099fdf63d`；启动器与旧版相同，不单独用它标识玩法版本 |
| 测试程序集 | Managed 目录中没有 UnityARPG 测试程序集 |

### 实际图形运行

使用新 EXE，以 `-batchmode -force-d3d11 -screen-width 1920 -screen-height 1080 -screen-fullscreen 0 -unityarpg-validate-encounter -validationOutput <新证据目录>` 启动，未使用 `-nographics`。运行实例临时关闭 VSync、允许后台模拟输入，Time.captureDeltaTime=0；不写回项目设置。CPU i7-12650H、GPU RTX 4060 Laptop GPU，SystemInfo 报告系统内存 16088 MB、显存 7956 MB，PC 质量档。

**Player 退出码 0**，JSON `passed=true`、`combatRequested/combatValidated=true`、`encounterRequested/encounterValidated=true`、`errors=[]`。共 **184 条流程与断言检查、6 次实际 R 重载**；184 不是独立测试用例数量。[原始 PlayerRun.json](Evidence/CombatLoop-3D2-Run-2026-11-10/PlayerRun.json)，日志 `Logs/CombatLoop-3D2-Player.log`。本次结果仅对应上述新 GUID，不声称旧 3D1 包已运行。

| 请求 FPS | 攻防实际平均 FPS | 采样帧数 / 实时秒数 | 最大帧时间（毫秒） | 攻防结果 |
|---|---|---|---|---|
| 30 | 29.9909 | 93 / 3.1009411 | 33.8968 | 玩家 100 血、0 受击；敌人受击 1 次扣 10；后撤 3 米 |
| 60 | 59.9510 | 180 / 3.0024500 | 16.9969 | 同上 |
| 120 | 119.7430 | 364 / 3.0398424 | 8.7185 | 同上 |

每组在锁定状态下向敌人闪避，被其碰撞体挡在判定范围内，核对生效时免伤和完整收招后仍满血；随后轻击反击，再无方向后撤离开范围。采样期间敌人默认启用、没有改伤害或窗口参数，保持锁定。最大帧时间仅属于对应短样本，不是全程最差值。

| 请求 FPS | 基础攻击实际平均 FPS | 三轻击观察时长（秒） | 蓄满自动出招（秒） | 命中 / 实际伤害 |
|---|---|---|---|---|
| 30 | 29.9832 | 2.1005301 | 0.7671018 | 5 次 / 98 点 |
| 60 | 59.9760 | 2.0502160 | 0.7500818 | 5 次 / 98 点 |
| 120 | 119.7537 | 2.0296023 | 0.7523097 | 5 次 / 98 点 |

基础攻击采样先隔离敌人以测量三轻击、普通突刺、自动强化及持有/释放语义，随后重载恢复敌人；不把这部分单独当作对战证明。基础移动六组实际平均约 29.9849–119.8740 FPS，两秒等效步行约 7 米、奔跑约 11 米，测量段无水平碰撞，跨帧率差小于 5%；详细真实/游戏时间与数值见 JSON。

### 攻防、中断及恢复检查

| 流程 | 实际结果 |
|---|---|
| 敌人打断蓄力 | 真实首击使玩家 100→90，进入硬直、取消蓄力，保留锁定和敌人行动 |
| 焦点回调与双键捕获 | 失焦清敌人攻击/硬直/锁定/免伤；回焦未捕获不追加伤害，双按钮捕获不误发攻击 |
| 连续受击死亡 | 等待敌人累计 10 次真实命中、实际扣 100；玩家死亡后停用输入、碰撞和运动，敌人停止攻击，无脚本直接扣血替代 |
| 死亡时 R | 真正读取 Control/ResetEncounter，旧场景卸载，新玩家/敌人/状态恢复，诊断重新绑定新对象 |
| 击杀靶子 | 三次真实满蓄强化命中左靶，36+36+28 共 100，过量伤害封顶；目标死亡、关闭碰撞并解除锁定 |
| 多次重载 | 共六次 R：三组采样前、受击段前、玩家死后、靶子死后；生命/计数/位置/锁定/闪避/硬直均恢复 |

截图由实际游戏相机通过 URP RenderRequest 渲染和读回，全部 1920×1080，均在采样之外生成：[锁定](Evidence/CombatLoop-3D2-Run-2026-11-10/LockedView.png)、[强化突刺](Evidence/CombatLoop-3D2-Run-2026-11-10/ChargedThrust.png)、[受击闪红](Evidence/CombatLoop-3D2-Run-2026-11-10/PlayerHit.png)、[玩家死亡](Evidence/CombatLoop-3D2-Run-2026-11-10/PlayerDeath.png)、[重置恢复](Evidence/CombatLoop-3D2-Run-2026-11-10/RestoredEncounter.png)。实际查看后三张关键图，确认闪红、玩家隐藏、蓝色玩家与三目标恢复；不是生成的模拟画面。

### 资源保护与限制

Assets/Packages/ProjectSettings 共 238 文件；修改 FirstDeliveryBuild、诊断主文件及 Combat partial，新增 Encounter partial 与 Unity .meta。其余 233 个旧文件 SHA-256 一致，普通玩法代码、测试源码、场景、输入、参数、动画、材质、Prefab、旧 .meta、Packages、ProjectSettings 保持。没有 Git 提交，旧构建和证据全部保留。

这是本机开发版、真实图形设备和真实时间下的**模拟键鼠及焦点回调**，不是实体键鼠或操作系统焦点验收。没有长时间压力测试、正式美术负载、其他设备覆盖或永久 1080p/60 FPS 保证；短样本高于目标帧率不构成全场景性能承诺。

### 用户试玩步骤与停止点

1. 从本段新目录普通启动 EXE，不加诊断参数；复制/分发须带完整同级目录。点击捕获控制后检查 WASD/Ctrl、自由镜头、中键锁定和拨鼠标切换。
2. 靠近中央敌人，尝试轻击、短按与满蓄重击、方向闪避和无输入后撤；观察闪红、硬直、免伤时机及反击节奏。当前没有血条，具体自动化扣血结果已在 JSON 核对。
3. 承受攻击直到角色消失，按 R 恢复；交战时真实切出窗口再返回点击，检查没有误攻击、残留位移或错误锁定。当前无菜单，用 Alt+F4 退出。

本段自动化、构建与留档完成，停在 3D2 等待人工试玩反馈。后续按路线细化续势与取消窗口；本轮未提前开发这些玩法或正式美术。

## 2026-11-10：阶段 4A 规划静态核对

本轮仅细化方案。读取原始续势要求及当前 ComboContext、PlayerAttackController、PlayerDodgeController、AttackDefinition 和相关测试，核对自然期限 0.35 秒、闪避移动/恢复 0.3/0.15 秒、攻击期间禁止闪避及现有中断清理。计划中的后摇 50% 取消与 1 秒固定保留尚未实现或运行验证。

检查范围为文档 UTF-8、链接目标、改动范围和计划对现有规则的影响；不运行 Unity 或重复既有 122 项测试，不生成新 XML、构建报告或截图。3D2 的 122 项测试、184 条独立运行检查与 GUID 仍只属于阶段 3，不能计入阶段 4 的通过结果。后续各段应按 ProjectOverview 的边界用例执行实际测试并追加结果。

实际静态检查：README 与 Docs 的 6 份 Markdown 均通过 UTF-8 解码，本地链接及标题锚点无失效。与本段修改前的 284 文件快照相比，仅 README、ProjectOverview、DesignDecisions、DevelopmentLog、TestRecords 五份文档变化，BOM 状态保持，无新增或删除；其余 279 文件哈希一致，包含全部 Assets、Packages、ProjectSettings 及历史证据。结论为规划文档检查通过，不是阶段 4 功能验收。

## 2026-11-10：阶段 4B 后摇闪避取消

### 环境与实际执行

Unity 6000.3.24f1，工程与包版本保持。使用批处理 Editor、Play Mode 模拟键鼠及现有 CombatSandbox；测试默认隔离敌人，新取消用例独立核对动作，原含敌人/死亡/重置等回归照常执行。没有构建或启动新独立程序，没有实体键鼠、实际 FPS 或截图结论。

| 执行 | 实际结果 | 记录 |
|---|---|---|
| DodgeCancelSetup.InstallAndValidate | 接入五个玩家资产并重载校验，退出 0 | `Logs/DodgeCancel-4B-Setup.log` |
| 首轮完整 Play Mode | 130/131 通过，1 失败、0 跳过，退出 2；旧 122 项全通过 | [首轮 XML](Evidence/DodgeCancel-4B-PlayMode-Initial-2026-11-10.xml)，原日志 `Logs/DodgeCancel-4B-PlayMode.log` |
| 失败项定向复测 | 1/1 通过，退出 0 | `Logs/DodgeCancel-4B-Targeted.xml`、`.log` |
| 最终完整 Play Mode | **131/131 通过，0 失败、0 跳过，退出 0** | [最终 XML](Evidence/DodgeCancel-4B-PlayMode-Final-2026-11-10.xml)，原日志 `Logs/DodgeCancel-4B-PlayMode-Final.log` |
| 重复安装 | 接入 0 个资产，只验证；退出 0，242 个资源文件哈希均保持 | `Logs/DodgeCancel-4B-Setup-Repeat.log` |

首轮唯一失败为 `LargeFrameCrossingActiveCannotCancelPendingHitOrMoveEarly`：测试 `yield null` 后在 Update 与 LateUpdate 之间读取命中计数，预期 1、实际尚为 0。没有调整玩法、跳过测试或放宽伤害断言；延迟一帧观察上一帧的 LateUpdate 结算，并新增确实跨入取消窗口的断言，随后定向与完整复测通过。最终日志未见编译、空引用或缺失引用错误。

### 新增九组用例

| 操作与预期 | 实际结果 |
|---|---|
| 三轻击、普通与强化重击进入后摇后半段按 Shift | 五种均取消为闪避；旧缓存清空，武器位置/旋转与 Animator 回 Idle |
| 1/64 步长、临时招式窗口起点 0.5 秒；起点前与起点时按 Shift | 前一帧按住不补发，松开重按才接受；恰好起点接受 |
| 单帧跨过生效及取消起点，同时按 Shift | 当帧不闪避或提前移动，LateUpdate 保留一次 10 点伤害；重新按下可取消，无重复命中 |
| 窗口关闭、比例 1、负数/超界/NaN、全新配置 | 关闭或空窗口不取消；比例限定范围、非有限值回 0.5；新建默认关闭 |
| 窗口内但处于冷却、空中或 Motor 禁用，同时输入轻击 | 拒绝闪避，原攻击和正常缓存继续，按原规则接第二击 |
| 已缓存轻击，窗口内 Shift 与左右键同帧 | 闪避优先且清旧缓存；持续按住/松开右键均不补发，重新按下恢复蓄力 |
| 取消后无敌尚未开始时受击 | 正常扣血/硬直，闪避及连段清空，按住 Shift 不重放 |
| 取消后失焦再捕获 | 动作与自然连段清空，捕获点击不攻击 |
| 1/30、1/60、1/120 模拟步长取消后后撤 | 每组仅 1 次/10 点，实际水平位移 3.000000 米；自然连段随完整闪避过期 |

五招取消测试同时检查轻击 1/2 暂保留下一段，第三击与重击无下一段，完整闪避后自然期限过期。原 `DodgeDoesNotResetOrExtendNaturalComboContinuation` 及其余 121 项源码未改，完整复测继续通过。本段不验证尚未实现的 1 秒续势，也不将这九组计为阶段 4 联合验收或独立运行证明。

### 资产范围与人工步骤

Assets/Packages/ProjectSettings 从 238 到 242 个文件：修改 AttackDefinition、PlayerAttackController、PlayerDodgeController 和五个玩家攻击参数资产；新增 DodgeCancelSetup、测试 partial 及各自 Unity 生成的 .meta。其余 230 个旧文件 SHA-256 一致，无删除，原场景/Prefab/动画/输入/测试/旧 .meta/依赖/设置均保持。五个攻击资产仅新增 dodgeCancelEnabled=1、dodgeCancelRecoveryStart=0.5、dodgeCancelConfigured=1，去掉这三行后各自哈希与段前完全一致。

1. 用既定 Unity 打开 CombatSandbox，Play 后点击捕获。逐个试三轻击、短按重击与蓄满自动重击，在后半段收招时重新按 Shift，应进入方向闪避或无输入后撤，武器复原。
2. 在前摇/生效、蓄力、闪避冷却中按住 Shift，应保持原动作且不会等待合法后自动闪避；窗口内重新按下才接受。确认捕获点击不误发动作。
3. 尝试取消前缓冲攻击，以及 Shift 与攻击同帧；合法取消不应在闪避结束后补发攻击。完整闪避后再点轻击，本段通常从第一击开始，这是原 0.35 秒期限已过，额外续势待 4C。
4. 接受中央敌人攻击或切出窗口，确认不残留动作；R 可重置。窗口开关及比例在五个玩家 AttackDefinition Inspector 调整，首次安装已执行，不必重复运行工具。

以上人工步骤尚无用户反馈。4B 自动化与留档完成并停止；旧 Windows 包仍是 3D2，不含后摇取消。下一小段为 4C 有限续势，Windows 构建和实际运行分别留到 4E1/4E2。

## 2026-11-10：阶段 4C 有限续势

### 环境、执行与结果

Unity 6000.3.24f1，包与工程设置保持；批处理 Editor Play Mode、Input System 模拟键鼠、现有 CombatSandbox。新增场景用例沿用静止目标前提，原自主敌人/死亡/重载回归继续执行；4D 的新增真实交战联合任务尚未执行。

| 执行 | 实际结果 | 记录 |
|---|---|---|
| DodgeContinuationSetup.InstallAndValidate | 保存玩家的续势期限/接入标记，重载验证通过，退出 0 | `Logs/Continuation-4C-Setup.log` |
| 首轮完整 Play Mode | **143/143 通过，0 失败、0 跳过，退出 0** | [原始 XML 证据](Evidence/Continuation-4C-PlayMode-2026-11-10.xml)，源结果/日志 `Logs/Continuation-4C-PlayMode.xml`、`.log` |
| 重复安装 | 已配置路径只验证、不保存；退出 0，246 个资源文件哈希完全相同 | `Logs/Continuation-4C-Setup-Repeat.log` |

没有失败重试或删除测试。日志未见编译、空引用、缺失引用错误。新增十二组，原两份测试在三个规则相关位置更新：自然期限用例明确将额外期限设为 0；五招取消与三步长取消用例改为验证前两段完整闪避后仍保留。原断言目的继续覆盖，没有将新规则的预期变化隐藏为无条件通过。

### 用例与实际观察

| 操作 / 预期 | 实际结果 |
|---|---|
| 轻击 1→合法闪避→2→合法闪避→3 | 正确选段；新轻击消耗旧机会并能为新进度获得一次机会，第三击取消不保留下一段 |
| 自然收招后闪避→接第二击，再次收招后保留 | 在原期限内可获得保留，超时清零；过期后空闪不复活旧进度 |
| 测试实例将冷却设为 0，连续闪避 | 第二次及后续没有刷新原截止点；时间到期清进度，继续闪避仍无进度 |
| 纯上下文：较长自然期限、截止前与截止时刻 | 短保留不缩短自然期限；截止前有效、恰好截止失效；同一进度不能刷新，开始新轻击后可重获 |
| 额外期限 0/负数/NaN/Infinity，自然期限为 0 | 无效保留不能更改自然截止；组件负数限制为 0、非有限值回 1；自然为 0 时合法取消仍能续接第二击 |
| 保留第二击进度后转普通/强化重击 | 开始蓄力即清轻击上下文，释放/蓄满规则保持，再点轻击回首段 |
| 前摇按住 Shift、之后过期空闪 | 未合法发动时不获得保留，也不等待后摇自动发动；过期不能重获旧段 |
| 受击、死亡、失焦、输入禁用、攻击禁用、闪避禁用、Motor 禁用、个体生命重置 | 八种情形都清进度、剩余、截止点及一次性标记；各用例在实际玩家组件上执行 |
| 续势期间实际按 R | 旧实例/上下文清空，新实例无残留，场景参数恢复为 1 秒 |
| 锁定时方向闪避撞墙、禁用当前目标 | 不穿墙，锁定解除；连段与原截止点保持，正常到期后清除 |
| 暂停 scaled 游戏时钟再恢复 | 暂停时截止点及进度保持，恢复后按游戏时间到期；不是新暂停功能或 Esc 验收 |
| 1/30、1/60、1/120 秒模拟步长 | 都在闪避后正确接第二击，未将帧数当作期限 |

三种步长下，在测试发起下一轻击输入前观察的 Remaining 分别为 **0.533333、0.550000、0.541667 秒**；观察点包含协程调度与帧量化，不表示闪避结束后精确固定剩余，也不是实际 FPS 或性能测量。新用例还覆盖空挥可续段，未要求成功免伤或敌人攻击。

### 改动与资源保护

242 个原工程资源中，修改 ComboContext、PlayerAttackController、PlayerDodgeController、两份相关测试和 CombatSandbox，共 6 个旧文件；新增 DodgeContinuationSetup、Continuation 测试及各自 Unity 生成的 .meta，合计 246 文件。其余 236 个旧文件 SHA-256 相同，无删除。场景仅新增 dodgeContinuationWindow=1、dodgeContinuationConfigured=1，剔除这两行后原始字节哈希一致。所有攻击资产、Animator/动画、Prefab、输入、旧 .meta、依赖和设置保持。

### 待人工验证与停止点

1. 在 Unity Editor 打开 CombatSandbox，Play 并捕获输入。轻击 1 或 2 的合法后摇按 Shift，闪避结束后约半秒内重新点左键，应接下一段；第三击后不进入第四段。
2. 也可在轻击自然收招后立即闪避。连续闪避或等待超过首次保留期限，再点左键应从第一击开始；长按或闪避中点击不缓存攻击。
3. 保留第二击后尝试右键短按或蓄满，确认普通/强化突刺不变且下一轻击回首段；受击、真实切出窗口和 R 后不残留进度。
4. 参数在场景 Player 的 PlayerAttackController / Dodge Continuation Window，设 0 可关闭额外保留；首次接入已完成，重复工具不会恢复调参。当前无续势提示 UI，节奏与可读性待实际试玩反馈。

本段未构建或运行新 Windows 程序、未采集截图、未做实体键鼠/操作系统焦点或长期性能测试。旧 EXE 仍是 3D2。4C 自动化和留档完成并停止；下一小段为 4D 联合回归，构建及独立运行继续分别安排在 4E1/4E2。

## 2026-11-10：阶段 4D 取消与续势联合回归

### 环境与实际结果

Unity 6000.3.24f1，原依赖与工程设置。批处理 Editor Play Mode、Input System 模拟键鼠、CombatSandbox 中的实际敌人组件；起始重置和传送用于准备位置，交战期间敌人开启，正常执行检测、前摇、生效、伤害及恢复。无需安装资产，未改参数。

新增八组测试，原 143 项源码未改，完整首轮 **151/151 通过，0 失败、0 跳过，Unity 退出 0**。没有失败重试或删减测试，日志未见编译/空引用/缺失引用错误。[完整 XML 证据](Evidence/ContinuationJoint-4D-PlayMode-2026-11-10.xml)，原结果 `Logs/ContinuationJoint-4D-PlayMode.xml`，日志 `Logs/ContinuationJoint-4D-PlayMode.log`。

### 连续交战与步长

场景默认参数下，按真实敌人前摇安排第一轻击，在合法后摇取消向前闪避，碰撞仍将玩家留在敌人攻击范围内，免伤覆盖首击。闪避后接第二轻击、再次取消闪避并接第三轻击，最后取消后撤离开敌人范围；全程不改变伤害、冷却或无敌窗口。

| 模拟步长 | 轻击顺序 | 玩家生命 / 受击次数 | 敌人受击 / 扣血 | 最后后撤 |
|---|---|---|---|---|
| 1/30 秒 | 1→2→3 | 100 / 0 | 3 次 / 40 点 | 3.000000 米 |
| 1/60 秒 | 1→2→3 | 100 / 0 | 3 次 / 40 点 | 3.000000 米 |
| 1/120 秒 | 1→2→3 | 100 / 0 | 3 次 / 40 点 | 3.000000 米 |

三组锁定及角色朝向保持，退出范围后敌人不再开新攻击，终结段取消不产生第四轻击进度。以上是 Time.captureDeltaTime 模拟步长，不是实际 FPS 或性能测量。

### 其他七组验证

| 流程 | 预期与实际结果 |
|---|---|
| 较早取消，免伤先结束、敌人生效仍持续 | 初次生效受保护，之后真实命中扣 10 并硬直；闪避/续势清空，硬直中按住 Shift/左右键不重放，重新点击从第一击开始 |
| 低血量时同样交战 | 先用直接伤害将玩家设到 10 血，最终由敌人真实命中致死；清动作、锁定、免伤及上下文，停止运动，R 生成干净实例 |
| 续势免伤期失焦、回焦后混合捕获 | 失焦清双方动作及连段；回焦未捕获不扣血；双键捕获不出招或重放闪避，之后敌人正常恢复攻击，新轻击从首段开始 |
| 保护期与续接第二击期间分别按 R | 两次均卸载旧玩家/敌人，旧上下文清零，新状态/冷却/生命恢复；混合攻击请求不带入新场景，之后敌人仍能正常命中 |
| 真实取消后后撤，切到右靶并销毁右靶 | 锁定解除而固定截止点保持，重新输入仍选择第二轻击；旧中央敌人没有追加伤害，续段不绑定旧锁定对象 |
| 续势期间一次 1 秒大步长并请求新闪避 | 输入前先过期，不能复活旧进度；大步长闪避正常结束、不残留免伤，之后轻击从首段开始，敌人去重计数正常 |
| 第二轻击真实击杀敌人 | 直接伤害只将敌人准备到 22 血；随后实际第一/第二轻击以 10+12 击杀，敌人停招/解锁，玩家仍可保留并空挥第三击，玩家满血 |

两项死亡用例明确区分准备伤害与实际战斗命中：玩家致命用例计数含准备的 90 点；敌人击杀用例计数含准备的 78 点，另外断言实际轻击增加两次命中。不将这些准备过程称为完整满血击杀或实体键鼠操作。

### 资源、人工步骤与停止点

与段前快照相比，246 个 Assets/Packages/ProjectSettings 原文件 SHA-256 全部一致，仅增加 ContinuationJoint 测试及 Unity 生成的 .meta，现为 248 文件，无删除。原测试、运行时、工具、场景、攻击参数、输入、动画、Prefab、旧 .meta、依赖和设置保持；没有需要修复的玩法差异。

人工可在 Editor 中靠近中央敌人，按合法时机尝试“轻击→闪避→下一击”，检查过早/过晚闪避的受击风险、后撤方向与连段可读性；交战中真实切出窗口、重新捕获或按 R，检查不补发动作。当前无血条或续势提示 UI，数值结论来自自动化断言，手感与操作系统焦点仍待用户反馈。

本段未构建、启动新独立程序或采集截图；不新增真实 FPS、实体输入或长期性能结论。停在 4D，下一段是 4E1 Windows 构建及产物核对，随后单列 4E2 实际运行。旧 Windows EXE 仍为 3D2，不含后摇取消和有限续势。

## 2026-11-11：阶段 4E1 Windows 构建与产物核对

### 环境与执行

Unity 6000.3.24f1；实际 packages-lock 为 URP 17.3.0、Input System 1.20.0、Cinemachine 3.1.7、Test Framework 1.6.0。使用本机 Editor 批处理调用 `UnityARPG.Editor.FirstDeliveryBuild.BuildContinuationWindows`，目标 StandaloneWindows64、Mono、Development，唯一打包场景 CombatSandbox。没有运行安装器或修改依赖/设置。

构建前调用 DodgeContinuationSetup.Validate，逐层检查续势接入及有限非负期限、五个玩家取消配置与既定引用、闪避/无敌、受击、敌人、生命/重置和基础攻击。日志有 `[Continuation-4E1] VALIDATION PASS`，之后实际 BuildPipeline 成功，Unity 退出 **0**。

### 构建结果

[新程序入口](../Builds/Windows/UnityARPG-20261110-192433-763/UnityARPG.exe)，[原始构建报告](Evidence/Continuation-4E1-Build-2026-11-11.json)；源报告 `Logs/Continuation-4E1-BuildResult.json`，日志 `Logs/Continuation-4E1-Build.log`。

| 项目 | 实际结果 |
|---|---|
| Result / milestone / validationScope | Succeeded / Continuation-4E1 / Continuation |
| 平台 / 后端 / 类型 | Windows x86-64 / Mono / Development |
| Build GUID | `9d15a200f7e543fd8d01e9e3538b8304` |
| 错误 / 警告 | 0 / 1 |
| Unity 报告大小 | 171503575 字节 |
| BuildPipeline 阶段耗时 | 16.1333478 秒，不含启动与前置导入等全过程 |
| 报告 UTC | 2026-11-10T19:24:50.1832496Z（北京时间 2026-11-11 03:24） |

唯一警告来自 Unity Services Core，提示未绑定云项目 ID；构建仍成功。未改变服务关联、账号或依赖。没有编译、空引用或缺失引用错误；不将警告隐去，也不把它记成构建失败。

### 静态产物核对

| 文件（相对于构建目录） | 字节数 | 检查 |
|---|---|---|
| UnityARPG.exe | 667136 | 存在、非空，PE Machine=0x8664 |
| UnityPlayer.dll | 84391344 | 存在、非空，PE Machine=0x8664 |
| UnityARPG_Data/globalgamemanagers | 241460 | 存在、非空 |
| UnityARPG_Data/level0 | 17388 | 存在、非空 |
| UnityARPG_Data/Managed/UnityARPG.Runtime.dll | 75264 | 存在、非空 |
| MonoBleedingEdge/EmbedRuntime/mono-2.0-bdwgc.dll | 7828904 | 存在、非空，PE Machine=0x8664 |

关键 SHA-256：

- EXE：`30d4b41a85303abf83c686f06b75ab1681471c79b9dc7fe530ead09099fdf63d`
- UnityARPG.Runtime.dll：`14b31bc422c69afcfa7398e5ae35e3a86f70e42dff687e0d975ca84c34bb505f`
- globalgamemanagers：`de8628bd76182b8769b59b42ffff6dbaa2ac9bb4d7e0a2301cf12b0f20544c41`
- level0：`f674c1bfe6e00120ecea662337fc06dc1e61a40ecd99531ee4d1e754df25945e`

Managed 目录没有 UnityARPG 测试程序集。EXE 启动器哈希可与旧包相同，不能仅凭 EXE 哈希区分功能版本；下一段需结合构建目录、GUID、运行时程序集和运行报告对应。这些都是文件/格式检查，没有执行新程序。

### 资源保护、限制与下一步

与段前快照相比，Assets/Packages/ProjectSettings 共 248 文件，仅编辑器 FirstDeliveryBuild.cs 变化；其余 **247 文件 SHA-256 一致**，无新增或删除。全部运行时、测试、场景、配置资产、Input Actions、动画、Prefab、.meta、Packages、ProjectSettings 保持，旧构建与证据保留。没有 Git 提交。

本段修改已通过编译与实际构建；没有重跑未修改的 151 项 Play Mode，沿用 4D 的独立证据，不能将它记成本段新增测试。本段也未启动 EXE、采集截图、测量实际 FPS 或做实体键鼠/操作系统焦点验收。

停在 4E1。下一段 4E2 补充取消/续势的独立程序诊断并实际运行；若需重建，另存新报告并核对 GUID。用户如先试玩，可普通启动新目录的 EXE，不加诊断参数，分发必须复制整个同级目录；实际输入、连段节奏和焦点反馈收到后再记录结论。现有 3D2 的 184 条运行检查及截图只属于旧版本。

## 2026-11-16：UI1 主菜单与场景进出

### 环境、过程与结果

Unity 6000.3.24f1，既有 URP/Input System/Cinemachine/Test Framework 版本保持；使用已有 uGUI 2.0.0。安装/修复/重复校验为 batchmode+nographics，Play Mode 测试启用本机图形设备。输入使用临时模拟鼠标/键盘，允许后台输入；焦点回调用例显式模拟，结束后恢复 InputSettings、后台设置和时间步长。

| 检查 | 真实结果与证据 |
|---|---|
| 首次安装 | 退出 1；创建新场景时未挂接的 InputActionAsset 被卸载，导致菜单保存空输入引用；日志 `Logs/MainMenu-UI1-Install.log` |
| 引用修复、布局修正 | 调整加载顺序，使用 Editor API 补空引用并重载；两次工具执行均退出 0，未重建资源或 .meta |
| 首次完整运行 | 退出 3；截图后的输入检查期间 Play Mode 被停止，未生成完整 XML，不记为测试通过；日志 `Logs/MainMenu-UI1-PlayMode-Initial.log` |
| 定向复测 | 5/6 通过；失败为说明文字预期 Ctrl、实际 Left Control；[保留的 XML](Evidence/MainMenu-UI1-Targeted-2026-11-16.xml) |
| 最终完整回归 | **157/157 通过，0 失败、0 跳过，退出 0**；[完整 XML](Evidence/MainMenu-UI1-PlayMode-2026-11-16.xml)，源日志 `Logs/MainMenu-UI1-PlayMode-Final.log` |
| 重复安装 | 退出 0，日志明确 existing menu preserved without saving；259 个资源文件 SHA-256 全部保持 |

首次运行后修正截图恢复相机/画布状态，增加点击前实际 UI 射线目标检查；没有禁用退出按钮绕过问题。按键说明将鼠标原始控件名称转换为中文、统一 Ctrl 展示。原 151 项测试未删改，最终六组新测试和原回归一起通过。最终测试 UTC 12:38:19–12:39:29 对应北京时间 20:38–20:39，持续约 70.33 秒；这不是游戏性能指标。

### 六组新增验证

| 场景/步骤 | 实际结论 |
|---|---|
| 加载主菜单、检查所有中文字符与输入说明 | 光标可见且未锁定，无 PlayerInputReader；一份 EventSystem，中文 HasCharacter 检查通过，十行绑定说明来自实际输入资产 |
| 鼠标打开/关闭说明、Esc 返回及根页面 Esc | 页面切换正确，不进入战斗或误退出；主菜单根页 Esc 无动作 |
| 方向键选择与 Enter 确认 | 默认选中开始练习；向下选说明，Enter 打开/返回正确 |
| 模拟菜单失焦、点击、回焦 | 失焦点击不加载场景，回焦不补发请求，新点击仍可使用 |
| 实际点击开始、保持右键、重复进出两轮 | 正确加载 CombatSandbox；每轮只保留一个玩家和监听器，菜单 EventSystem 随卸载清理；保持鼠标不攻击，释放后新左键可攻击 |
| 主菜单/说明实际图形渲染 | 两张 1920×1080 离屏 PNG 来自 Editor Play Mode 的 URP 相机；说明文字高度未溢出，人工查看未见缺字方框；不等于独立程序运行 |

场景进出测试的返回菜单由测试加载场景完成；玩家可用的战斗返回按钮属于 UI2，尚未实现。为测试批处理没有窗口焦点的启动边界，加载战斗后显式调用焦点和启动捕获回调；不能把它称为实际 Windows 焦点测试。退出按钮的 Windows 分支尚未验收。

真实图像：[主菜单](Evidence/MainMenu-UI1-Editor-2026-11-16/MainMenu.png)、[操作说明](Evidence/MainMenu-UI1-Editor-2026-11-16/Controls.png)。截图使用离屏相机和画布缩放恢复，不是操作系统桌面截图；全分辨率适配和实体键鼠仍待后续验收。

### 资源、人工步骤与停止点

Assets/Packages/ProjectSettings：248→259 文件，仅五个旧文件变化（构建工具、输入读取器、两份程序集引用、EditorBuildSettings），其余 243 个旧文件哈希保持，新增 11 个文件含 Unity .meta，无删除。重复安装前后 259 个文件完全一致。原 CombatSandbox、Prefab、PlayerControls、攻击参数、动画、依赖和旧 .meta 不变；Build Settings 中 MainMenu 在前、CombatSandbox 在后且启用，SampleScene 仍禁用。

人工请打开 `Assets/_Game/Scenes/MainMenu.unity` 并进入 Play Mode，检查三个按钮、键盘选中状态和操作说明；点击开始后检查移动与攻击，试验按住右键切场后松开再重新按下。菜单内退出在 Editor 停止 Play；进入战斗后尚无暂停或返回按钮，可手动停止 Play。不同电脑缺少中文字体时必须补足合法字体来源，未复制/分发系统字体文件。

本段未执行新 Windows 构建、独立程序退出、实体键鼠或性能测量。旧 EXE 不含 UI1；停止等待 UI1 人工验收，下一段 UI2，UI6/7 分别构建与实际运行，并在 UI7 补齐原 4E2。

## 2026-11-17：UI2 暂停与 UI3 设置

### 环境、范围与真实执行

Windows 本机；Unity 6000.3.24f1、URP 17.3.0、Input System 1.20.0、Cinemachine 3.1.7、Test Framework 1.6.0，版本未改。用户本轮明确授权连做 UI2/3。Editor API 创建/修改界面并保存重载；Play Mode 使用真实场景组件及模拟输入设备，批处理焦点由测试显式设置，不能代表实体键鼠。

| 执行 | 实际结果 |
|---|---|
| UI2 安装 | 退出 0，暂停场景引用与重载验证通过，主菜单操作说明同步 Esc；日志 `Logs/PauseMenu-UI2-Install.log` |
| UI2 首次测试 | 编译失败，退出 1，无 XML；测试误用 ActorHealth.CurrentHealth，已改为真实 Current 属性；`Logs/PauseMenu-UI2-Tests.log` |
| UI2 完整测试 | **165/165 通过，0 失败/跳过，退出 0**；[XML](Evidence/PauseMenu-UI2-PlayMode-2026-11-17.xml)，`Logs/PauseMenu-UI2-Tests-Final.log` |
| UI3 安装 | 退出 0，两场景设置入口、控件引用、保存重载验证通过；`Logs/Settings-UI3-Install.log` |
| UI3 首轮完整测试 | **172/173 通过，1 失败，退出 2**；固定等待 8 帧尚未完成异步切场景，新增测试访问空主菜单；[保留 XML](Evidence/Settings-UI3-Initial-2026-11-17.xml) |
| UI3 最终完整测试 | 改用真实加载条件后 **173/173 通过，0 失败/跳过，退出 0**；[最终 XML](Evidence/Settings-UI3-PlayMode-2026-11-17.xml)，`Logs/Settings-UI3-Tests-Final.log` |
| 重复安装 | UI2、UI3 均退出 0，安装前后 277 个 Assets/Packages/ProjectSettings 文件 SHA-256 一致；`Logs/PauseMenu-UI2-Repeat.log`、`Logs/Settings-UI3-Repeat.log` |

UI2 XML 的 UTC 时间为 2026-11-16 17:34:49–17:36:02，UI3 最终为 17:48:37–17:49:56，对应北京时间 2026-11-17。测试时长分别约 73.65 / 78.70 秒，不是帧率数据。归档 XML 与原文件经换行归一化逐字相同。

### UI2 行为覆盖

| 步骤与预期 | 实际 |
|---|---|
| 攻击中 Esc；等待后阶段/进度不变，清除提前缓存，恢复不补发 | 通过 |
| 蓄力中暂停后松开；取消蓄力，恢复不释放攻击 | 通过 |
| 续势闪避中暂停；位移、阶段及固定到期时间不前进 | 通过 |
| 启用真实中央敌人并锁定；暂停后敌人阶段、玩家血量、镜头和目标保持 | 通过 |
| 暂停后失焦再回焦；连段按原规则清除，菜单保留；继续恢复原 0.5 时间倍率 | 通过 |
| 同帧 Esc + R；暂停优先，不重载；菜单重新开始恢复时钟/场景 | 通过 |
| 返回菜单再开始；没有重复菜单、玩家或残留暂停 | 通过 |
| 禁用暂停所有者；还原时钟、清除捕获状态 | 通过 |

原 151 项战斗测试的两处预留键用例仅移除 Escape；其他预留键仍验证无行为，Escape 的 Input Actions 绑定检查保留。UI1 六项回归仍执行，新增 UI2 八项后共 165 项。

### UI3 行为覆盖

| 步骤与预期 | 实际 |
|---|---|
| 暂停中打开设置，修改草稿后 Esc；不写偏好，返回暂停，再 Esc 恢复战斗 | 通过 |
| 应用 2 倍灵敏度，重新读取 PlayerPrefs；真实相机 100px 输入旋转 24°，重开场景保持数值 | 通过 |
| 显示/分辨率预览期间不保存；Esc 先回退且停留设置，第二次 Esc 回暂停 | 通过 |
| 确认显示后保存；恢复默认只改草稿，返回不覆盖保存值 | 通过 |
| 默认倒计时字段为 15 秒；测试临时设为 1 秒，在 timeScale=0 时等待 1.1 实时秒触发回退 | 通过；未等待实际 15 秒，不修改场景默认值 |
| 显示预览失焦即回退；回焦仍在设置且游戏保持暂停 | 通过 |
| 主菜单设置保存 1.75 倍，Esc 返回主页面，再开始战斗保持数值 | 通过 |
| 损坏 JSON、过大灵敏度和非法分辨率；默认回退/范围归一化 | 通过 |

八项 UI3 测试后共 173 项。按钮通过 UI Input Module 的模拟鼠标点击并检查实际射线命中，灵敏度用例设置 Slider.value 验证绑定及相机效果；实体拖动滑条尚需人工。测试只备份/恢复 `UnityARPG.Settings.v1` 键，不清空其他 PlayerPrefs。场景重开使用现有 CombatSandboxReset 路径；保存后实体按 R 与独立进程重启仍需人工验收，不能等同于测试中的 Reload 读取。

### 画面与资源保护

已查看真实离屏图：[主菜单](Evidence/Settings-UI3-Editor-2026-11-17/MainMenu.png)、[暂停](Evidence/Settings-UI3-Editor-2026-11-17/PauseMenu.png)、[设置](Evidence/Settings-UI3-Editor-2026-11-17/Settings.png)、[显示确认](Evidence/Settings-UI3-Editor-2026-11-17/DisplayConfirmation.png)。中文和按钮完整，布局未见重叠。输出 1920×1080，字体取样仍受批处理 GameView 尺寸影响，不能当作独立程序最终清晰度或多分辨率适配结论。旧 UI2 目录的暂停图在 UI3 首轮被刷新，带设置按钮；版本行为以各 XML 为准。

相对开工的 259 个 Assets/Packages/ProjectSettings 文件，修改 15 个：两个 Editor 入口、两场景、八个既有运行时文件及 MainMenuController、两份旧测试；新增九个 C# 及九个 meta，共 277。原 meta、Player Prefab、攻击资产、Input Actions、Package 和 ProjectSettings 哈希不变，没有资源删除。测试框架临时 InitTestScene 已自行清理。Git 仍为未提交工程，本轮没有创建提交。

### 待人工验收与停止点

1. 用指定 Editor 打开 MainMenu，Play 后开始练习；攻击/闪避/续势期间按 Esc，观察冻结与恢复，蓄力暂停应取消；菜单点击不应攻击，R 不应穿透。
2. 从主菜单和暂停各进入设置，拖动灵敏度并应用，检查自由镜头；修改后返回应丢弃未应用值，Esc 逐层返回，失焦再回焦不应自动恢复战斗。
3. 保存后用 R 重开并重新进入 Play Mode，核对偏好；恢复默认后须应用。独立程序关闭/重启的持久化在 UI7 验收。
4. UI6 新构建后，UI7 实测窗口/无边框全屏、分辨率、确认/15 秒超时/失焦回退、真实退出与多显示器/DPI 边界；当前 Editor 不能证明操作系统窗口已改变。
5. UI4 HUD、UI5 死亡页、UI6 多分辨率/构建、UI7 实际运行与原 4E2 仍待完成。本轮没有新 EXE、实际 FPS 或实体键鼠通过结论，停在 UI3。

## 2026-11-17：UI4 基础战斗 HUD

### 环境与真实执行

Windows 本机，Unity 6000.3.24f1、URP 17.3.0、Input System 1.20.0、Cinemachine 3.1.7、Test Framework 1.6.0、uGUI 2.0.0，版本未变。运行 CombatSandbox 和既有菜单的 Editor Play Mode 模拟输入；本轮只实施 UI4，既有 173 项用例继续执行，新增八项 HUD 用例。

| 执行 | 实际结果与证据 |
|---|---|
| Editor API 安装 | 退出 0，保存重载、菜单/战斗引用及无射线拦截校验通过；`Logs/CombatHUD-UI4-Install.log` |
| 首轮全量 | **181/181 通过，退出 0**；[初始 XML](Evidence/CombatHUD-UI4-Initial-2026-11-17.xml)，`Logs/CombatHUD-UI4-Tests.log` |
| 截图修正后的复测 | **175/181 通过，6 失败，退出 2**；均为截图恢复时 SendMessage Update has no receiver；[失败 XML](Evidence/CombatHUD-UI4-CaptureFailure-2026-11-17.xml)，`Logs/CombatHUD-UI4-Tests-Final.log` |
| 最终全量复测 | **181/181 通过，0 失败、0 跳过，退出 0**；[最终 XML](Evidence/CombatHUD-UI4-PlayMode-2026-11-17.xml)，`Logs/CombatHUD-UI4-Tests-Final2.log` |
| 重复安装 | 退出 0，已有 HUD 只校验、不保存；283 个工程资源文件哈希不变；`Logs/CombatHUD-UI4-Repeat.log` |

最终 XML 的 UTC 时间为 2026-11-17 05:28:03–05:29:30，对应北京时间 13:28–13:29，测试耗时约 86.22 秒，不能当作 FPS。初始通过后仍做画面检查，发现截图宽高比改变后锁定框投影未同步，因而调整截图工具；后续六项失败是工具恢复错误，并非略过这些用例。核对本机 PackageCache 的 CanvasScaler 源码后，改为启用回调及 Canvas.ForceUpdateCanvases 恢复，未屏蔽错误日志。

### 八项 HUD 验证

| 步骤与预期 | 实际 |
|---|---|
| 玩家初始 100 血，统一伤害入口扣 23，ResetForEncounter 恢复，再致命受击；数值及填充同步，死亡为 0 | 通过；这里只验证既有恢复接口，不代表新增治疗玩法 |
| 中键锁定中央目标，扣血/恢复后横向拨动换锁；名称、数值、填充同步新目标，标记锚点对应当前相机投影 | 通过；解锁后目标面板和标记隐藏 |
| 锁定目标死亡、组件禁用、超距、销毁 | 通过；HUD 清理且无缺失引用异常 |
| 锁定后固定测试相机，将目标移到相机后方但仍在保持距离内 | 通过；有效锁定/血条保留，离屏标记隐藏 |
| 右键蓄力，提前松开，再按住蓄满自动出招 | 通过；填充读取真实 ChargeProgress，出招后隐藏 |
| 真实轻击后摇闪避保留下一段，连续闪避并禁用/重启 HUD，最后到期 | 通过；截止点不被延长，填充递减，到期隐藏 |
| 续势中暂停并进入设置，等待后继续，再模拟失焦 | 通过；暂停隐藏 HUD、期限/剩余量冻结；继续恢复，失焦按原规则清空续势；菜单点击正常 |
| 扣血后模拟 R 重载场景 | 通过；恢复满血、提示复位且只有一个 HUD |

HUD 的生命测试通过真实 DamageReceiver 入口准备扣血，锁定/蓄力/续势/重开使用现有模拟 Input System 流程；这些结果不是实体鼠标/键盘操作结论。原伤害、攻击、闪避及场景联测继续在全量套件中运行。

### 画面、资源与限制

已查看最终 [生命/锁定](Evidence/CombatHUD-UI4-Editor-2026-11-17/HealthAndLock.png)、[重击蓄力](Evidence/CombatHUD-UI4-Editor-2026-11-17/Charge.png)、[续势](Evidence/CombatHUD-UI4-Editor-2026-11-17/Continuation.png) 图像。标记对准瞄准点，生命位于顶部、动作提示位于底部，未见文字溢出或控件相互覆盖。图像由实际 URP 相机离屏渲染生成，不是合成截图、独立程序窗口或性能证据。输出为 1920×1080，但字体仍偏软，不据此声称最终像素质量或多分辨率适配完成；UI6/7 需实际复核。

UiEvidenceCapture 临时保存/恢复 camera.targetTexture、aspect、RenderTexture.active 和相关 CanvasScaler 状态，按截图投影重读 HUD。全量回归仍使用部分既有菜单测试的固定截图路径，旧菜单 PNG 会刷新；历史 XML 和构建报告未覆盖，新三轮 HUD XML 单独保存。

相对开工基线的 277 个 Assets/Packages/ProjectSettings 文件，仅改 CombatSandbox、FirstDeliveryBuild、LockableTarget、MenuResources、UiEvidenceCapture 五个既有文件；新增 CombatHudController、CombatHudSetup、PlayerLocomotionTests.Hud.cs 及各自 meta，共 283。原 meta、MainMenu 场景、Player Prefab、攻击/输入配置、Packages、ProjectSettings 均保持哈希，不删除资源。安装器重复执行前后 283 个文件逐一一致。没有 Git 提交。

### 人工验收与停止点

1. 打开 MainMenu 开始练习或直接打开 CombatSandbox，确认左上血量；靠近中央敌人受击后观察数值下降，R 重开恢复。
2. 中键锁定并左右拨动，核对目标名、血量和小框；解锁、击杀目标或超距后对应显示消失。
3. 右键短蓄/蓄满，确认进度与出招同步；轻击后合法闪避，观察右下续势及下一轻击提示，连续闪避不能延长倒计时。
4. 续势中 Esc 暂停并打开设置，继续后恢复 HUD；失焦再回焦不应恢复旧连段。检查提示是否遮挡操作视野。
5. 本轮停止于 UI4。UI5 死亡界面尚未实现；UI6/7 的多分辨率、Windows 新构建、实体键鼠、显示切换、性能及原 4E2 独立运行仍待完成。旧 EXE 不含本轮 UI。

## 2026-11-17：UI5 死亡界面与流程衔接

### 环境与真实结果

Windows 本机，Unity 6000.3.24f1、URP 17.3.0、Input System 1.20.0、Cinemachine 3.1.7、Test Framework 1.6.0、uGUI 2.0.0。未改包或工程配置。使用现有场景、模拟 Input System 设备及 Editor Play Mode；本轮新增九项死亡页面用例。

| 执行 | 实际结果 |
|---|---|
| 死亡页安装 | 退出 0，页面引用、唯一 EventSystem、默认隐藏及场景保存重载通过；`Logs/DeathMenu-UI5-Install.log` |
| 首轮完整回归 | **190/190 通过，0 失败、0 跳过，退出 0**；[原始 XML](Evidence/DeathMenu-UI5-PlayMode-2026-11-17.xml)，`Logs/DeathMenu-UI5-Tests.log` |
| 重复安装 | 退出 0，已有页面只校验、不保存；前后 287 个工程资源文件 SHA-256 相同；`Logs/DeathMenu-UI5-Repeat.log` |

XML UTC 时间为 2026-11-17 05:55:54–05:57:26，对应北京时间 13:55–13:57；约 92.06 秒为测试执行时间，不是性能指标。原 181 项继续运行，仅 UI4 玩家死亡用例的 HUD alpha 预期改为 0，并保留其血量数值为 0 的检查。

### 行为覆盖

| 步骤与预期 | 实际 |
|---|---|
| 预置玩家 10 血，开启中央敌人，等待实际攻击致死；打开死亡页、释放光标、隐藏 HUD、停止操作，Esc 不恢复战斗 | 通过；最后 10 点生命由真实敌人攻击结算，不由测试直接扣除 |
| 连续两次死亡，鼠标点击重新开始 | 通过；每次满血、初始状态、单一菜单/HUD，无攻击残留 |
| 死亡页同时按 R 与 Enter，并持续按住 | 通过；只重载一次，后续帧不重复重开 |
| 死亡页返回主菜单，再开始练习 | 通过；新场景满血、没有残留暂停或死亡页 |
| 死亡页失焦时按 R/点击重开，回焦后再按 R | 通过；失焦不执行，回焦保持页面，R 无需点击捕获即可重开 |
| 原时间倍率 0.5，暂停设置中应用显示预览，再通过伤害入口触发死亡 | 通过；死亡页取代原页面，恢复 0.5 倍率，预览回退，共用一个 EventSystem |
| 死亡前按住鼠标左键和 Enter，死亡后松开 | 通过；旧按住及释放均不重开，重新按 Enter 后才执行 |
| 蓄力中死亡，再通过已有 ResetForEncounter 恢复健康 | 通过；关闭死亡页、恢复控制和 HUD，松开右键不补发攻击；不代表新增复活玩法 |
| 禁用/启用死亡页所有者，再重新开始 | 通过；标志和事件系统清理后恢复唯一页面，重开正常 |

死亡准备大多通过实际 DamageReceiver 入口完成；第一项的最后致命命中由场景敌人完成。按钮点击走 UI 模块并核对射线命中。焦点通过测试回调模拟，不把模拟输入或焦点测试写为实体窗口操作通过。

### 画面、保护与未验证内容

已查看 [死亡页实际渲染](Evidence/DeathMenu-UI5-Editor-2026-11-17/DeathMenu.png)：标题、三个按钮与 R 提示完整，未见重叠，玩家 Visual 已隐藏，HUD 不穿透。截图为 1920×1080 离屏输出，字体仍有偏软表现，正式清晰度、多分辨率和实体操作在 UI6/7 复核。没有生成模拟画面。

相对 283 个基线工程资源，仅修改 FirstDeliveryBuild、CombatSandbox、PlayerInputReader、MenuResources、PauseMenuController、CombatHudController、PlayerLocomotionTests.Hud.cs 七个文件；新增 DeathMenuSetup、PlayerLocomotionTests.DeathMenu.cs 及各自 meta，共 287。原 meta、MainMenu 场景、Player Prefab、攻击/伤害配置、Input Actions、Packages、ProjectSettings 均未变，没有资源删除或 Git 提交。全量回归仍可能刷新旧菜单/HUD 测试固定路径下的 PNG；历史 XML 和构建报告保留，新结果另存。

退出按钮复用既有 Editor 停止 Play Mode / Windows Application.Quit 分支，本轮没有实际点击退出以结束 Editor 测试进程，也未验证独立 Player 退出。没有新 Windows 构建、进程重启、实际帧率或实体键鼠通过结论。

### 人工验收与停止点

1. 打开 MainMenu 开始练习，靠近中央敌人等待生命归零，确认自动显示死亡页、光标可见、Esc 不恢复角色。
2. 鼠标点“重新开始”或按 R，确认满血、角色及敌人恢复；再次死亡后重复，检查无旧攻击和残留页面。
3. 死亡时返回主菜单再开始；测试死亡前持续按住攻击键、死亡后松开，不应误重开或攻击。
4. 死亡页切换窗口后返回，应仍停留该页；人工确认方向键/Enter、按钮及退出行为。退出在 Editor 会停止 Play Mode，Windows 退出留 UI7。
5. 本轮停在 UI5，下一段 UI6 联合回归、分辨率检查与 Windows64 Mono 构建。UI7 另行实际运行，并补齐原 4E2 的取消/续势、性能与证据义务。

## 2026-11-17：UI6 联合回归、布局与 Windows 菜单构建

### 环境与结果

- 环境：Windows 11 Professional 10.0.26300，Unity 6000.3.24f1；Editor 日志记录 D3D11、NVIDIA GeForce RTX 4060 Laptop GPU、显存 7956 MB、驱动 32.0.15.9186。依赖版本未改。
- 图形批处理 Play Mode 首轮 **193/193 Passed，0 Failed / Skipped / Inconclusive，退出 0**。UTC 06:15:03–06:16:56（北京时间 14:15–14:16），用例总时长 112.5017732 秒；保留 UI5 的 190 项，含阶段 4 的原 151 项战斗回归。
- [完整 XML](Evidence/Menu-UI6-PlayMode-2026-11-17.xml)；原日志 `Logs/Menu-UI6-Tests.log`。运行命令使用 `-batchmode -runTests -testPlatform PlayMode -uiEvidenceRoot E:/UnityProjects/ACT/Docs/Evidence/Menu-UI6-Editor-2026-11-17 -testResults E:/UnityProjects/ACT/Logs/Menu-UI6-Tests.xml`，保留图形设备，未加 `-nographics`。XML 归档与原结果内容一致。
- 新增源码：`Assets/_Game/Tests/PlayMode/PlayerLocomotionTests.UiDelivery.cs`；截图工具：`UiEvidenceCapture.cs`；主菜单原 Capture 入口共用该工具。构建入口：`Assets/_Game/Editor/FirstDeliveryBuild.cs`。

### 三种尺寸的检查

分别在 1280×720、1920×1080、2560×1440 下运行同一完整流程；每个尺寸检查并截图九种状态。PNG 文件头尺寸与目录标识一致，共 27 张。

| 检查步骤 | 预期 | 实际 |
|---|---|---|
| 主菜单 → 操作说明 → 设置 | 页面可返回；滑条接收指针拖动；显示预览可回退 | 三种尺寸均通过 UI 输入模块点击与拖动，回退后设置值恢复 |
| 全部九种状态 | 活跃文字/控件在画面内，文字高度不溢出，字体包含所需字符；控件中心射线命中自身 | 三种尺寸均通过，27 张截图已生成 |
| 开始练习 → 锁定/蓄力 → 轻击取消闪避 | HUD 对应锁定目标、蓄力进度和有限续势 | 三种尺寸均通过，渲染不改变续势固定期限 |
| 暂停 → 设置 → R → 返回/继续 | 游戏计时和续势期限保持，R 不穿透设置 | 三种尺寸均通过，退出设置后按继续恢复 |
| 统一伤害致死 → 死亡页 → 点击重开 → 返回主菜单 | 重开恢复状态，无重复 EventSystem 或残留暂停 | 三种尺寸均通过；原 UI5 的真实敌人致死测试也在全量回归中通过 |

截图位置为 `Evidence/Menu-UI6-Editor-2026-11-17/Layout/{宽}x{高}/`。已逐张视觉抽查九张代表图：720p 的 MainMenu、Controls、MainSettings；1080p 的 LockAndCharge、Continuation；1440p 的 Pause、PauseSettings、DisplayConfirmation、Death。未见文字越界、按钮重叠或 HUD 穿透菜单；720p 正文较小，文字锐度与系统字体/DPI 的最终表现仍需实际 Player 人工确认。

代表证据：[720p 主菜单](Evidence/Menu-UI6-Editor-2026-11-17/Layout/1280x720/MainMenu.png)、[1080p 锁定/蓄力](Evidence/Menu-UI6-Editor-2026-11-17/Layout/1920x1080/LockAndCharge.png)、[1080p 续势](Evidence/Menu-UI6-Editor-2026-11-17/Layout/1920x1080/Continuation.png)、[1440p 死亡](Evidence/Menu-UI6-Editor-2026-11-17/Layout/2560x1440/Death.png)。

这些检查临时设置相机 RenderTexture 和 Canvas 缩放，并在测试结束恢复；没有改变桌面分辨率。设置页显示的 1920×1080 是设置值，并非该张离屏图尺寸。布局测试为稳定截图临时禁用中央敌人攻击，不能将其当成实际对战或性能测量；对战由其余回归覆盖。未验证非 16:9、操作系统缩放、跨机器字体或真实窗口显示切换。

### Windows 构建与静态产物

执行 `UnityARPG.Editor.FirstDeliveryBuild.BuildMenuWindows`，使用 `-batchmode -nographics -quit`；构建日志 `Logs/Menu-UI6-Build.log`，归档 [JSON 报告](Evidence/Menu-UI6-Build-2026-11-17.json)。

- 结果：**Succeeded，0 错误、1 警告，Unity 退出 0**；目标 StandaloneWindows64，Mono，Development=true。
- 输出：[UnityARPG.exe](../Builds/Windows/UnityARPG-20261117-061902-055/UnityARPG.exe)，完整包目录 `Builds/Windows/UnityARPG-20261117-061902-055`。报告大小 171645807 字节、构建阶段耗时 21.2474512 秒；这不是运行帧率。
- GUID `af8985c727554e17a36959274e44b79c`，与 `UnityARPG_Data/boot.config` 一致。报告场景顺序为 MainMenu → CombatSandbox；globalgamemanagers 可找到两条场景路径，level0、level1 均存在。
- EXE、UnityPlayer.dll、Mono 的 mono-2.0-bdwgc.dll 原生 PE machine 均为 `0x8664`；UnityARPG.Runtime.dll 存在，未打入 UnityARPG 的测试/Editor 程序集或 NUnit。托管 DLL 的 PE machine 与原生 x64 判据分别解释。
- 唯一构建警告来自 Unity Services Core：工程未关联云项目 ID。本项目当前离线流程不调用这些云服务，本轮未修改云配置。
- 构建前菜单、设置、HUD、死亡及续势配置校验通过；构建没有执行安装、改动全局 Build Settings 或覆盖旧包。

| 关键文件 | 字节数 | SHA-256 |
|---|---:|---|
| UnityARPG.exe | 667136 | `30d4b41a85303abf83c686f06b75ab1681471c79b9dc7fe530ead09099fdf63d` |
| UnityARPG_Data/Managed/UnityARPG.Runtime.dll | 97792 | `e4170e3dcb789ba096b8a430ee8484f995ffaa43272373e451ba89be3efbddfa` |
| UnityARPG_Data/globalgamemanagers | 241892 | `eafb761385ae6c6bc69bf47c1d8f178384ddb811e5e0fa40d464dff0cd2eca92` |
| UnityARPG_Data/level0 | 41856 | `6dffe16ca972fa4e5242a7251db36c27f9778a5cc7304c03dec41e19340590c2` |
| UnityARPG_Data/level1 | 74972 | `423b879f10909c27f849745561687dd6033b6a2a2f0a49cd2f73b0f7af6f14b1` |

EXE 启动器哈希与旧 4E1 包相同，不能单凭它识别玩法版本；应联合 GUID、运行时程序集和场景数据核对。分发需复制整个输出目录。历史包保留；旧 3D2 的独立运行结论不适用于 UI6。

### 资源保护、未验证项与停止点

相对开工时 287 个 Assets/Packages/ProjectSettings 文件，只修改 FirstDeliveryBuild、MainMenuTests、UiEvidenceCapture 三份既有 C#；新增 UiDelivery 测试分部及 Unity 生成的 meta，共 289。运行时行为代码、场景、Prefab、Input Actions、配置、所有既有 meta、Packages、ProjectSettings 及 AGENTS.md 保持不变，无资源删除或 Git 提交。所有既有 Evidence 文件哈希不变；本次截图统一写入 UI6 根目录，历史路径覆盖问题已在工具中解决。

**本段没有启动独立 Windows 程序。** Windows 窗口/全屏与回退、进程重启后的设置保存、菜单退出、实体键鼠、操作系统焦点、实机帧率和原 4E2 取消/续势诊断均未验收。193 项通过和 27 张离屏图不替代这些结论。

下一段 UI7 按以下步骤执行并停止，必要时继续细分：

1. 以最终包 GUID 为基准启动主菜单，验证开始练习、Esc 暂停/继续、设置应用与回退、返回主菜单，以及 HUD 与死亡重开；检查正常退出并留真实截图/日志。
2. 验证窗口与无边框显示、15 秒确认/超时回退、切窗焦点和进程重启保存；实体键鼠/手感按实际操作或用户反馈单独记录。
3. 补齐原 4E2 的后摇取消、有限续势、中断和恢复诊断。如扩展运行诊断代码，需要新构建；运行证据关联新 GUID，保留本次包与记录。
4. 在最终 Player 测量约定的 30/60/120 FPS 条件及真实帧率/运动结果。记录设备、场景、采样条件和限制；1080p/60 FPS 仍为目标，不预填通过。

## 2026-11-17–18：UI7 独立运行、取消/续势与菜单交付

### 范围与环境

用户追加授权后连续完成 UI7，包含原 4E2。Unity 6000.3.24f1、Windows64 Mono 开发版、PC 质量、D3D11；设备 i7-12650H、RTX 4060 Laptop GPU、内存 16088 MB、显存 7956 MB。正式采样为 1920×1080 窗口、VSync=0、Time.captureDeltaTime=0、timeScale=1，分别请求 30/60/120 FPS。合成输入、焦点回调和真实图形运行；不是实体键鼠验收。

Editor 回归 [XML](Evidence/Menu-UI7-PlayMode-2026-11-17.xml)：193/193 通过，0 失败/跳过，112.6740484 秒，进程退出 0。后续三处诊断补充/修正由最终构建编译和实际 Player 验证；没有重复声明一轮未执行的 Editor 回归。

### 失败与复测

| 轮次 | 构建 GUID | 实际结果与修正 |
|---|---|---|
| 首轮 | 7e4504fbba024fda9ab10a551dcf7685 | 主菜单截图空引用，退出 1。原工具仅用 Camera.main，菜单相机无 MainCamera 标签；改为可回退查找实际相机 |
| 第二轮 | 424f9f70f3264642a2098d7ebb996dd6 | 显示切换/回退和进入练习场已通过，EventSystem 数量检查失败，退出 1。战斗中事件系统按设计停用，改为统计含停用对象 |
| 最终主流程 | 7d757d93bebd42d48c708d8fcf595894 | 311 条检查通过，errors 为空，菜单退出码 0 |
| 最终独立重启 | 同上 | 6 条检查通过，确认设置读回与恢复，菜单退出码 0 |

失败证据：[首轮 PlayerRun](Evidence/Menu-UI7-Player-2026-11-17/PlayerRun.json)、[第二轮 PlayerRun](Evidence/Menu-UI7-Player-Retry-2026-11-18/PlayerRun.json)，对应 [首轮构建](Evidence/Menu-UI7-InitialBuild-2026-11-17.json)、[第二轮构建](Evidence/Menu-UI7-SecondBuild-2026-11-18.json)。失败阶段均恢复原设置，未覆盖这些记录。

### 最终版本与运行覆盖

[最终构建](Evidence/Menu-UI7-Build-2026-11-18.json)：Succeeded、0 错误/1 条未关联 Unity 云项目 ID 警告，14.9025165 秒，171669671 字节。输出 [UnityARPG.exe](../Builds/Windows/UnityARPG-20261117-160233-285/UnityARPG.exe)，MainMenu → CombatSandbox。EXE、UnityPlayer.dll、Mono 原生库均为 PE x64，运行时程序集及两场景存在，没有测试/Editor/NUnit 程序集；boot.config 与两个 PlayerRun 的 GUID 一致。

主要实现为 FirstDeliveryValidation.Menu.cs、既有 FirstDeliveryValidation.cs 与 FirstDeliveryBuild.cs；普通启动不带诊断参数，诊断不会创建。完整测试命令以新 EXE 传入 `-batchmode -force-d3d11 -screen-fullscreen 0 -screen-width 1920 -screen-height 1080 -unityarpg-validate-menu -validationOutput <新证据目录> -logFile <日志>`。设置重启另加 `-preferencesBackup <首轮 PreferencesBackup.json>`，必须完成第二进程以恢复原设置。

- [主流程 PlayerRun](Evidence/Menu-UI7-Player-Final-2026-11-18/PlayerRun.json)：开始 UTC 2026-11-17 16:03:23（北京时间 11-18 00:03:23）。菜单说明/Esc 返回、显示预览/超时回退、分辨率改变、开始练习、暂停/设置/继续、R 隔离、返回主菜单和再次进入、真实敌人致死、死亡页 Esc/焦点回调、死亡按钮重开、设置保存、主菜单退出均通过；12 次 R 重置恢复验证通过。
- [独立重启 PlayerRun](Evidence/Menu-UI7-Restart-2026-11-18/PlayerRun.json)：开始 UTC 16:06:31，加载前次菜单保存的约 2.45 倍灵敏度，然后恢复测试前状态（原项目设置键不存在）。保留其他偏好；Application.quitting 回调和外层退出码共同验证正常退出。
- 原 4E2：三档请求帧率下，轻击后摇合法取消、保留第二击、重新点击续接、实际伤害 10+12、过期回首段、连续闪避不刷新期限通过。60 FPS 段另检查暂停设置不耗尽/延长期限；真实敌人命中前无敌窗口有效，结束后扣血/硬直并清续势，恢复从首段反击；失焦回调清理与重新捕获通过。
- 原基础攻击与攻防诊断也重新运行：每档三轻击加普通/强化重击共五次命中、98 点伤害；闪避反击后撤离玩家保持满血、敌人受伤 10 点、后撤 3 米。实际敌人连续致死、目标死亡解锁和 R 恢复均通过。

### 实际帧率及位移

| 请求 FPS | 步行实测 FPS | 奔跑实测 FPS | 基础攻击实测 FPS | 实际攻防实测 FPS |
|---:|---:|---:|---:|---:|
| 30 | 30.001 | 30.009 | 29.981 | 29.984 |
| 60 | 59.965 | 59.985 | 59.966 | 59.982 |
| 120 | 119.910 | 119.957 | 119.859 | 119.823 |

步行/奔跑各采样约 2 秒、无水平碰撞；按各自实际游戏时间折算两秒位移，三档均为 7.000000／11.000000 米，记录精度内跨档差为 0%，满足不超过 5% 的目标。原始距离和时间保存在 JSON，不用帧率请求值代替测量。

基础攻击每档约 5.36–5.67 秒，实际攻防每档约 2.97–3.07 秒；攻防最大单帧分别约 33.715／16.837／8.857 ms。截图读回/编码在样本外，续势诊断不计作新帧率样本。仅灰盒、小规模、短时运行，不据此宣称长期稳定 60 FPS 或最终美术性能达标。

### 证据、资源与人工验收

最终主流程 14 张 PNG、重启 1 张，均为实际 Player 相机输出。已查看 [主菜单](Evidence/Menu-UI7-Player-Final-2026-11-18/MainMenu.png)、[暂停](Evidence/Menu-UI7-Player-Final-2026-11-18/Pause.png)、[锁定/蓄力 HUD](Evidence/Menu-UI7-Player-Final-2026-11-18/LockAndCharge.png)、[续势](Evidence/Menu-UI7-Player-Final-2026-11-18/Continuation.png)、[死亡页](Evidence/Menu-UI7-Player-Final-2026-11-18/DeathMenu.png)，文字与按钮完整、HUD 在菜单下隐藏。没有合成证据，图片不是桌面窗口截图。

UI7 相对 289 个基线工程资源仅改构建/诊断两文件，新增诊断分部及 meta，共 291；场景、Prefab、玩法配置、已有 meta、Packages、ProjectSettings 和全部历史 Evidence 哈希不变。没有 Git 提交或删除。

最终包关键 SHA-256：Runtime.dll 为 `266de5a8181b2d3f812631edac2904b43fabeb8ad454ef6357e6837fc86792a8`；globalgamemanagers 为 `0839157c6bbf2d9e20abf76689a5d47bc0e99cfd48a9c9f1c527dd8ba5514d0a`。两场景数据哈希与 UI6 相同，证明未为诊断改动序列化场景。EXE 启动器哈希仍与旧版本一致，不单独用它识别版本。

**自动化交付验证已完成，人工验收待反馈**：

1. 直接打开最新 EXE，不带诊断参数；开始练习，体验移动/锁定/攻击/闪避与续势节奏。
2. 用真实鼠标与方向键/Enter 操作菜单，检查 Esc、暂停设置、死亡重开、R、返回和各退出入口。
3. 实际 Alt+Tab、切换显示模式与分辨率、15 秒确认/回退；检查系统 DPI、不同显示器和本机中文清晰度。
4. 主菜单退出已经自动验证；暂停/死亡页退出按钮未分别结束独立进程，仍列人工检查。长时间性能、实体输入延迟与手感也未验收。

本轮在 UI7 停止，不自动进入战意与架势。原 4E2 的独立运行自动化义务已完成，保留上述人工项目。

## 2026-12-01：G1a 按键提示基础（首次验证受阻，历史记录）

### 本次实际执行

1. 检查工作区 Git 状态，仍为未提交工程；没有创建提交。核对 PlayerInputReader、MainMenuController、CombatHudController、PauseMenuController 与既有测试/资源引用。
2. 尝试既定 Unity 6000.3.24f1 完整 Play Mode 回归，指定新的 Common-G1a 日志、结果和截图目录。Unity 退出 **198**，原日志 `Logs/Common-G1a-Tests.log` 明确记录 `No valid Unity Editor license found. Please activate your license.`。尚未导入新增源码/生成 meta，未产生本轮测试通过结果或运行截图。
3. 以 `Library/Bee/artifacts/1900b0aE.dag` 既有编译响应参数和本机 Unity/API 引用为基础，在 `Logs/G1aCompiler` 生成独立 Runtime、PlayModeTests 响应文件；补入新增源码，输出 DLL/ref.dll 全部位于该目录，没有覆盖 Unity 缓存或历史构建。
4. 用 Unity 随附 `NetCoreRuntime/dotnet.exe` 调用 `DotNetSdkRoslyn/csc.dll`，Runtime 和 Tests 最终均 **退出 0、无编译诊断**。首轮出现的 CS0252 已通过显式引用比较修正，再次编译确认消失。这是静态 C# 编译，**不是 Editor 导入、Play Mode 或新 Windows 构建**。

### 新增待执行用例

| 用例 | 预期 |
|---|---|
| RuntimeBindingLabelsFollowActualInputWithoutChangingSharedAsset | 覆盖 Shift → F 后 HUD 与真实闪避输入一致；旧键失效，恢复后提示还原，共享资产不变 |
| DeathHintUsesRuntimeResetBindingAndRefreshesAfterReenable | 停用期间改重开键为 T，再启用后死亡提示显示 T；R 不重开，T 重开；新场景恢复默认 R |
| HelpRefreshesBindingsOnAnIsolatedInputCopy | 主菜单操作说明随隔离输入副本覆盖和恢复刷新，不污染共享源 |
| BindingLabelsIncludeAlternativesAndRespectRemovedBindings | 多个鼠标备选均显示，覆盖/清空后显示新键或“未绑定” |
| MovementCompositeLabelUsesOverriddenDirectionKeys | 方向组合提示反映实际方向覆盖，无旧 W 或原始 2DVector 名称 |

本轮五项及原 193 项均未运行；193/193 和 Player 311+6 是 UI7 历史结果，不能作为 G1a 通过数。

### 恢复与待办

- 在 Unity Hub → 设置 → Licenses 恢复/激活 Editor 许可证，再用 Unity 6000.3.24f1 打开 `E:/UnityProjects/ACT`，等待导入。由 Editor 自动生成 InputBindingLabels.cs 与 PlayerLocomotionTests.BindingLabels.cs 的 meta；不要手工填造导入结果。
- 打开 Window → General → Test Runner，选择 PlayMode 执行全部测试；或重跑本轮批处理命令，使用新的日志/证据路径，保留许可证失败日志。
- 检查操作说明、HUD 和死亡页中文提示，运行覆盖/恢复/禁用再启用/切场测试；只有实际通过后再更新 G1a 状态。未来自定义长键名的布局和改键持久化由 G1b 负责。
- 本轮没有新增 Windows 构建、实体键鼠测试、截图或性能数据；默认按键、场景、配置与既有资源引用保持。G1a 代码准备完成、验证未完成，许可证问题已向用户提出。

### 2026-12-01：收到“继续下一步”后的复测

重新执行 Unity 6000.3.24f1 的完整 Play Mode 命令，日志单独保存为 [Common-G1a-Retry-Tests.log](../Logs/Common-G1a-Retry-Tests.log)，保留首次失败日志。进程仍退出 **198**，明确提示无有效 Unity Editor 许可证；没有产生本次 XML 测试结果，导入/新增 meta/运行验证仍未完成。退出后没有残留 Unity 进程。本次未修改功能代码或启动 G1b。

当前需要用户在 Unity Hub → 设置 → Licenses 恢复/激活许可证，之后才能继续 G1a 的 Unity 验证。独立 C# 编译通过仅沿用前次已记录结果，未将它换算为任何 Play Mode 通过项。

### 2026-12-01：许可证恢复后的验证（G1a 自动化通过）

**环境与步骤**：用户回复“已恢复”后，使用 Windows 本机 Unity 6000.3.24f1，现有包版本不变，执行 `-batchmode -projectPath E:/UnityProjects/ACT -runTests -testPlatform PlayMode`。指定新的 `-uiEvidenceRoot` 为 `Docs/Evidence/Common-G1a-Resumed-Editor-2026-12-01`，日志为 `Logs/Common-G1a-Resumed-Tests.log`，结果为 `Logs/Common-G1a-Resumed-Tests.xml`；未使用无图形模式或提前退出参数。此前两次许可证失败日志保留。

**实际结果**：Unity 完成导入/编译并自动生成 InputBindingLabels.cs、PlayerLocomotionTests.BindingLabels.cs 的 meta。完整 **198/198 通过，0 失败、0 跳过，进程退出 0**；测试运行耗时 **106.3744817 秒**。原始结果归档为 [Common-G1a-PlayMode-2026-12-01.xml](Evidence/Common-G1a-PlayMode-2026-12-01.xml)。日志中首次 Bee ExitCode 4 对应重建编译依赖图、要求追加执行，随后编译退出 0；未出现 C# 编译错误。Cinemachine 的 HDRP 示例引用无目标程序集提示仍在，当前 URP 导入及测试未受阻，本次未修改第三方包。

| 新增用例 | 实际结果 |
|---|---|
| RuntimeBindingLabelsFollowActualInputWithoutChangingSharedAsset | 通过：覆盖 Shift → F 后 HUD 与输入一致，旧键不触发，恢复默认后还原，共享源不变 |
| DeathHintUsesRuntimeResetBindingAndRefreshesAfterReenable | 通过：停用期间改 T，再启用后提示更新；R 不重开、T 重开，新场景恢复 R |
| HelpRefreshesBindingsOnAnIsolatedInputCopy | 通过：主菜单隔离副本的覆盖和恢复均刷新，源资产不变 |
| BindingLabelsIncludeAlternativesAndRespectRemovedBindings | 通过：鼠标多个备选、覆盖、清空及空动作正确显示 |
| MovementCompositeLabelUsesOverriddenDirectionKeys | 通过：方向组合显示实际覆盖，全部移除后为未绑定 |

**画面与资源核对**：测试输出 37 张真实 Editor 渲染 PNG，其中 27 张来自 1280×720、1920×1080、2560×1440 的既有布局回归。已逐张查看本轮 1080p [操作说明](Evidence/Common-G1a-Resumed-Editor-2026-12-01/Layout/1920x1080/Controls.png)、[锁定/蓄力 HUD](Evidence/Common-G1a-Resumed-Editor-2026-12-01/Layout/1920x1080/LockAndCharge.png)、[死亡页](Evidence/Common-G1a-Resumed-Editor-2026-12-01/Layout/1920x1080/Death.png)，默认中文提示显示完整。其他图片未逐张人工查看；这些不是桌面窗口截图，也没有截图展示 F/T 覆盖，覆盖行为以用例断言为证据。

相对本次恢复验证前的基线，Assets/Packages/ProjectSettings 仅新增两份 meta，既有文件无改动或删除；工程资源文件共 295 个。历史 Evidence 哈希不变，本轮输出使用独立目录；源码未因本次复测追加修改，没有 Git 提交。

**结论与未验证项**：G1a 开发与自动化验证完成，本段停止等待验收。没有新 Windows 构建/运行或性能测量，旧 UI7 包不包含 G1a；实体键鼠、系统焦点、DPI、长时间体验继续待人工验收。可用 Editor 打开 MainMenu，进入 Play Mode 检查操作说明、战斗 HUD 和死亡重开提示；当前游戏内仍无改键界面。下一步 G1b 负责改键交互、冲突提示、取消、恢复默认与本机保存，并验证自定义长键名布局和跨场景/跨进程覆盖恢复。

## 2026-12-01：G1b1 改键数据与恢复

### 环境、执行及复测

Windows 本机，Unity 6000.3.24f1，Input System 1.20.0，其他包不变。批处理以图形模式运行全部 PlayMode：`-batchmode -projectPath E:/UnityProjects/ACT -runTests -testPlatform PlayMode`，分别指定 Common-G1b1 与 Common-G1b1-Final 的日志/XML/截图路径，不覆盖历史证据。新增四份脚本的 meta 均由 Editor 导入生成，未手写场景或默认绑定。

首轮 [Common-G1b1-First-PlayMode-2026-12-01.xml](Evidence/Common-G1b1-First-PlayMode-2026-12-01.xml)：**223/225 通过，2 失败，退出 2**，117.9508509 秒。失败一为用例使用了不存在的 rightControl 别名；查询已安装包后用 AltGr → rightAlt 验证真实别名归一和冲突。失败二为第二次载入菜单后的合成鼠标点击没有打开操作说明，随后点 BackToMain 命中 QuitGame；首轮 SavedControls.png 实为主菜单，不作为说明页完成证据。复测用键盘从首按钮重新打开说明，增加面板可见断言后继续鼠标返回/开始。重复载入后同位置鼠标路径尚未单独定位，列入 G1b2，未将替换导航方式记为该路径已修复。

最终 [Common-G1b1-Final-PlayMode-2026-12-01.xml](Evidence/Common-G1b1-Final-PlayMode-2026-12-01.xml)：**225/225 通过，0 失败、0 跳过，进程退出 0**，117.5795945 秒。相对 G1a 增加 27 项：23 项数据校验、4 项集成；G1a 操作说明用例改为验证菜单实际持有的副本，保留修改、恢复、源资产不变断言。

### 实际覆盖

| 检查 | 预期及实际结果 |
|---|---|
| 草稿与取消 | 编辑草稿不改变运行资产或偏好；新草稿仍读已保存值，通过 |
| 有效路径与冲突 | 拒绝占用键、Esc、空路径、通配符、未知键、滚轮/delta/手柄；真实别名归一，方向冲突及鼠标限制，通过 |
| 保存与默认 | 仅保存 ID/path 覆盖；重新读取保留修改；默认先留草稿，应用后删除本功能保存键，其他设置键不变，通过 |
| 异常保存数据 | 非 JSON、错误版本、未知/重复 ID、冲突、保留键、空结构、超长数据整组回默认且不重写原值，通过 |
| 旧草稿与启停 | 过期草稿拒绝覆盖新保存；应用保留动作原有启停，Esc/Look/Capture 与共享资产不变，通过 |
| 暂停中应用 | 不恢复 Gameplay，不推进已暂停攻击；恢复后 Shift/W 失效、F 闪避/I 移动生效，恢复默认生效，通过 |
| 按住攻击与回焦 | F/G 攻击键按住时从菜单继续不误出招；释放再按有效，回焦捕获点击不攻击，通过 |
| 死亡与重开 | 停用期间保存、再启用补读；提示 T，R 无效、T 重开；新场景仍读 F/T，通过 |
| 菜单与新角色 | 保存后操作说明同步，菜单重新启用/载入与进入练习后均读保存值，共享源不变，通过 |

所有输入为合成设备/显式焦点回调。测试通过 BindingPreferenceScope 临时隔离 `UnityARPG.Bindings.v1`，结束恢复原值；测试不会把 F/G/I/T 改成项目默认键位。异常存储用例会返回可供未来页面展示的 LoadError，当前尚无改键页面。

### 证据、资源及限制

最终截图根目录 `Docs/Evidence/Common-G1b1-Final-Editor-2026-12-01` 共 40 张，含既有三种尺寸布局 27 张及新增改键提示 3 张。已查看 [保存后操作说明](Evidence/Common-G1b1-Final-Editor-2026-12-01/Bindings/SavedControls.png)、[F 闪避 HUD](Evidence/Common-G1b1-Final-Editor-2026-12-01/Bindings/SavedHud.png)、[T 死亡重开](Evidence/Common-G1b1-Final-Editor-2026-12-01/Bindings/SavedDeath.png)，文字完整；其余图片未逐张人工查看。均为真实 Editor 离屏渲染，不是桌面截图。

哈希核对：新增 BindingSettingsDraft、BindingPreferences、BindingPreferencesTests、PlayerLocomotionTests.BindingPreferences 及其 meta；修改 PlayerInputReader、MainMenuController、MainMenuTests、PlayerLocomotionTests 四文件。资源总数 295 → 303。场景、Prefab、Input Actions、已有 meta、Packages、ProjectSettings 和历史 Evidence 保持，无删除/提交。

**G1b1 开发与自动化验证完成，按段停止。** 本轮没有新 Windows 包、跨进程保存读取或性能数据；完整改键页面、捕获/取消/失焦交互、长键名布局，以及上述重复载入鼠标路径留 G1b2。旧 UI7 包不含 G1a/G1b1。现在可以在 Test Runner → PlayMode 运行上述测试及原回归；游戏内暂时没有改键入口，不需用户手改 PlayerPrefs。实体键鼠、DPI、系统切窗和长期体验仍待最终人工验收。

## 2026-12-01：G1b2 改键页面、捕获与布局

### 环境与安装

Windows 本机，Unity 6000.3.24f1，原 URP/Input System/Cinemachine/Test Framework 版本不变。执行 `UnityARPG.Editor.BindingSettingsSetup.InstallAndValidate`，通过 Editor API 添加两场景的页面与引用、保存、重载验证，退出 0；重复执行同入口校验通过，已有页面不重新创建或写入。日志为 `Logs/Common-G1b2-Install.log`、`Logs/Common-G1b2-RepeatInstall.log`。新增四份脚本的 meta 由 Unity 生成。

### 鼠标遗留问题复现与修复

新增 SamePointerHelpWorksAfterRepeatedMenuReload，连续重载菜单、在同一鼠标位置点击操作说明。[修复前结果](Evidence/Common-G1b2-Pointer-Before-2026-12-01.xml) 为 **0/1，退出 2**；第二次载入失败时 UI 模块已启用，Point=(0,0)，Mouse=(145.11,223.27)。因此不是只缺少面板可见断言，UI 的 PassThrough Point 未收到未移动鼠标的初始位置。

MenuResources 在自身 Point 动作副本启用 wantsInitialStateCheck 后，该三次重载用例通过；G1b1 的保存/重新载入用例也恢复鼠标打开操作说明并通过。没有改成程序直接调用按钮或强行挪动鼠标来绕开失败，G1b1 的该遗留项在本段关闭。

### 完整回归结果

均使用带图形设备的 `-batchmode -runTests -testPlatform PlayMode`，每次指定独立日志、XML 与 `-uiEvidenceRoot`，保留早期证据：

| 运行 | 结果 | 时长 |
|---|---|---|
| [首轮完整](Evidence/Common-G1b2-PlayMode-2026-12-01.xml) | 235/235，0 失败/跳过，退出 0 | 117.980746 秒 |
| [最终完整](Evidence/Common-G1b2-Final-PlayMode-2026-12-01.xml) | 236/236，0 失败/跳过，退出 0 | 120.3781885 秒 |

最终比 G1b1 增加 11 项用例：五项主菜单交互（草稿/应用、冲突/默认、Enter/鼠标捕获、焦点/超时/禁用、重复鼠标载入），两项暂停/死亡集成，三种尺寸布局，以及一项跨三种尺寸的较长键名页面/HUD/说明验证。新增用例均实际执行，没有跳过或把旧 Windows 数据混作本轮结果。

| 路径 | 实际检查及结论 |
|---|---|
| 编辑、返回、应用 | 捕获 F 修改闪避草稿，未应用不写入；返回再开恢复保存值，应用后操作说明同步，通过 |
| 冲突与默认 | W 与向前冲突，保留原键并提示；恢复默认先留草稿，返回不保存，应用后恢复，通过 |
| 旧输入与按钮类型 | 按住 Enter 打开时等待释放，之后采集 I；鼠标移动被忽略，侧键可捕获；新键未释放时 UI 继续屏蔽，通过 |
| Esc、失焦、超时 | 捕获中 Esc 仅取消本次改键、不同时退出页面；失焦取消，回焦等旧键释放；测试缩短超时时间验证返回，通过 |
| 暂停与死亡 | 暂停中应用 F 不恢复战斗；返回后 Shift 无效、F 闪避有效，无攻击穿透；死亡终止捕获、丢弃草稿，R 可正常重开，通过 |
| 布局与提示 | 1280×720、1920×1080、2560×1440 下两菜单页面、鼠标侧键、冲突提示及代表性长键名，通过文字高度、字形、边界与射线命中检查 |

较长键名用例配置 Print Screen、Numpad Divide/Multiply/Enter、Page Down，检查改键页、HUD 和操作说明。测试使用合成键鼠及显式焦点回调，本功能偏好由作用域备份/恢复；没有永久改成这些示例键位。

### 证据与资源审计

首轮 54 张图、最终 63 张图各存独立目录；最终目录为 `Docs/Evidence/Common-G1b2-Final-Editor-2026-12-01`，全部是真实 Editor 离屏渲染。已查看 [1080p 长键名页面](Evidence/Common-G1b2-Final-Editor-2026-12-01/BindingLongLayout/1920x1080/Page.png)、[720p 侧键和冲突](Evidence/Common-G1b2-Final-Editor-2026-12-01/BindingLayout/1280x720/Conflict.png)、[720p 长键名 HUD](Evidence/Common-G1b2-Final-Editor-2026-12-01/BindingLongLayout/1280x720/Hud.png) 及首轮保存页，文字完整；没有逐张人工查看全部截图，也不把离屏图当成桌面截图。

新增 BindingSettingsPanel、BindingSettingsSetup、MainMenuTests.BindingSettings、PlayerLocomotionTests.BindingSettings 及 meta；资源数 303 → 311。既有修改为两场景、SettingsPanel/MainMenuController/PauseMenuController/MenuResources、InputBindingLabels、FirstDeliveryBuild、MainMenuTests。Prefab、默认 Input Actions、Packages、ProjectSettings、已有 meta、历史 Evidence 哈希不变，无删除/提交。

两场景分别新增 277 个序列化对象，既有对象无删除。实际接线改变各场景 SettingsPanel 的子节点及两个引用字段；另外 Unity 保存规范化了 11 个旧 Label 的 anchoredPosition.y（-0 → 0），两个 BestFit 关闭标题的 MaxSize（40 → 当前字号 64）。将这两个单字段变化反向代入新对象文本即可匹配旧对象 SHA-256，确认不是未知布局或战斗字段变化；未手改 YAML 恢复无影响的序列化差异。

### 用户验收与未验证项

1. 在 Editor 打开 MainMenu 并进入 Play Mode，选择“设置 → 按键设置”；选择闪避，松开旧键后按 F，应用，进入练习确认 F 与 HUD 一致。
2. 暂停后进入同一页面，试选已占用键查看冲突；捕获中按 Esc、切出窗口，确认取消且不误触菜单。返回未保存时应丢弃草稿，恢复默认后点击应用。
3. 检查真实鼠标侧键、方向键/Enter 导航、系统 DPI 和实体切窗手感；可正常关闭/重开 Editor 核对本机保存，但收到实际反馈前不填写通过。

**G1b2 开发及 Editor 自动化验证完成，本段停止。** 新进程持久化、真实键鼠/焦点、DPI、Windows 新包和长期性能未在本轮执行；旧 UI7 EXE 不包含通用 G1 改动。没有性能改善或帧率达标结论。下一步 G2 共用场景加载、重复操作控制与失败提示，具体战斗规则仍待讨论。

## 2026-12-01：G2 场景流程与请求失败恢复

### 环境及真实结果

本机 Windows，Unity 6000.3.24f1，现有包版本不变。带图形设备批处理运行完整 PlayMode，分别指定日志、XML 和 `-uiEvidenceRoot`。未新增序列化字段或修改场景，四份新脚本及 Core 目录的 meta 由 Editor 导入生成。

| 运行 | 实际结果 | 时长 |
|---|---|---|
| [首轮完整](Evidence/Common-G2-First-PlayMode-2026-12-01.xml) | 244/247，3 失败、0 跳过，退出 2 | 121.8882436 秒 |
| [最终完整](Evidence/Common-G2-Final-PlayMode-2026-12-01.xml) | 247/247，0 失败/跳过，退出 0 | 123.170924 秒 |

首轮三项失败均在新增测试查找重置组件时发生空引用。HealthSetup 将 CombatSandboxReset 创建为独立根对象，测试却从玩家 GetComponent；改为查找场景组件后完整复测通过。没有为通过测试改变组件归属或玩法代码。日志保留为 `Logs/Common-G2-PlayMode.log` 和 `Logs/Common-G2-Final-PlayMode.log`。

### 新增覆盖与结论

新增 11 项用例，含 5 项加载入口边界、2 项主菜单集成和 4 项暂停/死亡/快捷重开集成。按键使用合成设备，焦点为显式回调；所有失败模式只替换加载边界委托，结束恢复，不修改 Build Settings 或游戏资源。成功切场使用真实 SceneManager.LoadSceneAsync；延后激活仅用于稳定观察加载中状态。

| 步骤与预期 | 实际结果 |
|---|---|
| 空路径/无效场景及不可加载、空操作、同步异常；拒绝后应释放请求锁，允许重试 | 通过；连续失败不会残留 IsLoading |
| 主菜单模拟三类失败；按钮保持可用，可打开说明并返回；恢复真实入口后开始练习 | 通过；成功载入 CombatSandbox，请求状态释放 |
| 延后主菜单切场激活；再次点击/另一入口请求及失焦回焦不能重新发起或启用 UI | 通过；只申请一次操作，激活后进入练习场 |
| 暂停重开与返回均模拟失败；保持 timeScale=0、角色输入组件可用但 Gameplay 禁用；继续恢复原 0.5 倍率 | 通过；源场景和玩家保留，没有输入锁死 |
| 战斗按 R 模拟失败；打开可恢复暂停页，再次通过按钮重开 | 通过；恢复真实加载后场景重置、生命与控制恢复 |
| 死亡页重开模拟异常；死亡页及失败原因保留，随后返回主菜单 | 通过；没有恢复死亡角色 Gameplay 或留下时间暂停 |
| R 重开延后激活；显示加载提示、按钮/旧输入禁用，重复重开只申请一次 | 通过；允许激活后成功重载并恢复新场景 |

已有 236 项用例一并回归通过，含菜单正常往返、改键、设置回退、死亡重开、焦点清理、HUD、三种尺寸布局与灰盒战斗。测试沿用偏好备份/恢复机制；没有新性能采样或独立进程改键测试。

### 证据与资源核对

首轮目录 `Common-G2-Editor-2026-12-01` 保留 66 张图；最终 `Common-G2-Final-Editor-2026-12-01` 共 68 张，全部为真实 Editor 离屏渲染。已查看首轮 [主菜单失败](Evidence/Common-G2-Editor-2026-12-01/SceneFlow/MainFailure.png)、最终 [暂停失败](Evidence/Common-G2-Final-Editor-2026-12-01/SceneFlow/PauseFailure.png) 与 [重开加载](Evidence/Common-G2-Final-Editor-2026-12-01/SceneFlow/RestartLoading.png)，状态文字可读；未逐张人工检查全部图片。这些故障画面来自模拟失败输入，不代表实际安装包损坏。

相对本段开始基线，Assets/Packages/ProjectSettings 文件总数 311 → 320。新增 SceneTransition、三份测试及对应 meta、Core 目录 meta；修改 MainMenuController、PauseMenuController、CombatSandboxReset。场景、Prefab、Input Actions、已有 meta、包配置、ProjectSettings 与历史 Evidence 哈希保持，无删除或提交。

### 人工验收及限制

1. 在 Editor 打开 MainMenu 进入 Play Mode，开始练习后从暂停菜单重开、返回，再次进入；确认角色、输入、时间倍率和菜单状态正常。
2. 战斗按 R（若已改键，使用当前重开键），等待死亡后再通过死亡页重开/返回；加载中快速重复操作应只生效一次。小场景可能加载很快，提示短暂出现属于正常情况。
3. 用实体鼠标、方向键/Enter 和系统切窗检查操作；正常流程不需破坏游戏文件来制造加载失败。

**G2 开发与 Editor 自动化验证完成，本段停止。** 实体键鼠、系统焦点、DPI、新 Windows 包和长期性能未在本段验证；旧 UI7 EXE 不含通用 G1/G2。失败恢复覆盖申请前校验、空操作和同步异常，Unity 底层异步加载挂起、磁盘故障、损坏资源及超时取消未验证/未实现，不能宣称覆盖所有加载失败。下一步 G3 基础音频，具体战斗设计继续暂缓。

## 2026-12-01：G3a 菜单提示音

### 安装与环境

本机 Windows、Unity 6000.3.24f1，包版本保持。执行 `UnityARPG.Editor.MenuAudioSetup.InstallAndValidate` 生成音频并保存/重载两场景；首次编译退出 1，原因是 AudioImporter.preloadAudioData 已废弃，修正为平台采样设置字段后退出 0，重复安装校验也退出 0。日志分别为 `Logs/Common-G3a-Install.log`、`Common-G3a-Install-Retry.log`、`Common-G3a-RepeatInstall.log`。没有编辑 AudioManager 或新增依赖。

### 自动化结果

| 运行 | 实际结果 | 时长 |
|---|---|---|
| [首轮完整](Evidence/Common-G3a-First-PlayMode-2026-12-01.xml) | 251/252，1 失败、0 跳过，退出 2 | 125.1236524 秒 |
| [音频输出专项](Evidence/Common-G3a-AudioProbe-2026-12-01.xml) | 1/1，退出 0 | 1.7276846 秒 |
| [最终完整](Evidence/Common-G3a-Final-PlayMode-2026-12-01.xml) | 252/252，0 失败/跳过，退出 0 | 126.8882995 秒 |

新增 5 项集成测试，沿用合成键鼠、显式焦点回调及偏好恢复。旧 247 项完整回归通过；没有把旧 Player 验证结果混作新增音频的 Windows 验证。

| 步骤与预期 | 实际结果 |
|---|---|
| 鼠标确认、返回、Enter 确认与 Esc 返回，应选择对应短音，初始进入不自动播放 | 通过；确认与返回 AudioClip 匹配，源数据首尾归零、非空且未削波 |
| 改键捕获中的 Esc、禁用按钮、失焦点击不应产生菜单音 | 通过；捕获取消没有穿透为页面返回，回焦后新点击可播放 |
| 暂停 timeScale=0 时操作设置，应向 AudioSource 提交播放；失焦停止，继续/返回用返回音 | 通过；按钮事件中观察到 isPlaying，失焦后为 false，退出暂停不改变原控制规则 |
| 死亡前按住 Enter 不应触发提示或重开；释放后有效重开/返回允许音频响应 | 通过；故障模拟保留死亡页，正常返回销毁旧菜单音源 |
| 实际混音输出非零；连续三次菜单重载后始终一个提示组件、一个音源 | 通过；旧组件销毁、新源不自动播放，每次点击仍可提交确认音 |

### 音频数据与输出证据

原始文件由项目代码生成：确认音 PCM16、48 kHz、单声道、4320 样本（90 ms），绝对峰值 0.263916；返回音 4800 样本（100 ms），峰值 0.267181。首尾采样均为 0。测试同时读取 Unity 导入 AudioClip，确认频率、声道、有效样本和峰值范围。

首轮混音测试依赖 GetSampleCountForCaptureFrame，实际返回 0 导致断言失败；保留失败 XML。随后依据本机 API 使用 [Unity AudioRenderer](https://docs.unity.com/en-us/engine/6000.3/script-reference/unityengine/audiorenderer) 直接渲染固定 1024 帧的缓冲块，通过真实按钮提交确认音，再读取 16 个采样块。专项与最终完整均记录 **2 声道、绝对峰值 0.093308**，是 Unity 混音输出，未以源文件数据替代输出。finally 中停止录制恢复音频状态；未记录外部设备回放，也未进行人工听感验收。

两次完整回归的 `Common-G3a-Editor-2026-12-01` 与 `Common-G3a-Final-Editor-2026-12-01` 各保留 68 张真实 Editor 离屏图，来自既有界面回归，本轮未逐张查看，不用于证明有声。新功能主要证据是 XML 中的交互断言与 DSP 输出测量。

### 资源审计与人工验收

Assets/Packages/ProjectSettings 总数 320 → 333。新增 MenuAudioFeedback、MenuAudioSetup、两个 Audio 测试分部及 meta、Audio 目录 meta、两份 WAV/meta；既有修改为 MenuResources、MainMenuController、PauseMenuController、FirstDeliveryBuild 和两个菜单场景。

每场景新增音源 GameObject/Transform/AudioSource 与 MenuAudioFeedback，共 4 个序列化对象；原菜单根仅增加组件/子节点引用，无旧对象删除。另每场景 16 个已有 Label 的 anchoredPosition.y 从 -0 规范为 0、一个关闭 BestFit 的标题 MaxSize 从 40 规范为当前字号 60，按对象全文替换这一个字段即可匹配旧文本，确认无战斗对象变化。其余 287 份 Assets、2 份 Packages、25 份 ProjectSettings 与 545 份历史 Evidence 的聚合哈希保持，无删除/提交。

1. Editor 打开 MainMenu 进入 Play Mode，用鼠标和 Enter 打开说明/设置，再用返回按钮或 Esc 返回，试听两种短音；初始选中和悬停应安静。
2. 进入练习后暂停，在设置中试听；按键捕获中按 Esc 仅取消捕获，切出窗口后声音应停止，回焦不会自动补响。死亡后等旧确认键释放，再操作重开/返回。
3. 本段音量在 MainMenu 与 CombatSandbox 菜单根的 MenuAudio 子对象 AudioSource 中调整，初值 0.5；游戏内音量、静音、保存尚待 G3b。两份短音可在 Inspector 预览，设备音量与听感请以实际试听反馈为准。

**G3a 开发与 Editor 自动化验证完成，本段停止。** 实体音频设备、系统静音/切换输出、耳机/扬声器听感、真实切窗、Windows 新包及长期性能未验证；切场销毁旧音源可能截断尾音。旧 UI7 EXE 不包含本段音频，当前请在 Editor 试玩；下一步 G3b，具体战斗规则仍待讨论。

## 2026-12-19 G3b 主音量、静音与本机保存

Windows，Unity 6000.3.24f1。通过批处理执行 AudioSettingsSetup.InstallAndValidate，在 MainMenu 和 CombatSandbox 保存并重载验证引用。再以带图形设备的批处理运行完整 PlayMode，指定独立 XML 和截图目录。本轮 **256/256 通过，0 失败、0 跳过，退出 0，122.865 秒**。[结果 XML](Evidence/Audio-G3b-PlayMode-2026-12-19.xml)

| 操作 | 预期及实际结果 |
|---|---|
| 读取旧版 JSON，再分别读取 −5、0、140 音量 | 旧灵敏度 1.75 保留，缺省音量为 100%。三条记录分别归一化为 0%、0%、100%，有效零音量可读回 |
| 暂停设置应用 37%，静音后 Esc 返回；再把 18% 与显示变更一起应用并撤销 | 两次均恢复 37%，存储值与已应用值一致 |
| 暂停设置以 43% 静音保存，重读偏好，返回主菜单打开设置 | 静音持续，解除后恢复 43%。恢复默认即时预览满音量，放弃修改后回到已保存的静音 |
| 主菜单点击试听，AudioRenderer 记录满音量、25% 和静音的峰值 | 分别为 0.093308、0.023327、0.000000，符合线性音量和静音预期 |

回归后再次执行场景安装器，退出 0，两个场景的 SHA-256 均与首次安装完成后相同。安装、回归、重复安装的日志分别为 Logs/Audio-G3b-Install.log、Logs/Audio-G3b-Full.log、Logs/Audio-G3b-Repeat.log。

回归产生了三种尺寸的主菜单与暂停设置截图。实际听感、独立进程重启恢复和 Windows 新包待验收。[1280×720 设置页](Evidence/Audio-G3b-Editor-2026-12-19/Layout/1280x720/MainSettings.png) · [1920×1080 暂停设置](Evidence/Audio-G3b-Editor-2026-12-19/Layout/1920x1080/PauseSettings.png)

## 2026-12-27 C1a 首刀外部配置与重开

Windows 11，Unity 6000.3.24f1，带图形设备的批处理 PlayMode。首次用 `-testFilter AttackConfig` 运行专项。把段号映射移入 ResolveDamage 并补充日志后，以默认 PlayerAttack.json 再跑完整 PlayMode，测试结果与截图目录使用独立名称。

| 验证项目 | 步骤与预期 | 实际结果 |
|---|---|---|
| 默认和兼容 | 在独立临时路径读取缺失文件、无版本的 0、显式 null 和空对象。0 应保留，其他情况回到招式默认值 | 通过，首次缺文件有警告 |
| 无效修订 | 先载入 17.5，依次独立测试破损 JSON、未知版本、负值、NaN、超出 float 范围、字符串、重复键、拼错字段。保留原快照，再读 21 | 8 项通过，旧快照仍为 17.5，新读取得到 21 |
| 场景命中 | 仅替换加载器文件路径。R 重开读 17，本局文件改 21 后打两刀；再次 R 重开后打首刀 | 首次首刀 17，第二刀按 12 累加，重开首刀 21，绑定资产两次仍为 10。工程默认路径另由完整回归日志核对 |

[专项 XML](Evidence/Combat-C1a-Tests-2026-12-27.xml) 为 10/10，2.106 秒。[完整 XML](Evidence/Combat-C1a-Full-2026-12-27.xml) 为 266/266，129.046 秒。两轮失败和跳过均为 0，Unity 日志记录退出 0。按完整用例名与数量比对，覆盖 G3b 原 256 项和专项 10 项。日志在 Logs/Combat-C1a-Tests-2026-12-27.log 与 Logs/Combat-C1a-Full-2026-12-27.log。

Unity 批处理期间 ProjectSettings.asset 与 ShaderGraphSettings.asset 的修改时间更新。全量运行期间采样至退出后两者哈希一致，专项前缺少哈希基线，无法判定首次运行前后内容差异。此次没有手工调整设置。独立 Windows 包的外部调参、跨文件整组回退和实体操作仍待后续验证。

## 2026-12-27 C1b 三段轻击与两种突刺

Windows，Unity 6000.3.24f1，带图形设备的批处理 PlayMode。先执行 `-testFilter AttackConfig`，再以五项均为 null 的工程配置执行完整回归。覆盖文件位于测试临时路径，测试结束释放文件并恢复加载器。

| 场景 | 步骤与预期 | 实际 |
|---|---|---|
| 五招伤害隔离 | 依次配置 3、5、7、11、13。以 R 重开，模拟三连轻击、短按重击、蓄满自动突刺再松开。逐击累计应为 3、8、15、26、39 | 累计值逐次一致，共 5 次有效命中。两种突刺同为 −1 段号，分别使用正确伤害 |
| 整份回退与旧版读取 | 先载入轻二 0、普通突刺 11、蓄满 13。改动多项并将 chargedHeavy.damage 写成 −1。应保留上一次完整快照。再载入只有首刀 17 的 v1 文件 | 通过。警告定位到 chargedHeavy.damage；旧版读取首刀 17，未提供的招式恢复各自资产值 |
| 资产保护与回归 | 对比实施前后 Assets、Packages、ProjectSettings 中 343 份文件的 SHA-256，逐项核对 C1a 用例名 | 仅 PlayerAttack.json、PlayerAttackConfig.cs、PlayerAttackController.cs 与 PlayerAttackConfigTests.cs 内容变化。原 266 项全部保留，新增 2 项 |

[专项 XML](Evidence/Combat-C1b-Tests-2026-12-27.xml) 12/12，2.261 秒。[完整 XML](Evidence/Combat-C1b-Full-2026-12-27.xml) 268/268，125.198 秒。两轮均 0 失败、0 跳过，Unity 日志记录退出 0。日志为 Logs/Combat-C1b-Tests-2026-12-27.log 和 Logs/Combat-C1b-Full-2026-12-27.log。实体键鼠调参与 Windows 独立包读取仍待验收。

## 2026-12-27 C1c 攻击时序、动画及闪避取消

Windows、Unity 6000.3.24f1，批处理 PlayMode。先用 `-testFilter AttackConfig`，再以默认工程配置运行全部用例。调参测试读临时文件，模拟键鼠进入 CombatSandbox 并按 R 重开，退出用例后恢复原加载器。

| 场景 | 步骤与预期 | 实际 |
|---|---|---|
| 首刀时序与动画 | 固定 64 Hz，前摇、生效、后摇分别设为 0.375、0.25、0.5 秒。第 24 帧进入生效，第 40 帧开始后摇。三个阶段中点应对应动画 1/6、1/2、5/6 | 阶段和 Animator 采样通过。第 23 帧无命中，第 25 帧累计 19 点，整招命中一次 |
| 取消与重开 | 取消起点设为后摇的 75%。开局后将文件改为禁用取消，观察当局，再重开 | 当局第 52 帧按下未闪避，第 64 帧重新按下成功。重开后前摇恢复资产值，后摇内无法闪避取消 |
| 连段和两种突刺 | 首刀后摇延长到 0.7 秒，在原结束时刻之后缓存下一刀。分别调整轻二生效、轻三前摇、普通及蓄满突刺前摇 | 衔接成功，四个时间依次读到 0.25、0.375、0.25、0.5 秒 |
| 边界和错误恢复 | 试验最短阶段 0.01 秒、取消比例 0 与 1、仅伤害旧档、时长过小或过大、开关错型与比例越界 | 合法边界通过。旧档时序继承资产，坏字段整份回退，修复后可重读 |
| 回归与资产 | 核对 C1b 的用例全名及 Assets、Packages、ProjectSettings 的 343 份文件 SHA-256 | 保留原 268 项，新增 9 项。仅 PlayerAttack.json、AttackDefinition.cs、PlayerAttackConfig.cs、PlayerAttackController.cs、FirstDeliveryValidation.Combat.cs、PlayerAttackConfigTests.cs、PlayerLocomotionTests.Combo.cs 变化 |

[专项 XML](Evidence/Combat-C1c-Tests-2026-12-27.xml) 21/21，4.192 秒。[完整 XML](Evidence/Combat-C1c-Full-2026-12-27.xml) 277/277，126.579 秒。两轮 0 失败、0 跳过，Unity 日志记录退出 0。日志位于 Logs/Combat-C1c-Tests-2026-12-27.log 与 Logs/Combat-C1c-Full-2026-12-27.log。实体键鼠手感、Windows 包外部改值留待验收。

## 2026-12-27 C1d 闪避、续势和原地敌人配置

Windows、Unity 6000.3.24f1，批处理 PlayMode。通过测试临时文件和模拟键鼠在 CombatSandbox 中按 R 重开。精确边界用例固定游戏步长为 1/64 秒。计时使用模拟游戏时间，未测实际帧率。

| 场景 | 操作与预期 | 实际 |
|---|---|---|
| 位移、免伤、恢复与冷却 | 配置 1.5 米、位移 0.25 秒、恢复 0.125 秒、冷却 0.5 秒。第 4 帧起免伤，第 12 帧结束 | 仅第 4 至 11 帧免伤，第 4 帧实际拒绝伤害，第 16 帧结束位移并达到 1.5 米，恢复后冷却期间拒绝再次闪避 |
| 自然与闪避续势 | 设自然期限 0.625 秒、闪避期限 1.5 秒、冷却 0。开局后把两期限改为 0，连续闪避并出刀，再重开 | 当局按旧值运行，第二次闪避未改变截止点，仍接轻二。重开后自然收招清空进度，闪避续势为 0 |
| 闪避回退 | 只把移动时长缩至 0.1 秒，使继承的免伤终点越界。恢复有效文件后再填负的自然期限 | 首次回退到场景。第二次保留上一版的 2 米和 2 秒续势，修复文件后按新值生效 |
| 原地敌人 | 侦测距离 3.5 米，中心 Z 为 2，半长 Z 为 1.25。先相距 4 米再走到 3.25 米。三阶段为 0.375、0.25、0.125 秒，间隔 0.25 秒 | 远处未发动，靠近后第 24 帧进入生效，第 40 帧进入后摇。生效中点动画进度 0.5，单次伤害 17。结束后第 16 帧可再出招，重开恢复默认范围并改为 4 点伤害 |
| 敌人配置回退 | 缺失 hitCenter.z，随后提供有效版本，再把 hitHalfExtents.x 改为 0 并修改伤害，最后修复并设伤害 0 | 首次失败恢复 10 点默认伤害，第二次回退保留 0.25 秒前摇、0 间隔和实测 7 点伤害。修复后的零伤害不计命中 |

[闪避与续势专项](Evidence/Combat-C1d-Dodge-2026-12-27.xml) 66/66，28.848 秒。[敌人首轮](Evidence/Combat-C1d-Enemy-2026-12-27.xml) 50/51，测试在 Visual 上查找 Animator，场景实际组件位于 AttackPivot。改为从 EnemyAttackPresentation 所在对象取 Animator，保留场景原状。[敌人复测](Evidence/Combat-C1d-Enemy-Retest-2026-12-27.xml) 51/51，23.329 秒。两组有重叠用例。

[完整回归 XML](Evidence/Combat-C1d-Full-2026-12-27.xml) 282/282，132.455 秒，0 失败、0 跳过，日志记录退出 0。两组专项重叠 29 项。按用例全名对比 C1c，原 277 项全部保留，新增 5 项。日志位于 Logs/Combat-C1d-{Dodge、Enemy、Enemy-Retest、Full}-2026-12-27.log。

对比 Assets、Packages、ProjectSettings 下文件 SHA-256，343 份增至 357 份。原文件仅 7 份 C# 改动，新增 5 份 C#、2 份 JSON 和 Unity 导入生成的 7 份 .meta。既有场景、资产、.meta、包及项目设置内容未变。核对两个新文件的 16 个参数均为 null，场景与资产默认值匹配调参表。跨文件整组校验、Windows 独立包改值及实体手感尚未验证。

## 2026-12-27 C1e 整组校验与独立包调参（V13）

Windows、Unity 6000.3.24f1。执行 PlayMode 过滤 `AttackConfig;DodgeConfig;CombatConfigGroup` 后跑全部用例。[配置专项](Evidence/Combat-C1e-Tests-2026-12-27.xml) 28/28，14.268 秒。[完整回归](Evidence/Combat-C1e-Full-2026-12-27.xml) 284/284，137.999 秒。两轮均无失败或跳过，退出 0。对比 C1d 用例全名，保留 282 项，新增 2 项。临时目录覆盖缺失、损坏、越界、混合修订号、旧档与修复。首次失败全组继承，后续失败全组沿用上次值，同内容重开摘要一致。

[构建报告](Evidence/Combat-C1e-880b6f33ba4848f0a82e1ada47359d5a-20261227-201322-491/Combat-C1e-BuildResult.json) 记录 GUID `880b6f33ba4848f0a82e1ada47359d5a`，Windows64 Mono 开发版，MainMenu → CombatSandbox，171834760 字节，17.476 秒。0 错误，1 条 Unity Services 未关联项目 ID 警告。构建日志 Logs/Combat-C1e-Build-2026-12-27.log。与实施前比对 Assets、Packages、ProjectSettings 的文件 SHA-256，357 份增至 363 份。已有 10 份 C# 发生变化，新增 3 份 C# 和对应 .meta。场景、配置 JSON、已有 .meta、包及项目设置未变。

使用 [验证脚本](../Tools/Verify-CombatConfig.ps1) 在 Logs 下复制构建目录，通过 Direct3D11 和 RTX 4060 Laptop GPU 启动副本。模拟点击开始练习，外部脚本同步写文件，游戏确认当局版本不变后模拟 R。每局实际输入轻击并检查命中计数及伤害，同时读取闪避距离和敌人伤害。后两项的实际位移和扣血另由 PlayMode 验证。

| 步骤 | 预期 | 实测首刀伤害 / 闪避米数 / 敌人伤害 | 结果 |
|---|---|---|---|
| 开始练习 | 随包默认 | 10 / 3 / 10 | 初始摘要 fba61e58… |
| 第一次 R | 三份 revision 均为 1 | 17 / 2 / 7 | 生效 a167b9c0… |
| 第二次 R | 玩家两份改为 2，敌人仍为 1 并写入伤害 55，整组应保持 | 17 / 2 / 7 | 回退 a167b9c0…，日志列出三个修订号 |
| 第三次 R | 只修复敌人文件，整组更新 | 23 / 4 / 11 | 生效 4ee59ba1… |
| 第四次 R | 恢复原文件 | 10 / 3 / 10 | 与初始摘要相同 |

[独立程序记录](Evidence/Combat-C1e-880b6f33ba4848f0a82e1ada47359d5a-20261227-201322-491/PlayerRun.json) 共 50 项检查，4 次重开，通过并退出 0。[文件核对](Evidence/Combat-C1e-880b6f33ba4848f0a82e1ada47359d5a-20261227-201322-491/FileChecks.json) 显示 EXE、运行库 SHA-256 不变，三份 JSON 恢复后与工程源文件一致。GUID 与 boot.config、构建和运行报告一致。未重编译。日志位于 Logs/Combat-C1e-880b6f33ba4848f0a82e1ada47359d5a-20261227-201322-491/Player.log。此轮覆盖模拟键鼠和配置验证，未进行实体手感、完整 UI7 流程或帧率验收。

## 2026-12-27 C2a 动作选择、中断与恢复

Windows、Unity 6000.3.24f1，CombatSandbox 批处理 PlayMode。使用模拟键鼠和游戏时间，新增场景测试采用 1/60 秒步长。调整前先保留原运行代码加入四项用例，调整后再加入直接取消保护。相同专项过滤条件为 `ActionPermission;Dodge;Pause;HitStun;Charge;Buffer;SameFrame;Continuation;Invulnerab;PlayerDeath;Simultaneous;HitClears`。

| 场景 | 操作与预期 | 实际 |
|---|---|---|
| 空中三键同帧 | 离地时同时按闪避、轻击和重击。应优先合法重击，落地不补发 | 进入蓄力，松开为普通重击，无轻击缓存或落地闪避 |
| 冷却中闪避和轻击 | 收招冷却中同时按两键，保持闪避键过取消窗口，再松开重按 | 轻一正常完成，未自动闪避。新按下引发闪避并保留轻击进度 |
| 控制封锁和恢复 | 有轻击缓存时封锁，封锁中按住闪避和重击，解除后再测试闪避中封锁 | 缓存、连段与闪避位移即时清理。旧按键没有重放，新轻击从首段开始 |
| 组件独立启停 | 禁用攻击组件后请求闪避，再禁用闪避组件请求轻击 | 仍能单独发动可用动作，重新启用不重放旧请求 |
| 直接取消保护 | 轻一后摇内缓存轻二，停用 Motor 后尝试直接取消。恢复运动并在轻二受击 | 返回拒绝，原因 MovementUnavailable，轻二照常衔接。受击立即清空攻击和连段，阻止原因变为 Stunned |

[迁移前专项](Evidence/Combat-C2a-Before-2026-12-27.xml) 108/108，66.916 秒。[迁移后专项](Evidence/Combat-C2a-After-2026-12-27.xml) 109/109，67.178 秒。原专项 104 项与新加的四项均保留，直接取消保护为迁移后新增。两轮均 0 失败、0 跳过，退出 0。

[完整 PlayMode](Evidence/Combat-C2a-Full-2026-12-27.xml) 289/289，164.594 秒，0 失败、0 跳过，退出 0。按全名核对 C1e 原 284 项均在，新增 5 项。日志在 Logs 目录下，与三份 XML 同名，扩展名为 .log。Assets、Packages、ProjectSettings 的 SHA-256 清单由 363 份增至 367 份。仅既有 PlayerAttackController.cs、PlayerDodgeController.cs、PlayerHitReaction.cs 发生内容变化，新增两份脚本及其 Unity 生成的 .meta。场景、绑定、数值、包与项目设置保持。未执行 Windows 构建或实体键鼠测试。V01 组合与迁移、V02 短缓存与弹反仍待对应阶段。

## 2026-12-27 至 28 日 C2b 轻重击组合输入

Windows 11、Unity 6000.3.24f1 批处理 PlayMode。新增用例在 CombatSandbox 用模拟鼠标、键盘与 ChordProbe 检查请求次数和动作状态。专项过滤条件为 `AttackChord;ActionPermission;AttackConfig;CombatConfigGroup;Charge;Buffered;SavedAttackKeys;Simultaneous;SameFrameRightTap`。完整回归跨过本地午夜，文件沿用启动日期。日志位于 Logs，与 XML 同名，扩展名为 .log。

| 操作 | 预期 | 最终结果 |
|---|---|---|
| 轻先、重先各以 0、69、70、71 毫秒间隔按下，两键重叠 | 容差内含边界仅一次，超出回到首键 | 前三组每次只收到一次，释放不出招。71 毫秒按首键出招 |
| 关窗按轻击，再开窗先点轻击、松开后再点重击 | 关窗立即响应，独立点按不合并 | 轻一立即发动。两次点按为轻一和缓存重击，无组合 |
| 改为 F/G，在旧轻击缓存中跨帧组键。另在首键等待时改键 | 成功清旧缓存，改键不继承旧首键 | 组合一次，无追加攻击。中途改键后 G 单独发起重击 |
| 组合后同一更新内松开双键再按住重击 | 旧松开不得释放新蓄力 | 重新按住可持续蓄力，再松开才出招 |
| 重击单按提前松开与持续按住，按 1/30、1/60、1/120 秒模拟等待 | 保留按压时长，到期首帧恢复蓄力 | 提前松开进度正确，正常蓄满约 0.75 秒，三种步长均计入等待时间 |
| 在首键等待中分别受击、失焦、暂停、合法闪避 | 候选清除，恢复后不自动出招 | 四种情况均无残留组合或误发攻击 |
| 重开读取 35 毫秒，间隔 36 毫秒按键，再加载负数、null | 应用新阈值，错误回退，空值取默认 | 36 毫秒未组合，负数保留上一版本，null 恢复 70 毫秒 |

[首轮](Evidence/Combat-C2b-Tests-2026-12-27.xml) 67/68，32.386 秒，退出 2。AttackChordPreservesHeldChargeAndEarlyReleaseWhenNoPartnerArrives 在持续按住时仍未进入蓄力。设备时间与固定步长下的对局时间进度不同。将等待超时与蓄力补偿统一为对局时间，设备事件时刻仍用于按键间隔。[三步长复测](Evidence/Combat-C2b-Retest-2026-12-27.xml) 69/69，31.513 秒，退出 0。

补入同帧松开重按和等待中改键后，[最终专项](Evidence/Combat-C2b-Final-2026-12-27.xml) 71/71，32.130 秒。[完整回归](Evidence/Combat-C2b-Full-2026-12-27.xml) 298/298，142.428 秒。均 0 失败、0 跳过、退出 0。按完整用例名及次数核对保留 C2a 全部 289 项，新增 9 项。测试退出后 Assets、Packages、ProjectSettings 的 SHA-256 清单由 367 份增至 371 份。改动四份既有脚本和 PlayerAttack.json，新增两份脚本及 Unity 生成的 .meta。场景、Input Actions、包和项目设置无变化。

V01、V02 仅覆盖现有输入、组合和蓄力部分。实际派生、迁移治疗键、闪避缓存及弹反需后续验证。未执行 Windows 构建或实体键鼠手感测试。

## 2026-12-28 C2c 方向与闪避

Windows 11、Unity 6000.3.24f1 批处理 PlayMode，CombatSandbox 模拟键鼠。地面轻击在 30、60、120 Hz 步长下均转到 35°，未发生水平位移，生效后反向输入不改变本刀。锁定跟随原目标并命中一次，换锁不转向新目标。跨界帧只剩 1/64 秒前摇时修正约 8.44°，覆盖 0° 禁用，181° 被整组拒绝。

在 64 Hz 测试招式中，取消从第 32 帧开始。第 24 帧按住不续期，第 31 帧按下可在窗口内发动，第 32 帧直接发动。发动方向使用当前输入，缓存仅一次，续势保持。测试还核对冷却末段、提交轻击、到期、暂停、失去接地、受击和缓存设零。原取消边界测试改名 CancelWindowIncludesStartAndBuffersOnlyRecentShift。

[专项 26/26](Evidence/Combat-C2c-Tests-2026-12-28.xml) 14.493 秒，退出 0。[首轮全量 303/305](Evidence/Combat-C2c-Full-2026-12-28.xml) 145.287 秒，退出 2。BufferedWhiffComboKeepsMovementStoppedUntilItEnds 实际转了 35°，LightHeavyLightRestartsComboWithoutIdleFrame 实际只中首刀。两项持续右移的旧用例分别改验落地转向和前推三次命中 42 伤害，补测右移时突刺再转 20° 且未命中原靶。[专项复测 29/29](Evidence/Combat-C2c-Retest-2026-12-28.xml) 15.402 秒，退出 0。

[完整复测 306/306](Evidence/Combat-C2c-FullRetest-2026-12-28.xml) 147.470 秒，0 跳过，退出 0。按完整用例名映射一个更名，原 298 项均在，新增 8 项。Assets、Packages、ProjectSettings 的 SHA-256 清单由 371 份变为 373 份，改动六份运行脚本、两份配置、三份测试，新增一份测试和 .meta。未改动场景、绑定和项目设置。V02 的方向与闪避部分通过，弹反、实体手感与独立包另验。

## 2026-12-28 C3a 体力与偿债

Windows 11、Unity 6000.3.24f1 批处理 PlayMode，CombatSandbox 模拟键鼠。以下为最终结果。

| 操作与预期 | 实际 |
|---|---|
| 上限 8，闪避花 20，两次恢复各 10，非正余额禁止再次出招 | 余额依次为 −12、−2、8。负值时体力条为空，不能攻击、蓄力或闪避。恢复到 8 后可再次透支，个体重置回满 |
| 连续三刀和普通、强化突刺按实际发动扣一次 | 三刀后余额 90、80、66。突刺分别消耗 22、30。蓄力时被打断不扣，闪避缓存不预扣，发动后受击不退 |
| 耗尽延迟 1.3 秒，按每秒 20 回满，期间暂停 | 暂停时钟冻结，恢复只计算超过期限的帧内部分，先偿债后回满 |
| 奔跑每秒 8，原地按 Ctrl 不收费，耗尽自动步行 | 初始 5 点，跑半秒余 1，再跑耗尽到零，速度回落至 3.5 m/s |
| 忙碌期停恢复，显示与真实余额一致，重开复位 | [强化突刺时显示 70/100](Evidence/Combat-C3a-FullRetest-2026-12-28-Editor/Stamina/ChargedThrust.png)，动作结束后恢复，下局新实例满值 |
| 修改独立配置再重开，越界配置不得局部生效 | 初始 55 点、首刀扣 13，坏配置保留旧值及旧距离，修复后 40 点首刀恰好耗尽 |

[首轮 32/33](Evidence/Combat-C3a-Tests-2026-12-28.xml) 21.147 秒，退出 2。暂停助手恢复 60 Hz 导致按旧 32 Hz 等待的测试过早检查回满。改为依据实际对局时间，[专项复测 33/33](Evidence/Combat-C3a-Retest-2026-12-28.xml) 21.489 秒，退出 0。

[首轮全量 312/313](Evidence/Combat-C3a-Full-2026-12-28.xml) 152.068 秒，退出 2。ChargeThresholdUsesGameTimeAt30And60And120Steps 三组共用体力导致第三组无法蓄力。逐组重置并增加每组余额 48 的断言。[全量复测 313/313](Evidence/Combat-C3a-FullRetest-2026-12-28.xml) 153.796 秒，0 跳过、退出 0。原 306 项均在，新增 7 项。清单 373 增至 379，新增两份脚本、一份 JSON 和三份 .meta，场景、包及项目设置未变。V04 的恢复使用直接调用，格挡与弹反待验证。未重建 Windows 包。

## 2026-12-28 C3b 格挡与破防

Windows 11、Unity 6000.3.24f1，PlayMode 模拟键鼠。[输入专项 69/69](Evidence/Combat-C3b-Input-2026-12-28.xml) 27.542 秒，确认从 PlayerControls 去掉新增项后，原有 12 个动作、16 条绑定及其他字段完全相同。旧档 F 闪避保持，防御提示未绑定，手动补配 K 后两者独立。主菜单、暂停和帮助的 720p、1080p、1440p 布局用例通过。[720p 按键页](Evidence/Combat-C3b-Input-2026-12-28-Editor/BindingLayout/1280x720/Main.png)。

[攻防专项 61/61](Evidence/Combat-C3b-Tests-2026-12-28.xml) 22.600 秒。左右 60° 可格挡，60.1° 与背后原额受伤。原地敌人实测第一刀消耗刚好 20 体力且不伤血，下一刀破防仅扣 5 生命并进入 1.2 秒硬直。[破防截图](Evidence/Combat-C3b-Full-2026-12-28-Editor/Defense/GuardBreak.png)。透支 −2 时破防仍保留 −2，普通格挡清除有效连段。验证取消、改键、闪避优先、举刀恢复、暂停失焦与配置回退。上限、角度和收费仍待实机调校。

[完整回归 323/323](Evidence/Combat-C3b-Full-2026-12-28.xml) 156.323 秒，原 313 项均在，新增 10 项。三轮均退出 0，零跳过。SHA-256 清单由 379 增至 385，新增配置、运行脚本、测试及对应 .meta。场景、Prefab、包和项目设置未变。未构建 Windows。

## 2026-12-28 C3c 弹反窗口与恢复

Windows 11、Unity 6000.3.24f1 批处理 PlayMode。[专项 47/47](Evidence/Combat-C3c-Tests-2026-12-28.xml) 27.812 秒，[完整 330/330](Evidence/Combat-C3c-Full-2026-12-28.xml) 160.244 秒，退出 0，零失败、零跳过。原 323 项均保留，新增 7 项。清单 385 变为 387，新增测试和 .meta，未改动场景、包、绑定和项目设置。

- 原地敌人攻击前约 0.09 秒点按再松开。30、60、120 Hz 步长下均成功一次，未扣血，体力不溢出。[弹反反馈截图](Evidence/Combat-C3c-Full-2026-12-28-Editor/Defense/ParrySuccess.png)。
- 模拟按键与带方向的近战入口验证两次独立按下，8 点体力花 20 后依次为 −12、−2、8，负余额无法再次攻击。持续按住第二刀只会格挡，松开重按可再次弹反。
- 64 Hz 下配置窗口 0.125 秒、冷却 0.25 秒，第 8 帧恰好关闭，冷却结束前再按不会补发。前摇提前按住只能转格挡。单帧点按有效，暂停清窗口，背后受击不获奖励。连续成功可刷新有效续势至 1.8 秒，过期后成功无法复活。V02、V03、V04 仅覆盖现有招式，未验证后续战意、架势或首领连招。

## 2026-12-28 C4a 采集与去重

Windows 11、Unity 6000.3.24f1 批处理 PlayMode。[专项 45/45](Evidence/Combat-C4a-Tests-2026-12-28.xml) 22.812 秒，[完整 334/334](Evidence/Combat-C4a-Full-2026-12-28.xml) 162.109 秒，退出 0，零跳过。原 330 项均在，新增 4 项。清单 387 增至 391，仅修改双方攻击脚本并新增采集器、测试和两份 .meta。

蓄力与缓存不会增加出招编号，实际衔接下一刀才递增。额外子碰撞盒和侧面靶同时入框时两刀对每个目标各造成 10、12 点。原地敌人命中多碰撞体只弹反一次，下一招可重新命中。0.7 秒大步长下双方虽在同帧造成伤害，LastHitTime 能区分不同生效起点，误差在 0.00001 秒内。V06 同刻提交另验。

## 2026-12-28 C4b 同刻与先后命中

Windows 11、Unity 6000.3.24f1，PlayMode 模拟键鼠。先用 1/64 秒步长让敌人起手，玩家晚一帧出招，前摇分别调整为 0.21875、0.234375、0.25 秒，对方前摇固定 0.25 秒。用一个 0.375 秒步长跨过两次判定。玩家先中并击杀时未受伤。敌人先中能打断后续致命攻击，也能单独获胜。精确同刻时两个受击通知均读到对方已扣血。双方只剩 10 生命时同时归零，两人各发一次死亡，单局只产生一条同归于尽结果。[同归于尽界面](Evidence/Combat-C4b-Full-2026-12-28-Editor/Combat/MutualDefeat.png) 显示正确，R 重开恢复 Ongoing。

[专项 66/66](Evidence/Combat-C4b-Tests-2026-12-28.xml) 36.235 秒，[完整回归 339/339](Evidence/Combat-C4b-Full-2026-12-28.xml) 166.206 秒，均退出 0，零跳过。原 334 项均在，新增 5 项。清单 391 增至 395，新增结算脚本、测试及 .meta。没有改项目脚本执行顺序，V06 的直接交换执行顺序、战绩持久化与 Windows 复测尚未验证。

## 2026-12-28 C4c 冲击、架势和破势

Windows，Unity 6000.3.24f1，CombatSandbox 批处理 PlayMode。[专项 54/54](Evidence/Combat-C4c-Tests-2026-12-28.xml)，[全量 345/345](Evidence/Combat-C4c-Full-2026-12-28.xml)，原 339 项全在，新增 6 项，无跳过。等值冲击未中断前摇，高冲击可打断，蓄满突刺仅生效段受保护，伤害照扣。测试配置把上限降为 5，轻击强制破势，[锁定 HUD 显示 0/5](Evidence/Combat-C4c-Tests-2026-12-28-Editor/Combat/PostureBreak.png)，经过踉跄、窗口、起身后回满。弹反一次只减 20，分段恢复、生命重置、致死优先及非法参数整组回退通过。未跑独立程序或实体手感验收。

## 2026-12-28 C5a 太刀四连与踏步

Unity 6000.3.24f1 批处理安装并重载，复跑安装工具后 Assets、Packages、ProjectSettings 共 413 个文件哈希不变。首次保存场景仅新增第四刀引用和两处等值的 -0 转 0。旧动画和原有元数据保留。

[专项 142/146](Evidence/Combat-C5a-Tests-2026-12-28.xml) 中两项假定原地挥刀，一项在恢复一帧后采样体力，一项右靶切换失败。改为核对精确踏步、发动时余额和明确在屏幕内的右靶，后者未改变锁定规则。[重点复测 15/15](Evidence/Combat-C5a-Retest-2026-12-28.xml)。[首次全量 349/350](Evidence/Combat-C5a-Full-2026-12-28.xml) 另有跨帧原地断言，改验只迈出 0.25 米且未提前闪避、只命中一次。[全量复测 350/350](Evidence/Combat-C5a-FullRetest-2026-12-28.xml)，原 345 项中三项随段数改名，新增 5 项，无跳过。

30、60、120 FPS 模拟步长下无遮挡位移合计 1.35 米。四刀 66 伤害、54 体力、43 架势，末刀不能循环，墙体、受击、低帧、参数回退、闪避取消与[终结段抗打断](Evidence/Combat-C5a-FullRetest-2026-12-28-Editor/Combat/KatanaFinisher.png)通过。尚未验收原摆位下的换锁手感、实体操作与本阶段独立程序。

## 2026-12-28 C5b 战意、四刀与独立调参

Unity 6000.3.24f1，[专项 61/61](Evidence/Combat-C5b-Tests-2026-12-28.xml)，[全量 358/358](Evidence/Combat-C5b-Full-2026-12-28.xml)，原 350 项保留，新增 8 项。多目标一份奖励、普通及蓄满突刺、弹反与闪避续接、空挥、格挡比例算法、封顶、支出、死亡及整组回退通过。[战意截图](Evidence/Combat-C5b-Full-2026-12-28-Editor/Combat/SpiritLevels.png) 用了测试配置，连续两次弹反各给 125.5 点，显示 251/300。格挡折算为算法测试，主动敌人尚未实现格挡。

[Windows64 Mono 开发包](../Builds/Windows/UnityARPG-20261228-064343-178/UnityARPG.exe) 两场景构建成功，[报告](Evidence/Combat-C5b-b1abc8e8bb7743c18c35fc9951b00b6c-20261228-183750-577/Combat-C5b-BuildResult.json) 0 错误、1 条 Unity Services 未关联项目 ID 警告。独立副本以批处理模拟键鼠从主菜单进入，验证默认、修改、修订冲突、修正、还原共五轮，4 次重开。战意依次为 10、12.5、12.5、25、10。最后打完四刀，第四刀启动时体力 46，四刀生命伤害 66、架势伤害 43、战意 60。[实测 70 项通过](Evidence/Combat-C5b-b1abc8e8bb7743c18c35fc9951b00b6c-20261228-183750-577/PlayerRun.json)，[退出码 0，六份文件恢复](Evidence/Combat-C5b-b1abc8e8bb7743c18c35fc9951b00b6c-20261228-183750-577/FileChecks.json)。未运行独立程序的旧六击综合探针，未测人工操作、性能或正式首领战。

## 2026-12-28 C5c 追风与断势

Unity 6000.3.24f1，安装重载验证通过。与 Logs/C5c-Preinstall-20261228 比较，场景只增加两条引用，Animator 新增两个状态。[专项 88/90](Evidence/Combat-C5c-Tests-2026-12-28.xml)，原测试未考虑组合等待。首次复测缺少测试脚本 InputSystem.LowLevel 引用，修复后[复测 20/20](Evidence/Combat-C5c-Retest2-2026-12-28.xml)。[全量首轮 364/365](Evidence/Combat-C5c-Full-2026-12-28.xml)，在按住重击的测试辅助方法中只对存在组合意图的情况等待相应时限，[全量复测 365/365](Evidence/Combat-C5c-FullRetest-2026-12-28.xml)，原 358 项无缺失。

验证轻三取消后追风命中接四、空挥或受击失去续段、弹反覆盖闪避、[断势生效段保护](Evidence/Combat-C5c-FullRetest-2026-12-28-Editor/Combat/BreakerSlash.png)、足额扣费与拒绝、窗口到期、改值和回退。单击在闪避冷却结束前已提交则清空闪避缓存，仍等待组合时可被到时闪避覆盖。用测试配置提高战意收益以隔离派生条件。未做实体输入或独立程序验收。

## 2026-12-28 C5d 纳刀准备、退出与拔刀

Unity 6000.3.24f1 安装重载通过，场景只增加 drawSlash 引用。[专项 74/75](Evidence/Combat-C5d-Tests-2026-12-28.xml) 中等待组合的单键偶尔先于已缓存闪避提交。两处相同截止点改用 Time.timeAsDouble 计算，补 30、60、120 FPS 模拟步长相等边界和跨收招组合测试。[重点复测 32/32](Evidence/Combat-C5d-Retest-2026-12-28.xml)，[全量 374/374](Evidence/Combat-C5d-Full-2026-12-28.xml)，原 365 项全在。

四段组合收招、空挥、整格与体力要求、持续按住不补发、[左胯姿态](Evidence/Combat-C5d-Full-2026-12-28-Editor/Combat/Sheathed.png)、减速、耗尽、闪避、打断和拔刀只命中一次通过。未跑本节点 Windows 及手感验收。

## 2026-12-28 C5e 三级居合

Unity 6000.3.24f1，CombatSandbox，模拟键鼠。先运行 [58 项专项](Evidence/Combat-C5e-Tests-2026-12-28.xml)，加入单帧跨过识破窗和出刀的侧袭后 [59 项通过](Evidence/Combat-C5e-Retest-2026-12-28.xml)。第一轮全量 381 项通过，但检查离屏截图时未见预期刀光。改为显式点列后复跑 [7 项居合](Evidence/Combat-C5e-Visual-2026-12-28.xml) 和[最终全量](Evidence/Combat-C5e-FullRetest-2026-12-28.xml)，381 通过、0 失败、0 跳过，对照 C5d 未丢失用例。

| 操作和预期 | 实测 |
|---|---|
| 每次先轻击取得指定战意，组合输入收刀，面对中央敌人出招按重击。整格成功伤害 40 / 85 / 150，削架势 30 / 65 / 100，无重复扣血 | 以 1/30、1/60、1/120 秒模拟步长分别验证一、二、三阶。测试临时将敌人生命上限提高到 300，三档符合预期，实测画面见[一闪](Evidence/Combat-C5e-FullRetest-2026-12-28-Editor/Combat/IaiLevel1.png)、[断月](Evidence/Combat-C5e-FullRetest-2026-12-28-Editor/Combat/IaiLevel2.png)、[无痕](Evidence/Combat-C5e-FullRetest-2026-12-28-Editor/Combat/IaiLevel3.png) |
| 提前按住、250 点未识破、窗口右端、非法窗口、不可识破攻击 | 提前按住不发动，失败命中扣 38.25 / 29.25，窗口右端受伤，配置整组回退，不可识破攻击中断且不退费 |
| 0.25 秒大帧右侧来击，保护到期追击，墙后目标 | 先朝右踏步 0.3 米并成功反击。保护内挡住后续伤害，到期可受击。模拟来击后真实控制器被墙阻挡，未伤到墙后目标 |
| Windows64 Mono 开发包独立副本运行四轮配置重开，验证修复后的 250 点战意和默认四刀 | [构建](Evidence/Combat-C5e-96ebf1e6a5684f64bacba2dd809ce129-20261228-220048-010/Combat-C5e-BuildResult.json) 0 错误，1 条 ServicesCore 未关联云项目警告。[77 项通过](Evidence/Combat-C5e-96ebf1e6a5684f64bacba2dd809ce129-20261228-220048-010/PlayerRun.json)，断月命中一次，伤害 95.625，削架势 73.125。还原后默认四刀 66 / 43。[退出码与文件校验](Evidence/Combat-C5e-96ebf1e6a5684f64bacba2dd809ce129-20261228-220048-010/FileChecks.json)通过 |

模拟步长不代表性能实测。独立包专项覆盖二阶，三个等级的完整对照在 Editor 完成。实体键鼠、全身动作、手感和 60 FPS 目标仍待验收。

## 2026-12-28 至 29 日 G4a 试用武士

Unity 6000.3.24f1，URP，独立 Editor 预览与 PlayMode。首次命令行合并导入和检查时找不到预制体，单独导入返回码为 0 但文件未出现。改用 Editor 导入核验过的原始资源子集后，[检查](Evidence/G4a-SamuraiFreeModel_Katana-20261228-233915-685/Rig.json)与[重复执行](Evidence/G4a-SamuraiFreeModel_Katana-20261229-001631-779/Rig.json)均通过。29 个文件与原始资源逐字节一致，重复执行未覆盖。原场景、玩家预制体、战斗控制器、构建设置与包配置摘要未变。

| 验证方法与要求 | 结果 |
|---|---|
| 原灰盒应被拒绝，试用角色人形映射有效。双肘、双膝单独弯曲并复位 | 正确拒绝灰盒。试用角色 34 个人形映射，含左右拇指与食指的 12 个关节，6 个蒙皮渲染器。左右前臂分别带动 1078、912 个顶点，左右小腿 1138、1175 个顶点，阈值 1 毫米。复位误差不超过 0.1 毫米。[原姿态](Evidence/G4a-SamuraiFreeModel_Katana-20261228-233915-685/Rest.png)与[弯曲测试](Evidence/G4a-SamuraiFreeModel_Katana-20261228-233915-685/Bend.png) |
| 实播原包拔刀，姿态进度约 30% 与 86% 分别检查刀鞘交接 | [左手扶鞘](Evidence/Combat-G4a-Motion-2026-12-28-Editor/Character/DrawStart.png)与[右手出刀](Evidence/Combat-G4a-Motion-2026-12-28-Editor/Character/DrawEnd.png)的对应节点可见，其余副本隐藏，根节点未发生超过 1 毫米的位移 |
| 实播原包跑步，检查脚部运动、根节点和武器 | [跑步](Evidence/Combat-G4a-Motion-2026-12-28-Editor/Character/Run.png)中脚部发生位移，角色原地跑，刀鞘隐藏，符合作者说明。后续需单独处理携刀跑 |
| [专项](Evidence/Combat-G4a-Motion-2026-12-28.xml)和[完整回归](Evidence/Combat-G4a-Full-2026-12-29.xml) | 2/2 与 383/383，0 失败、0 跳过。相对 C5e 新增 2 项，原 381 项全部保留 |

以上仅验证导入的原包及动作。未进行正式战斗持刀对位、居合动画适配、实体输入验收、性能实测或 Windows 版骨架验证。

## 2026-12-29 G4b 至 G4d 武士动作与双模式回归

Unity 6000.3.24f1，Windows PC，MainMenu → CombatSandbox。使用 G4a 的 Oedo TIME! v1.1.1。代表动作自动化固定模拟步长 1/60 秒，使用 Input System 模拟键鼠。正侧面图由 PlayMode 额外机位拍摄，战斗图来自练习场主相机。要求同输入的时序、伤害、架势、体力、战意、中断和移动保持一致。

| 项目 | 过程与结果 |
|---|---|
| G4b 双手与挂点 | [首次握刀](Evidence/Combat-G4b-Grip-2026-12-29.xml)测得腰间右手误差 5.24 厘米，超过 2.5 厘米检查线。调整锁骨前送与躯干转角后[复测](Evidence/Combat-G4b-Shoulder-2026-12-29.xml)通过，待发时右手约 1.6 毫米、左手约 2.0 毫米。检查单套可见武器、旋转与回到持刀状态 |
| G4c 动作 | [相关用例](Evidence/Combat-G4c-Integration-2026-12-29.xml) 69/69。[首次移动对照](Evidence/Combat-G4c-Motion-2026-12-29.xml)的左手测量混入下一帧根节点位移。目标改用局部坐标后[复测](Evidence/Combat-G4c-Contact-2026-12-29.xml) 4/4。走、跑、闪避的左手取样偏差分别约 1.9、1.9、1.6 毫米。第一刀起手到有效段中部最大约 2.6 毫米。这里测量握点距离，不能据此认定所有指节都贴合 |
| G4d 初测 | [完整 PlayMode](Evidence/Combat-G4d-Full-2026-12-29.xml) 387/387。初次取证中临时机位尚未销毁，12 张骨架战斗图为纯背景。调整为明确指定主相机，初测图不作为战斗证据 |
| Windows 首次 | 首包 `e6e4d25b8ac3458c8b5d3bb645794b0f` 的跑步检查把起步加速时间计入匀速路程，验证失败。详见 `Logs/Combat-G4d-e6e4d25b8ac3458c8b5d3bb645794b0f-20261229-014541-523/PlayerRun.json`。改为到达 5.5 米/秒后量取 12 帧。两种模式均为 1.1000 米，未调角色参数 |
| Windows 复测 | [Windows64 Mono 开发包](Evidence/Combat-G4d-3aa85e3ba8044582bf26a4a08ece397a-20261229-015007-397/Combat-G4d-BuildResult.json)，GUID `3aa85e3ba8044582bf26a4a08ece397a`，构建 0 错误，1 条 Unity Services 未关联项目的警告。[骨架](Evidence/Combat-G4d-3aa85e3ba8044582bf26a4a08ece397a-20261229-015007-397/PlayerRun.json)与[灰盒](Evidence/Combat-G4d-3aa85e3ba8044582bf26a4a08ece397a-20261229-015028-523/PlayerRun.json)各 114 条记录，均通过。每次从主菜单进入，重开四次，检查配置更新、冲突回退和恢复。实际对比仅五处模式名称不同。两个副本、工程及原构建的六份配置摘要相同，[双模式核对](Evidence/Combat-G4d-3aa85e3ba8044582bf26a4a08ece397a-20261229-015028-523/FileChecks.json)通过 |

下表列出独立程序的七次取样。前两轮在验证副本中把首刀改成 17 伤害、100 战意，以便快速验证纳刀和识破。第三轮 250 战意验证断月一次结算 95.625 伤害、73.125 架势伤害。第四轮恢复默认后四刀共 66 伤害、43 架势伤害、60 战意。记录中的相对帧从相应输入段起算。

| 取样 | 骨架 | 灰盒 | 两边一致的结果 |
|---|---|---|---|
| 首刀 | [截图](Evidence/Combat-G4d-3aa85e3ba8044582bf26a4a08ece397a-20261229-015007-397/Cut.png) | [截图](Evidence/Combat-G4d-3aa85e3ba8044582bf26a4a08ece397a-20261229-015028-523/Cut.png) | 有效段 0.2500 秒，命中一次，体力 90 |
| 纳刀待发 | [截图](Evidence/Combat-G4d-3aa85e3ba8044582bf26a4a08ece397a-20261229-015007-397/Ready.png) | [截图](Evidence/Combat-G4d-3aa85e3ba8044582bf26a4a08ece397a-20261229-015028-523/Ready.png) | 战意 100，角色 Z 为 3.8500 米 |
| 拔刀斩 | [截图](Evidence/Combat-G4d-3aa85e3ba8044582bf26a4a08ece397a-20261229-015007-397/Draw.png) | [截图](Evidence/Combat-G4d-3aa85e3ba8044582bf26a4a08ece397a-20261229-015028-523/Draw.png) | 累计两次命中、37 伤害，战意仍为 100 |
| 下一刀受击 | [截图](Evidence/Combat-G4d-3aa85e3ba8044582bf26a4a08ece397a-20261229-015007-397/Interrupt.png) | [截图](Evidence/Combat-G4d-3aa85e3ba8044582bf26a4a08ece397a-20261229-015028-523/Interrupt.png) | 受击一次，攻击终止，进入硬直 |
| 一闪 | [截图](Evidence/Combat-G4d-3aa85e3ba8044582bf26a4a08ece397a-20261229-015007-397/Flash.png) | [截图](Evidence/Combat-G4d-3aa85e3ba8044582bf26a4a08ece397a-20261229-015028-523/Flash.png) | 伤害 40，架势剩 220，战意归零，玩家未受击 |
| 奔跑 | [截图](Evidence/Combat-G4d-3aa85e3ba8044582bf26a4a08ece397a-20261229-015007-397/Run.png) | [截图](Evidence/Combat-G4d-3aa85e3ba8044582bf26a4a08ece397a-20261229-015028-523/Run.png) | Z 为 −4.0986 米，体力 42.550 |
| 闪避 | [截图](Evidence/Combat-G4d-3aa85e3ba8044582bf26a4a08ece397a-20261229-015007-397/Dodge.png) | [截图](Evidence/Combat-G4d-3aa85e3ba8044582bf26a4a08ece397a-20261229-015028-523/Dodge.png) | Z 为 −3.4319 米，体力 22.550 |

[Editor 最终复测](Evidence/Combat-G4d-FullRetest-2026-12-29.xml) 387/387，0 失败、0 跳过。G4a 的 383 项全部保留，新增 1 项静态挂点和 3 项实战对照。Character 目录的 53 张图均可解码、内容有差异，无纯背景，其中 24 张为成对的主相机战斗图。G4b 前后对比 Assets、Packages、ProjectSettings 文件摘要，已有文件仅 5 个 C# 脚本变化，旧模型、预制体、场景、控制器、输入与配置未变化。

### 武士动作人工验收

以下为待执行步骤。测试中的固定模拟步长不代表机器实测帧率，画面快照不能证明整段动作没有穿模或滑步。

1. 从 Windows 主菜单进入练习场。WASD 移动，按住左 Ctrl 奔跑，尝试变向和左 Shift 闪避。核对[步行正面](Evidence/Combat-G4d-FullRetest-2026-12-29-Editor/Character/WalkFront.png)、[奔跑侧面](Evidence/Combat-G4d-FullRetest-2026-12-29-Editor/Character/RunSide.png)、[闪避](Evidence/Combat-G4d-FullRetest-2026-12-29-Editor/Character/DodgeCombat.png)与[恢复](Evidence/Combat-G4d-FullRetest-2026-12-29-Editor/Character/ReturnCombat.png)，检查脚掌落地、携刀和停步。
2. 轻击命中积累一整格战意。轻击收招前后同时按左右键后松开。核对[首刀](Evidence/Combat-G4d-FullRetest-2026-12-29-Editor/Character/CutFront.png)、[纳刀](Evidence/Combat-G4d-FullRetest-2026-12-29-Editor/Character/SheatheFront.png)和[待发](Evidence/Combat-G4d-FullRetest-2026-12-29-Editor/Character/ReadySide.png)的手腕、肩部、鞘口与衣摆。被打断时检查[受击](Evidence/Combat-G4d-FullRetest-2026-12-29-Editor/Character/BreakFront.png)之后刀是否回到右手。
3. 待发时左键出[拔刀斩](Evidence/Combat-G4d-FullRetest-2026-12-29-Editor/Character/DrawCombat.png)，下一次待发在敌人即将命中时点右键，核对[一闪侧面](Evidence/Combat-G4d-FullRetest-2026-12-29-Editor/Character/FlashSide.png)和[实机镜头](Evidence/Combat-G4d-3aa85e3ba8044582bf26a4a08ece397a-20261229-015007-397/Flash.png)。近身时试用角色头部会遮住部分刀路，需实际确认能否看清敌人前摇和刀光。保持同一输入再用灰盒对照。
4. 人工结果待用户试玩后补录。优先记录动作名、锁定状态、镜头方向、出错时刻和复现步骤。

## 药剂与按键迁移验收

2026-12-29，C6a，Unity 6000.3.24f1。Editor PlayMode 加载 CombatSandbox，Windows 64 位 Mono 开发包从 MainMenu 进入练习场。键鼠事件由 Input System 模拟。验证路径和断言见[药剂用例](../Assets/_Game/Tests/PlayMode/PlayerLocomotionTests.Healing.cs)。

| 覆盖 | 操作与预期 | 实测 |
|---|---|---|
| V01 输入与迁移 | 已改键的旧档占用 R 与 F，旧重开改为 T。应保留原操作，不能将 T 用于治疗 | 旧闪避 R、奔跑 F 保留。喝药和防御提示缺键，修复其中一项仍不能应用。补配后重开读取成功，死亡页 R 和新药键均不重开 |
| V11 药量与时点 | 60 Hz 模拟，损失 12 生命后喝药。检查第 53、55 和 91 帧，重复 5 次 | 生效前不扣药，生效后只恢复 12，合计实际恢复 60。动作结束，零库存或满血拒绝，菜单重开回到满血与 5 次 |
| V11 来击边界 | 敌人早一帧起手，步长 1/64 秒，随后一个 0.25 秒大帧跨过 0.9 秒。以 40 生命承受 10 伤害 | 接触时刻分别约 0.890625、0.900000、0.921875 秒。第一种剩 30 生命、5 次，后两种均剩 65 生命、4 次。受击后动作已退出 |
| 资源与打断 | 检查同帧请求顺序、零体力、纳刀、死亡、暂停及闪避 | 先处理合法闪避、防御和攻击。慢走 1.4 米/秒，零体力能喝，保留战意。暂停不推进，生效前闪避不排队，生效后闪避保留恢复量。死亡取消待提交治疗 |
| 配置 | 2 次、实回 13 的测试配置后注入非整数库存、零恢复、过短时长、非法移速和冲突修订号 | 整组保留上局有效快照，修复并重开恢复默认 |
| Editor | 初次迁移编译失败，修正 PlayerInputReader 闭合括号后重跑 | [迁移专项](Evidence/Combat-C6a-InputRetest-2026-12-29.xml) 62/62，[药剂及骨架](Evidence/Combat-C6a-Healing-2026-12-29.xml) 14/14，[完整回归](Evidence/Combat-C6a-Full-2026-12-29.xml) 394/394，0 跳过。G4d 的 7 个旧快捷键用例改名并迁移，净增 7 项 |
| Windows | [构建报告](Evidence/Combat-C6a-30b03e8c82804dc4834145047b9fda76-20261229-030244-161/Combat-C6a-BuildResult.json)，GUID `30b03e8c82804dc4834145047b9fda76`，0 错误，1 条 Unity Services 未关联项目警告 | [骨架](Evidence/Combat-C6a-30b03e8c82804dc4834145047b9fda76-20261229-030244-161/PlayerRun.json)与[灰盒](Evidence/Combat-C6a-30b03e8c82804dc4834145047b9fda76-20261229-030338-278/PlayerRun.json)各 137 条，均从菜单重开四次。七处动作取样一致，七份配置、程序及运行库摘要已核对 |
| 跨进程 | 两次均在隔离的按键存档中通过真实设置页将喝药改为 J，退出后重新启动同一独立副本 | [骨架重启](Evidence/Combat-C6a-30b03e8c82804dc4834145047b9fda76-20261229-030244-161/Relaunch.json)、[灰盒重启](Evidence/Combat-C6a-30b03e8c82804dc4834145047b9fda76-20261229-030338-278/Relaunch.json)各 18 条通过，R 不重开也不治疗，J 使 88 回到 100，库存变为 4。通过设置恢复默认，隔离存档已清除 |

[抬手正面](Evidence/Combat-C6a-Full-2026-12-29-Editor/Character/DrinkFront.png) · [侧面](Evidence/Combat-C6a-Full-2026-12-29-Editor/Character/DrinkSide.png) · [生效前](Evidence/Combat-C6a-30b03e8c82804dc4834145047b9fda76-20261229-030244-161/Drink.png) · [生效后](Evidence/Combat-C6a-30b03e8c82804dc4834145047b9fda76-20261229-030244-161/Healed.png) · [按键设置](Evidence/Combat-C6a-30b03e8c82804dc4834145047b9fda76-20261229-030244-161/Binding.png) · [重新启动后](Evidence/Combat-C6a-30b03e8c82804dc4834145047b9fda76-20261229-030244-161/Rebound.png)

**人工待验收。** 在练习场被中央敌人打伤，离开攻击范围后按 R，观察药量、回复时刻、左手药瓶和右手太刀。再靠近敌人测试抬手中断及生效后闪避。用 Esc 暂停菜单和死亡页分别重开。当前仅完成 V11 的药剂及手动暂停部分，失焦自动暂停、手动回焦与旧输入清理属于 C6b。

## 失焦暂停与恢复验收

2026-12-29 · C6b · Unity 6000.3.24f1，PlayMode 与 Windows64 Mono 开发版。使用 Input System 模拟键鼠，并向 PlayerInputReader 发送 Unity 焦点回调。Windows 使用 [独立副本脚本](../Tools/Verify-CombatConfig.ps1)。此处验证游戏收到回调后的行为，未操作系统任务切换器。

| 覆盖 | 操作与预期 | 实测 |
|---|---|---|
| V11 药剂 | 40 生命，5 瓶药。治疗生效前重复失焦，带着 Enter、Esc 和点击回焦。释放后手动继续，提交后再次失焦 | 回焦仍处于暂停，时间与药量不变。手动继续后 75 生命、4 瓶药，实回 35。动作结束无重复提交 |
| 敌我动作 | 在敌人前摇、生效段、玩家硬直、闪避、纳刀和居合中失焦，恢复后应接原进度 | 敌人同一攻击仅命中一次。硬直剩余时间、闪避与续势保留，居合只消耗 100 战意一次。普通蓄力取消，已经进入强化突刺前摇则保留 |
| 输入隔离 | 恢复时按住移动、奔跑、格挡、闪避、喝药和鼠标键，松开后重按。再验证禁用与无菜单路径 | 未误移动、切换目标、蓄力或出招，新按键可用。锁定和半段切换手势清空。禁用仍取消动作，无菜单时点击重新捕获 |
| 页面与时间 | 0.5 倍速时先手动暂停再失焦，检查设置预览、死亡页与重开 | 手动继续恢复 0.5 倍速，未确认显示设置回退，死亡页保持，原有重载与失败恢复回归通过 |
| Editor 迭代 | [首轮](Evidence/Combat-C6b-Focus-2026-12-29.xml) 4/78，初始化误用暂停恢复。修复后[复测](Evidence/Combat-C6b-Retest-2026-12-29.xml) 75/78 | 更新旧方向键预期，正向闪避抵住敌人时改查免伤、收招和反击，居合用例启用测试配置。最终[全量](Evidence/Combat-C6b-Full-2026-12-29.xml) 398/398，0 跳过。按 13 项更名核对 C6a 的 394 项均保留，新增 [4 项](../Assets/_Game/Tests/PlayMode/PlayerLocomotionTests.Focus.cs) |
| Windows | [构建报告](Evidence/Combat-C6b-4e847530f4f142648559126683fa1689-20261229-062247-951/Combat-C6b-BuildResult.json)，GUID `4e847530f4f142648559126683fa1689`，0 错误，1 条 Unity Services 未关联项目警告。两种外观各重开四次 | [骨架](Evidence/Combat-C6b-4e847530f4f142648559126683fa1689-20261229-062247-951/PlayerRun.json)与[灰盒](Evidence/Combat-C6b-4e847530f4f142648559126683fa1689-20261229-062319-144/PlayerRun.json)各 136 条通过。喝药进度跨暂停保持，继续后没有误发轻击。七处战斗取样一致，[程序、运行库与七份配置摘要](Evidence/Combat-C6b-4e847530f4f142648559126683fa1689-20261229-062319-144/FileChecks.json)已核对 |
| 跨进程 | 暂停设置中将喝药改为 J，退出并重启独立副本 | [骨架重启](Evidence/Combat-C6b-4e847530f4f142648559126683fa1689-20261229-062247-951/Relaunch.json)与[灰盒重启](Evidence/Combat-C6b-4e847530f4f142648559126683fa1689-20261229-062319-144/Relaunch.json)各 17 条通过。已恢复默认并清除隔离存档。与 C6a 对照，已捕获时跳过重复点击，主流程少 5 条旧捕获检查并增加 4 条暂停检查，重启少 1 条旧捕获检查 |

[Windows 喝药中](Evidence/Combat-C6b-4e847530f4f142648559126683fa1689-20261229-062247-951/Drink.png) · [自动暂停](Evidence/Combat-C6b-4e847530f4f142648559126683fa1689-20261229-062247-951/FocusPaused.png) · [恢复后](Evidence/Combat-C6b-4e847530f4f142648559126683fa1689-20261229-062247-951/Healed.png) · [灰盒对照](Evidence/Combat-C6b-4e847530f4f142648559126683fa1689-20261229-062319-144/FocusPaused.png) · [Editor 画面](Evidence/Combat-C6b-Full-2026-12-29-Editor/Focus/Paused.png)

**人工待验收**

1. 在 Windows 练习场受伤后退到安全距离，按 R 抬手时用 Alt+Tab 切出，等待两秒再切回。应留在暂停页，药量和生命不应提前变化。松开按键后点击“继续练习”，完成一次治疗。
2. 在锁定敌人的前摇、闪避或居合中重复切窗。应解除锁定，切回时不自动恢复。手动继续应接原动作，旧键与切回点击不应补发攻击。
3. 在窗口和无边框模式分别验证一次，再试显示预览、改键监听和死亡页。确认显示预览回退，改键监听取消，死亡页无法用 Esc 返回战斗。记录异常时的页面、按住的键和动作。

## 首领警戒与接近验收

2026-12-29 · C7a · Unity 6000.3.24f1 · 练习场中央灰盒敌人。用[首领 PlayMode 测试](../Assets/_Game/Tests/PlayMode/PlayerLocomotionTests.BossApproach.cs)在隔离目录改写敌人配置并重开实际场景。Windows 用 [Verify-CombatConfig.ps1](../Tools/Verify-CombatConfig.ps1) 在独立副本检查默认练习和首领试玩。只验证 V09、V10 中的接战、距离、受阻和出刀承诺部分，未覆盖难度选择与动作权重。

| 项目 | 操作与预期 | 实测 |
|---|---|---|
| 进出警戒圈 | 在距敌人 7.05 米处等待，再靠近至 6.99 米。扣敌人 17 生命后退回出生点，再接近 | 圈外不行动、不计时。接战时有转身过程，退远仍追击，重新入圈后起点不变，生命保持 83 |
| 跨步长与命中 | 在 30、60、120 Hz 模拟步长分别从 5 米外接战。检查停步、首刀与收招 | 三次都在距玩家 1.65 米处停步，容差 0.002 米。从接战到前摇均在 1.98–2.14 秒内，收招时各命中 1 次，玩家剩 90 生命 |
| 追踪限制 | 前摇后横移至 4 米外，再于收招前回到面前 1.82 米处，随后拉开到 2.05 米 | 原攻击保持朝向且落空，收招后先原地等待，再次越过外圈才追上来 |
| 遮挡与落点 | 高墙遮视线，降低至 0.4 米后继续挡路，移走。另把地面临时移出检测层，再恢复并模拟 0.25 秒大步长 | 视线被挡不开战，低墙前停步，遮挡移除后可继续。缺落点不移动，30 米/秒的调试值也未越过 1.65 米停步点 |
| 中断与重置 | 失焦、受击、实际轻击破势、双方分别死亡、个体重置及整局重开 | 暂停冻结时间和位置，硬直与破势期间不前进，起身后继续同局。死亡停表，重开恢复原点待机 |
| 配置与旧版 | 调整警戒、速度和停步距离，再注入错误类型、零速度、矛盾距离或未知字段，最后省略整段 | 新停步距离 1.3 米生效，错误配置均整组沿用最近有效值，未混入 42 伤害。省略后恢复原地敌人 |

[首次专项](Evidence/Combat-C7a-Approach-2026-12-29.xml) 13/13。补充大步长及破势两项后，[首次全量](Evidence/Combat-C7a-Full-2026-12-29.xml) 406/407，唯一失败项为 1440p 死亡页 DeathQuit 中心射线未命中。保留原断言和实现，[独立复测](Evidence/Combat-C7a-UiRetest-2026-12-29.xml) 12/12，其中首领 9 项、界面 3 项。720p、1080p、1440p 各保存 9 张页面截图，[1440p 死亡页](Evidence/Combat-C7a-UiRetest-2026-12-29-Editor/Layout/2560x1440/Death.png)按钮可见。 [相同代码全量复测](Evidence/Combat-C7a-FullRetest-2026-12-29.xml) 407/407，0 跳过。相对 C6b 保留全部 398 项，新增 9 项。首次 UI 失败原因未定位，待实体点击复核。

**Windows64 Mono 开发版**

[构建报告](Evidence/Combat-C7a-7d294372ec194194a0bd5d8795094082-20261229-123221-577/Combat-C7a-BuildResult.json) 的 GUID 为 `7d294372ec194194a0bd5d8795094082`，0 错误，1 条 Unity Services 未关联项目提示。[首领试玩](../Builds/Windows/UnityARPG-20261229-043124-394/BossPreview.cmd)使用的参数为 `-unityarpg-boss`。已检查启动文件内容，自动化直接向独立程序传递参数。验证中以固定 1/60 秒步长模拟键鼠和焦点变化，没有测量实际帧率。

| 外观 | 默认练习与配置 | 重启后首领与改键 | 实测首刀 |
|---|---|---|---|
| 武士骨架 | [137 条通过](Evidence/Combat-C7a-7d294372ec194194a0bd5d8795094082-20261229-123221-577/PlayerRun.json) | [35 条通过](Evidence/Combat-C7a-7d294372ec194194a0bd5d8795094082-20261229-123221-577/Relaunch.json) | 停步 1.6500 米，至收招累计 4.2333 秒，命中一次 |
| 灰盒 | [137 条通过](Evidence/Combat-C7a-7d294372ec194194a0bd5d8795094082-20261229-123322-499/PlayerRun.json) | [35 条通过](Evidence/Combat-C7a-7d294372ec194194a0bd5d8795094082-20261229-123322-499/Relaunch.json) | 停步 1.6500 米，至收招累计 4.2333 秒，命中一次 |

从主菜单开始练习，走进警戒圈。接近中失焦，恢复后保持原接战起点。收招后玩家剩 90 生命，重开恢复满血和出生点，首领重新待机。七处战斗取样与首领记录跨外观相同。[骨架文件](Evidence/Combat-C7a-7d294372ec194194a0bd5d8795094082-20261229-123221-577/FileChecks.json)与[灰盒校验](Evidence/Combat-C7a-7d294372ec194194a0bd5d8795094082-20261229-123322-499/FileChecks.json)核对了程序、运行库和七份配置。独立副本验证改键，故截图中药剂为 J，结束时验证存档已恢复默认并清除。

[出生点待机](Evidence/Combat-C7a-7d294372ec194194a0bd5d8795094082-20261229-123221-577/BossWaiting.png) · [正在接近](Evidence/Combat-C7a-7d294372ec194194a0bd5d8795094082-20261229-123221-577/BossApproach.png) · [第一刀前摇](Evidence/Combat-C7a-7d294372ec194194a0bd5d8795094082-20261229-123221-577/BossStrike.png) · [灰盒前摇](Evidence/Combat-C7a-7d294372ec194194a0bd5d8795094082-20261229-123322-499/BossStrike.png)

**人工待验收**　双击 BossPreview.cmd，点击“开始练习”。先等几秒，再向中央敌人走约 3 米。观察转身和压迫感，在其举刀后侧闪、退远再接近，尝试弹反与居合。检查退出再正常启动 UnityARPG.exe 后仍是原地敌人。另在 1440p 死亡页实测退出按钮。

## 横断与回锋验收

2026-12-29 · C7b · Unity 6000.3.24f1。使用 [BossCombo 场景用例](../Assets/_Game/Tests/PlayMode/PlayerLocomotionTests.BossCombo.cs) 与 [Windows 独立副本验证脚本](../Tools/Verify-CombatConfig.ps1)。覆盖 V09 的第一套连招接续与锁向。更多分支、难度上限和行为权重尚未验证。

| 范围 | 操作与预期 | 实测 |
|---|---|---|
| 每刀独立命中 | 30、60、120 Hz 模拟步长下站在 1.65 米处不防御，回锋生效后绕侧 | 横断扣 10，回锋扣 12，共两次，剩 78 生命。回锋进入收招 0.5 秒后仍未转身或移动，收招后重新接近 |
| 格挡与弹反 | 两次新的 F 点按，另一次提前按住防御 | 连续弹反两次，战意增加 60，敌人架势从 250 降至 210。长按时每刀各扣 20 体力，两种操作都不掉血 |
| 接续决策 | 在接续点分别退远、绕侧、被墙遮挡，检查后再回正面。另测横断落空后及时回正面，再侧移 | 不合法时只有一刀，不重新检查。及时回正面时第二刀成立，随后绕侧可让它落空。两刀均无转向补偿 |
| 抢占与恢复 | 弹反打空 20 点架势、受击打断、居合反击、死亡、禁用、重开、失焦 | 破势或普通受击中断后无延迟回锋。一级居合花费 100 战意、实际扣敌人 40 生命并中断横断。暂停冻结，恢复后正常接续。禁用复位刀身，重开序号和当前段归零 |
| 调参与异常 | 两刀各改为 0.1 秒前摇、0.05 秒生效，模拟 0.25 秒大帧。缩小接续半径并注入错误配置 | 两刀分别造成 4、7 伤害，各命中一次。接续半径 1.4 米时只打出 9 伤害的横断。错误类型、未知字段、非法角度、时长或不完整向量使整组回退。关闭连招恢复单击 |

**Editor 复测**　[首轮](Evidence/Combat-C7b-Combo-2026-12-29.xml) 22/24。大帧会跨越完整短前摇，另一个用例在最后生效采样结算前将玩家移回正面。按实际 Update 与 LateUpdate 时序调整两处测试后，[专项复测](Evidence/Combat-C7b-Retest-2026-12-29.xml) 24/24。补充居合中断并微调刀柄后，[全量](Evidence/Combat-C7b-Full-2026-12-29.xml) 418/418，0 跳过，保留 C7a 的 407 项并新增 11 项。随后仅调整独立版验证脚本对收招的取样，重新构建验证。

**Windows 复测**　[首版验证记录](Evidence/Combat-C7b-Probe-2026-12-29.json) 中两刀及连续弹反通过，退远检查失败。原检查在动作结束后的下一帧同时断言出刀数、命中数及位置，该帧已经允许恢复接近。改成攻击期间逐帧测最大位移和转角，并单独检查收招后追击。[新构建](Evidence/Combat-C7b-b575c894d1d74f638057eaece9ec46b1-20261229-133511-120/Combat-C7b-BuildResult.json) 的 GUID 为 `b575c894d1d74f638057eaece9ec46b1`，0 错误，1 条 Unity Services 未关联项目提示。固定 1/60 秒模拟，未测实际性能。

| 角色外观 | 默认练习 | 首领与跨进程改键 | 战斗结果 |
|---|---|---|---|
| 武士骨架 | [137 条通过](Evidence/Combat-C7b-b575c894d1d74f638057eaece9ec46b1-20261229-133511-120/PlayerRun.json) | [48 条通过](Evidence/Combat-C7b-b575c894d1d74f638057eaece9ec46b1-20261229-133511-120/Relaunch.json) | 停步 1.6500 米，两刀间隔 0.5700 秒，接战至首套收招 4.7833 秒 |
| 灰盒 | [137 条通过](Evidence/Combat-C7b-b575c894d1d74f638057eaece9ec46b1-20261229-133918-497/PlayerRun.json) | [48 条通过](Evidence/Combat-C7b-b575c894d1d74f638057eaece9ec46b1-20261229-133918-497/Relaunch.json) | 与骨架相同，七处原战斗取样与首领记录均一致 |

共三轮。第一轮两刀实际命中，第二轮两次点按弹反，第三轮后退使横断落空，累计出刀五次。第三轮攻击期间最大位移 0.0000 米、转角 0.000 度，收招后恢复接近。已核对[骨架版文件](Evidence/Combat-C7b-b575c894d1d74f638057eaece9ec46b1-20261229-133511-120/FileChecks.json)和[灰盒版文件](Evidence/Combat-C7b-b575c894d1d74f638057eaece9ec46b1-20261229-133918-497/FileChecks.json)中的程序、运行库和七份配置。截图中的药剂 J 属于隔离改键测试，结束后恢复 R。

[侧拉横断](Evidence/Combat-C7b-b575c894d1d74f638057eaece9ec46b1-20261229-133511-120/BossStrike.png) · [低位回锋](Evidence/Combat-C7b-b575c894d1d74f638057eaece9ec46b1-20261229-133511-120/BossReturn.png) · [收招](Evidence/Combat-C7b-b575c894d1d74f638057eaece9ec46b1-20261229-133511-120/BossRecovery.png) · [第二次弹反](Evidence/Combat-C7b-b575c894d1d74f638057eaece9ec46b1-20261229-133511-120/BossParry.png)

**人工待验收**　启动 [BossPreview.cmd](../Builds/Windows/UnityARPG-20261229-053318-122/BossPreview.cmd)，点“开始练习”，向前走约 3 米。近身时分别尝试提前长按 F 和跟随两刀各点按一次 F。再尝试绕侧或后撤，观察首领是否停止接招。记录第二刀起手能否看清、弹反是否跟手、收招时间是否足够反击。脚本通过参数启动独立副本，双击入口和实体键鼠尚未人工操作。

## 首领防守与反击验收

2026-12-29 · C7c。Unity 6000.3.24f1，CombatSandbox 中央敌人。首领模式启用接近、二连击与防守。默认练习仍为原地单击。覆盖 V09 的合法决策和恢复部分，尚未涉及随机权重、行为记忆或多阶段。

### 编辑器验证

[首轮专项 30/30](Evidence/Combat-C7c-Defense-2026-12-29.xml)。加入同帧跨过格挡结束和轻击生效的两种时序后，[完整 PlayMode 427/427](Evidence/Combat-C7c-Full-2026-12-29.xml)，C7b 的 418 项全部保留。最终剑位与 Windows 验证取样调整后，[首领和配置专项复测 31/31](Evidence/Combat-C7c-DefenseRetest-2026-12-29.xml)。见 [BossDefense 测试](../Assets/_Game/Tests/PlayMode/PlayerLocomotionTests.BossDefense.cs)。

| 操作与预期 | 结果 |
|---|---|
| 30、60、120 三档模拟步长，等横剑举稳后点轻一，只消耗一次接触 | 三档均为玩家战意 +5，首领架势 250 → 245、生命不变。反击只出一刀，玩家三次累计损失 34 生命。再起手为横断 |
| 反击前点 F，或锁向后移出范围 | 弹反后战意共 35、首领架势 225。侧移脱离时首领未追转，玩家仍只受原两刀伤害 |
| 首领架势上限降至 5，再挡轻一 | 保留半额战意，首领立即破势，没有反击 |
| 举剑未稳、侧后方、后撤中注入近战接触 | 均受伤、中断。大步长跨过窗口时按实际接触先后分别给 5、10 战意 |
| 空等或格挡后拉远、绕侧、加入遮挡 | 都后撤。空地退 0.90 米，后方留 0.40 米空隙时退约 0.38 米，随后可再接近 |
| 失焦、禁用、玩家死亡、重开及配置错误 | 暂停不消耗窗口，禁用清空待反击，死亡停止位移，重开清空状态。非法字段或数值整组回退，关闭防守保留二连击 |

### Windows 复测

[最终构建](Evidence/Combat-C7c-140a41e66e82462e9a5885cefcc17986-20261229-143339-162/Combat-C7c-BuildResult.json) 为 Windows64 Mono 开发版，GUID `140a41e66e82462e9a5885cefcc17986`，175465808 字节，0 错误，1 条 Unity 云服务项目未关联警告。首轮截图中玩家头部遮挡了大部分[腰前横剑](Evidence/Combat-C7c-0c49282c9b8b4c23af0d34f13d2870e4-20261229-142756-665/BossGuard.png)。将剑举至肩前，撤步时向身侧收剑，重新构建并复测。两次构建对应外观的检查条目、结果和七份配置摘要一致。

| 玩家外观 | 默认练习及配置重载 | 首领试玩及跨进程设置 | 文件核验 |
|---|---|---|---|
| 骨架 | [137 条通过](Evidence/Combat-C7c-140a41e66e82462e9a5885cefcc17986-20261229-143339-162/PlayerRun.json) | [60 条通过](Evidence/Combat-C7c-140a41e66e82462e9a5885cefcc17986-20261229-143339-162/Relaunch.json) | [构建与配置](Evidence/Combat-C7c-140a41e66e82462e9a5885cefcc17986-20261229-143339-162/FileChecks.json) |
| 灰盒 | [137 条通过](Evidence/Combat-C7c-140a41e66e82462e9a5885cefcc17986-20261229-143426-328/PlayerRun.json) | [60 条通过](Evidence/Combat-C7c-140a41e66e82462e9a5885cefcc17986-20261229-143426-328/Relaunch.json) | [构建与配置](Evidence/Combat-C7c-140a41e66e82462e9a5885cefcc17986-20261229-143426-328/FileChecks.json) |

通过独立副本模拟键鼠，固定 1/60 秒步长，首领入口使用与启动脚本相同的 `-unityarpg-boss` 参数。两种外观都在 1.65 米停步。第一轮双刀间隔 0.57 秒，玩家损失 22 生命。首领格挡落空后退 0.90 米。第二轮连续弹反两次后打轻一，战意由 60 到 65，首领架势由 210 到 205。此时尚在架势自然恢复延迟内。反击前摇不伤人，反击一次扣 12。第三轮拉远，横断收招结束后再接近，累计出刀 6 次，命中 3 次。战斗取样与配置校验一致，两种外观分别重开后恢复待机。

[肩前横剑](Evidence/Combat-C7c-140a41e66e82462e9a5885cefcc17986-20261229-143339-162/BossGuard.png) · [反击前摇](Evidence/Combat-C7c-140a41e66e82462e9a5885cefcc17986-20261229-143339-162/BossCounter.png) · [侧收后撤](Evidence/Combat-C7c-140a41e66e82462e9a5885cefcc17986-20261229-143339-162/BossRetreat.png) · [灰盒对照](Evidence/Combat-C7c-140a41e66e82462e9a5885cefcc17986-20261229-143426-328/BossGuard.png)。截图中 J 来自隔离的跨进程改键测试，默认喝药仍是 R。

**人工待验收**　双击 [BossPreview.cmd](../Builds/Windows/UnityARPG-20261229-063008-917/BossPreview.cmd)，点“开始练习”，向前走约 3 米。分别试着在回锋收招时抢攻、等横剑举稳后轻击再弹反、保持不出手观察撤步。关注举剑与反撩是否好辨认，反击是否给足反应时间，首领是否过于频繁地后撤。双击启动、实际键鼠手感和目标帧率仍待人工确认。

## 首领第一阶段分支验收

2026-12-29 · C7d。Unity 6000.3.24f1，CombatSandbox 中央敌人，首领试玩使用 EnemyAttack.json 中的 bossBranches。主要验证 V09 的候选合法性、限定朝向、冷却、连段上限和固定种子复现。仍未验证行为记忆、多阶段或三档难度。

### 编辑器回归

[既有专项 33/33](Evidence/Combat-C7d-Baseline-2026-12-29.xml)。[新增首轮 8/9](Evidence/Combat-C7d-Branches-2026-12-29.xml)，关闭分支时显式传入与回锋收招等长的 linkDelay 没有触发预期的配置回退。修正显式时刻校验，保留旧配置省略整段时的兼容性。追加回锋破势和跳劈遇矮墙用例后，[专项复测 44/44](Evidence/Combat-C7d-Retest-2026-12-29.xml)，[完整 PlayMode 438/438](Evidence/Combat-C7d-Full-2026-12-29.xml)。与 C7c 比对保留全部 427 项，新增 [11 项第一阶段测试](../Assets/_Game/Tests/PlayMode/PlayerLocomotionTests.BossBranches.cs)。

| 步骤与预期 | 实际 |
|---|---|
| 固定种子 76，正面 1.65 米，模拟 30、60、120 三档步长 | 首套横断、回锋、裂地扣 40 生命。第二套两刀后收招，累计扣 62 |
| 候选仅留沉锋，观察停剑再点 F | 停顿时刀位不变，弹反增加 30 战意，削 20 架势 |
| 回锋起手后绕到背面，另一次在回天前离开范围 | 覆盖背面，移出范围后未命中。首领根朝向不追转 |
| 拉到 3.6 米引出贯阵，再试侧移或在路径加入墙体 | 空地沿锁定方向推进 2.15 米，命中扣 16。横移可躲开，新墙能阻挡 |
| 正面贴至 1.25 米引出崩肩，按住 F 和短点释放分别验证 | 持防不受伤，短点松开未弹反，受伤 9 并退约 0.8 米。禁识破属性已核对，未以实际居合单独复测该招 |
| 正面 5 米引出坠山，测试空中暂停、死亡和 0.25 秒步长下新增矮墙 | 空中冻结，正常推进 3.55 米，落地后扣 26。死亡落地，矮墙阻挡且移位后不追转 |
| 限制两刀、无候选、超距、遮挡、回锋破势或关闭分支 | 第三招均未出现。冷却期间不会重复突刺，重开恢复第一轮。坏值整组回退 |

### Windows 独立验证

[首轮重启报告](Evidence/Combat-C7d-Facing-2026-12-29/PlayerRun.json) 在沉锋弹反处失败。[当时画面](Evidence/Combat-C7d-Facing-2026-12-29/BossDelayed.png) 显示按 S 退远后玩家背对首领。完整回归后仅调整独立验证脚本，退远后模拟中键锁定，检查目标与朝向，再按原有时刻点 F。保留原防御角度和弹反时窗。

[最终构建](Evidence/Combat-C7d-0ab8cf3b2f9240b8a67e9cfe22550ed2-20261229-162538-166/Combat-C7d-BuildResult.json) 为 Windows64 Mono 开发版，GUID `0ab8cf3b2f9240b8a67e9cfe22550ed2`，175486389 字节，0 错误，1 条 Unity 云服务项目关联警告。独立副本以固定 1/60 秒步长模拟键鼠，使用与启动脚本相同的 `-unityarpg-boss` 参数。两种外观的七份配置、程序和运行库摘要已核对，战斗取样一致。

| 玩家外观 | 原地练习、设置与配置 | 重启、首领及改键 | 文件核验 |
|---|---|---|---|
| 骨架 | [137 条通过](Evidence/Combat-C7d-0ab8cf3b2f9240b8a67e9cfe22550ed2-20261229-162538-166/PlayerRun.json) | [71 条通过](Evidence/Combat-C7d-0ab8cf3b2f9240b8a67e9cfe22550ed2-20261229-162538-166/Relaunch.json) | [摘要](Evidence/Combat-C7d-0ab8cf3b2f9240b8a67e9cfe22550ed2-20261229-162538-166/FileChecks.json) |
| 灰盒 | [137 条通过](Evidence/Combat-C7d-0ab8cf3b2f9240b8a67e9cfe22550ed2-20261229-163035-436/PlayerRun.json) | [71 条通过](Evidence/Combat-C7d-0ab8cf3b2f9240b8a67e9cfe22550ed2-20261229-163035-436/Relaunch.json) | [摘要](Evidence/Combat-C7d-0ab8cf3b2f9240b8a67e9cfe22550ed2-20261229-163035-436/FileChecks.json) |

首套 1.65 米停步，两刀命中相隔 0.57 秒，第三招裂地命中，防守落空后退 0.90 米。第二套双弹反，轻一被挡后玩家获 5 战意，首领损失 5 架势，反击扣 12 生命。随后退远令横断落空，重新锁定并弹反下一套的沉锋。累计出刀 10 次，实际命中 6 次，玩家剩 26 生命、95 战意。重开后恢复待机。其余四个分支由 PlayMode 覆盖。

[裂地举剑](Evidence/Combat-C7d-0ab8cf3b2f9240b8a67e9cfe22550ed2-20261229-162538-166/BossCleave.png) · [沉锋停剑](Evidence/Combat-C7d-0ab8cf3b2f9240b8a67e9cfe22550ed2-20261229-162538-166/BossDelayed.png) · [灰盒对照](Evidence/Combat-C7d-0ab8cf3b2f9240b8a67e9cfe22550ed2-20261229-163035-436/BossDelayed.png) · [收招](Evidence/Combat-C7d-0ab8cf3b2f9240b8a67e9cfe22550ed2-20261229-162538-166/BossRecovery.png)。截图中 J 来自隔离的改键实验，默认喝药仍用 R。

**人工待验收**　双击 [BossPreview.cmd](../Builds/Windows/UnityARPG-20261229-082337-460/BossPreview.cmd)，开始练习后向中央敌人走约 3 米，分别尝试正面锁定、绕侧、贴身及拉开距离。观察直劈与停剑能否分清、崩肩是否有足够预兆、远距落点能否躲开。锁定时沉锋剑尖在该视角与顶部 HUD 下缘部分重合，正式动作与 HUD 需复核。实际按键、双击入口及目标帧率尚未人工验收。

## 首领骨架与握剑验收

2026-12-29，Unity 6000.3.24f1。Editor 首次采样验证 9 个蒙皮部件。第一轮 41/42，在失焦当帧仍采样一次。改用 timeScale 和帧步长共同冻结，抬高蓄力，前移格挡握点避免大剑藏进头盔。[专项 43/43](Evidence/Combat-G4e-Guard-2026-12-29.xml)，[完整 441/441](Evidence/Combat-G4e-Full-2026-12-29.xml)，原 438 项均在。60 Hz 三刀命中 3 次共 40，右手最大抬升 0.612 米，两手握点最大偏差约 0.34 毫米。沉锋停剑 11 帧未提前命中。闪色、切换、死亡和重开通过。

完整 PlayMode 后首个 Windows 版本发现独立版的 Generic 采样必须有 Animator。已给骑士单独添加无控制器、无根运动的 Animator。批处理下 Renderer.isVisible 在截图之前返回假，改为核对渲染开关与转角，另看截图。以上修复以 Windows 复测为准，新增 Animator 断言随 C8a 合并复核。

- 最终开发版 `85c26f9a7e854ed9ae8c65b222554344`。0 错误，1 条已有 ServicesCore 未关联项目提示。[骑士](Evidence/Combat-G4e-85c26f9a7e854ed9ae8c65b222554344-20261229-223251-151/Relaunch.json)与[灰盒](Evidence/Combat-G4e-85c26f9a7e854ed9ae8c65b222554344-20261229-223318-302/Relaunch.json)各通过 137 项主流程和 73 项重启检查。[校验记录](Evidence/Combat-G4e-85c26f9a7e854ed9ae8c65b222554344-20261229-223318-302/FileChecks.json)确认同版、七份配置已恢复，7 条玩家和 3 条首领取样一致。首组距离 1.65 米、收招 5.8167 秒、退步 0.9 米。首领横断实测右手相对身体移动，灰盒实测刀身侧拉。
- [沉锋](Evidence/Combat-G4e-85c26f9a7e854ed9ae8c65b222554344-20261229-223251-151/BossDelayed.png) · [格挡](Evidence/Combat-G4e-85c26f9a7e854ed9ae8c65b222554344-20261229-223251-151/BossGuard.png) · [灰盒横断](Evidence/Combat-G4e-85c26f9a7e854ed9ae8c65b222554344-20261229-223318-302/BossStrike.png)。验证流程临时把喝药改为 J，默认仍为 R。
- 人工待验。运行 BossPreview.cmd，观察锁定和自由视角下的握剑、脚步、回锋接续、格挡与沉锋停顿。贴身时主角头部会遮挡一部分剑柄，锁定栏也可能覆盖剑尖。检查是否影响读招。

## 正面处决验收

2026-12-29，Unity 6000.3.24f1。[C8a 合并专项 8/8](Evidence/Combat-C8a-Pair-2026-12-29.xml)，含 G4e 独立版补入的 Animator 断言和架势回归。低架势测试局实测正面轻击、侧面追加伤害、过远、背向与隔墙拒绝，处决中暂停继续、击杀、非致命起身、停用和重开。[提示](Evidence/Combat-C8a-Pair-2026-12-29-Editor/Boss/ExecutionReady.png) · [刺入](Evidence/Combat-C8a-Pair-2026-12-29-Editor/Boss/ExecutionContact.png)。贴身正后方拍摄时主角会挡住刀尖。该轮未单独构建 Windows。

## 投技与半血转换验收

2026-12-30，Unity 6000.3.24f1。[投技首轮 11/11](Evidence/Combat-C8b-Grab-2026-12-30.xml)。调整抓取间距和镜头后，[合并专项 23/23](Evidence/Combat-C8c-Phase-2026-12-30.xml)。包含处决、骨架、第一阶段分支和半血处理。持防被抓后抬升期间不扣血，落地一次由 78 扣到 50。验证移动脱离、闪避、暂停、停用、致命和重开。转阶段默认测试 2500 生命，精确半血撤销前摇，继续扣伤和死亡优先。低血量测试局用 99% 阈值让破势与过线同时发生，等待非致命处决和起身后只切一次阶段。该局截图的 100 生命和 5 架势为专项参数。

[提起](Evidence/Combat-C8c-Phase-2026-12-30-Editor/Boss/GrabLift.png) · [摔落](Evidence/Combat-C8c-Phase-2026-12-30-Editor/Boss/GrabDown.png) · [处决](Evidence/Combat-C8c-Phase-2026-12-30-Editor/Boss/ExecutionContact.png) · [转阶段](Evidence/Combat-C8c-Phase-2026-12-30-Editor/Boss/Awakening.png)。左右握点和两人头部近景仍需人工复核。该轮没有独立验证实际居合识破帧与抓取重合。

## 二阶段招式验收

2026-12-30，Unity 6000.3.24f1。[合并专项 12/12](Evidence/Combat-C8d-Moves-2026-12-30.xml)，包含阶段、抓取与处决。指定候选验证狂刃五段连续弹反、血月飞行命中、妖威延迟爆发、天陨离开落点。场景取样见[血月](Evidence/Combat-C8d-Moves-2026-12-30-Editor/Boss/Moon.png)、[妖威裂地](Evidence/Combat-C8d-Moves-2026-12-30-Editor/Boss/Rift.png)、[天陨](Evidence/Combat-C8d-Moves-2026-12-30-Editor/Boss/Meteor.png)。剑气弧线是辅助读招的表现，伤害按连续扫掠的盒体结算。近镜头偶有剑尖出画，仍需人工确认可读性。

## 双阶段首领交付验证

2026-12-30，Unity 6000.3.24f1。首次 [PlayMode 453/454](Evidence/Combat-C8e-Full-2026-12-30.xml)，保留 G4e 全部 441 项，新增 13 项。追药测试在 1.4 秒要求结束 1.5 秒的动作，改为跟随配置剩余时间等待后[合并复测 25/25](Evidence/Combat-C8e-Combined-2026-12-30.xml)。三档上限、困难四刀、格挡偏好衰减和追药反应通过。没有把复测折算成新的全量通过。

首个 Windows 包的重开检查沿用了普通靶固定 100 生命，首领实际为 2500。验证改为本局上限加初始阶段，普通靶仍要求 100。重建 Windows64 Mono 开发版，0 错误，1 警告。[骨架](Evidence/Combat-C8e-539763d2e38345829059064cf0951776-20261230-161559-370/PlayerRun.json)和[灰盒](Evidence/Combat-C8e-539763d2e38345829059064cf0951776-20261230-161654-553/PlayerRun.json)各通过 137 条，[首领跨进程](Evidence/Combat-C8e-539763d2e38345829059064cf0951776-20261230-161559-370/Relaunch.json)各通过 78 条。核对可执行文件、程序集、7 个配置文件和[双版本取样](Evidence/Combat-C8e-539763d2e38345829059064cf0951776-20261230-161654-553/FileChecks.json)。普通首领首组间隔 0.5700 秒，后撤 0.9000 米。测试注入伤害降至 1249，确认[觉醒](Evidence/Combat-C8e-539763d2e38345829059064cf0951776-20261230-161559-370/BossAwakening.png)和[第二阶段](Evidence/Combat-C8e-539763d2e38345829059064cf0951776-20261230-161559-370/BossSecond.png)只恢复架势。上述结果来自自动输入和定点验证，未做整局通关、难度平衡或目标帧率验收。

## 训练与三档挑战交付验证

2026-12-30，Unity 6000.3.24f1。[C9c 44/50](Evidence/Combat-C9c-Modes-2026-12-30.xml) 暴露胜利页状态遗漏和下一局沿用难度，修正为单次消费。随后 [C9d 72/73](Evidence/Combat-C9d-Modes-2026-12-30.xml) 中定招抓取未及时起手。区分贴身停步与真实攻击距离，复测固定 60 Hz。最终 [PlayMode 457/457](Evidence/Combat-C9d-Full-2026-12-30.xml)。包含辅助开关、指定抓取、挑战切换与加载失败、胜利换难度、失败重试、同归于尽的战斗结算和数字按实际伤害显示。

Windows64 Mono 开发版，0 错误，1 警告。[骨架](Evidence/Combat-C9d-e36651d7474a49849338814ae7008dd6-20261230-224325-351/PlayerRun.json)和[灰盒](Evidence/Combat-C9d-e36651d7474a49849338814ae7008dd6-20261230-224347-626/PlayerRun.json)各通过 139 条，[跨进程](Evidence/Combat-C9d-e36651d7474a49849338814ae7008dd6-20261230-224325-351/Relaunch.json)各 91 条。1280×720 启动，定点截图按 1920×1080 输出。[训练选项](Evidence/Combat-C9d-e36651d7474a49849338814ae7008dd6-20261230-224325-351/Training.png) · [难度](Evidence/Combat-C9d-e36651d7474a49849338814ae7008dd6-20261230-224325-351/Difficulty.png) · [未锁定首领双条](Evidence/Combat-C9d-e36651d7474a49849338814ae7008dd6-20261230-224325-351/Challenge.png) · [胜利](Evidence/Combat-C9d-e36651d7474a49849338814ae7008dd6-20261230-224325-351/Victory.png) · [失败](Evidence/Combat-C9d-Full-2026-12-30-Editor/Modes/Defeat.png) · [设置](Evidence/Combat-C9d-Full-2026-12-30-Editor/Modes/Settings.png)。通过注入最后一击检查结算，不能作为实际通关用时。挑战同归于尽界面未独立取样，实体输入、不同窗口全流程和难度平衡待验收。

## 对局统计与导出验收

2026-12-30，Unity 6000.3.24f1。[44 项合并专项](Evidence/Combat-C10c-Records-2026-12-30.xml)全部通过。真实按键触发同刻致命交换，两方各扣 10；普通轻击命中一次、双方均死亡。困难档连续弹反两刀、过半血后注入终结伤害，实际总扣血 3200，二阶段时长大于零。检查未接战、换难度与中止。存档测试覆盖写入失败后重试、同秒多局、重复写入、跨日、损坏记录、旧字段和 CSV 行数。随后看图发现结算 UI 读取整场累计，含接战前预置的 90 点测试伤害，已改为读取记录并加断言，后续全量复核。

Windows64 开发版 [骨架](Evidence/Combat-C10c-1ea72da807dc4b3cbb379134ab104823-20261230-230421-250/PlayerRun.json)与[灰盒](Evidence/Combat-C10c-1ea72da807dc4b3cbb379134ab104823-20261230-230438-597/PlayerRun.json)主流程各 140 条，[重启](Evidence/Combat-C10c-1ea72da807dc4b3cbb379134ab104823-20261230-230421-250/Relaunch.json)各 97 条，进程退出码均为 0。[对照](Evidence/Combat-C10c-1ea72da807dc4b3cbb379134ab104823-20261230-230438-597/FileChecks.json)保留 7 项动作取样和首领分支数据。主菜单实际 1280×720，重启后分别为 1920×1080 和 1600×900。通过按钮导出，独立脚本校验[验证用 JSON](Evidence/Combat-C10c-1ea72da807dc4b3cbb379134ab104823-20261230-230421-250/BattleRecords/ca5775e1afe24da29184cb2477e53d33.json)和 [CSV](Evidence/Combat-C10c-1ea72da807dc4b3cbb379134ab104823-20261230-230421-250/BattleRecords/Battles-20261230-150430-246-9e63d6eeac9246d9b16efc14bd0a37a5.csv)局号一致、困难胜利与伤害一致。[导出画面](Evidence/Combat-C10c-1ea72da807dc4b3cbb379134ab104823-20261230-230421-250/History.png)为验证模式，注入 3200 伤害，不能用于评价真实通关时间。

## 太刀动作与反馈合并复测

2026-12-30，Unity 6000.3.24f1，Editor 图形批处理，PlayMode。[第一次专项](Evidence/Combat-C11b-Feedback-2026-12-30.xml) 2 项通过、29 项失败。组件字段构造 MaterialPropertyBlock 被 Unity 拒绝，改到组件初始化时创建。[第二次专项](Evidence/Combat-C11b-Contact-2026-12-30.xml) 30 项通过、1 项失败。天陨检查放在默认训练的同帧致命交换用例，切四次实际是贯阵。将它移至固定投技后再切四项，并加长弹反火花的可见范围。[全量复测](Evidence/Combat-C11d-Full-2026-12-30.xml) 461/461 通过，跳过 0，耗时 323.63 秒。以下截图和关节偏差来自全量运行。

- 在 60 Hz 固定模拟步长依次按四次轻击、一次重击。比较第三刀、第四刀和突刺的前摇与生效阶段，以及另两项派生测试中的出刀。8 个关键姿态右手误差读数均为 0.0000 米，左手最大约 0.0029 米，均在 0.025 米阈值内。抽样仅代表当前演员和时刻。[第三刀](Evidence/Combat-C11d-Full-2026-12-30-Editor/Character/Light3ContactFront.png) · [第四刀](Evidence/Combat-C11d-Full-2026-12-30-Editor/Character/Light4ContactSide.png) · [突刺](Evidence/Combat-C11d-Full-2026-12-30-Editor/Character/ThrustContactSide.png) · [追风斩](Evidence/Combat-C11d-Full-2026-12-30-Editor/Character/PursuitSide.png) · [断势斩](Evidence/Combat-C11d-Full-2026-12-30-Editor/Character/BreakerFront.png)
- 困难挑战连续弹反两刀，实测两次成功、第二次启用 10 条火花。固定擒身摔击后切至天陨，预警在前摇期间可见。[连弹](Evidence/Combat-C11d-Full-2026-12-30-Editor/Modes/Parry.png) · [训练天陨](Evidence/Combat-C11d-Full-2026-12-30-Editor/Modes/Meteor.png) · [二阶段血月](Evidence/Combat-C11d-Full-2026-12-30-Editor/Boss/Moon.png)
- 检查[处决刺入](Evidence/Combat-C11d-Full-2026-12-30-Editor/Boss/ExecutionContact.png)、[抓起](Evidence/Combat-C11d-Full-2026-12-30-Editor/Boss/GrabLift.png)和[摔击落地](Evidence/Combat-C11d-Full-2026-12-30-Editor/Boss/GrabDown.png)。近身正后方视角存在头部遮挡，仍需从侧面和锁定镜头实玩检查穿插。截图和组件状态均不能验证扬声器听感。

## C11 Windows 运行与交付

2026-12-30，Unity 6000.3.24f1，Windows64 Mono 开发版，[构建记录](Evidence/Combat-C11d-5017cca5305d4559b2b693216dc24d97-20261230-233918-342/Combat-C11d-BuildResult.json)，GUID `5017cca5305d4559b2b693216dc24d97`。构建 0 错误、1 条未关联 Unity Dashboard 项目 ID 的警告。CPU i7-12650H，RTX 4060 Laptop，Direct3D 11，PC 画质，系统内存 16088 MB，显存 7956 MB。通过 [Verify-CombatConfig.ps1](../Tools/Verify-CombatConfig.ps1) 对同一构建做两套独立副本，主流程窗口 1280×720，直道和重启进程 1920×1080。全程图形批处理、模拟键鼠与焦点回调。

1. 使用实际主菜单进入练习，直道测量单独运行，关闭敌人主动攻击。另开进程走配置变更、回退、还原和治疗改键。再重启进入困难挑战，检查战绩、导出、跨进程改键和双阶段首领。常规验证固定 1/60 秒步长，下面两项实测取消该固定步长，关闭垂直同步。
2. [骨架主流程](Evidence/Combat-C11d-5017cca5305d4559b2b693216dc24d97-20261230-233918-342/PlayerRun.json)和[灰盒主流程](Evidence/Combat-C11d-5017cca5305d4559b2b693216dc24d97-20261230-234015-400/PlayerRun.json)各通过 140 条，[骨架重启](Evidence/Combat-C11d-5017cca5305d4559b2b693216dc24d97-20261230-233918-342/Relaunch.json)和[灰盒重启](Evidence/Combat-C11d-5017cca5305d4559b2b693216dc24d97-20261230-234015-400/Relaunch.json)各通过 100 条。主程序、运行库、7 份配置与 GUID 经脚本校验。[两种表现对照](Evidence/Combat-C11d-5017cca5305d4559b2b693216dc24d97-20261230-234015-400/FileChecks.json)的 7 项动作与 3 项首领样本相同。5 次独立进程均正常结束。
3. [挑战结算](Evidence/Combat-C11d-5017cca5305d4559b2b693216dc24d97-20261230-233918-342/Victory.png)、[历史](Evidence/Combat-C11d-5017cca5305d4559b2b693216dc24d97-20261230-233918-342/History.png)、[验证 JSON](Evidence/Combat-C11d-5017cca5305d4559b2b693216dc24d97-20261230-233918-342/BattleRecords/97a598e9a0c0428b824e872af5d13b3f.json)和 [CSV](Evidence/Combat-C11d-5017cca5305d4559b2b693216dc24d97-20261230-233918-342/BattleRecords/Battles-20261230-154005-652-3ec2149d6c9945d8a2a471a996981022.csv)来自隔离目录，校验单局 ID、困难胜利与 3200 伤害。由验证入口注入致命伤害，不能据此评估通关难度或时间。

### 任务书第八项直道位移

[骨架实测原始数据](Evidence/Combat-C11d-5017cca5305d4559b2b693216dc24d97-20261230-233918-342/Movement.json)共 32 条检查通过，包含锁定、切换、失焦冻结与手动恢复。[锁定画面](Evidence/Combat-C11d-5017cca5305d4559b2b693216dc24d97-20261230-233918-342/LockedView.png)。每档等待 2 秒后直行，0.6 秒后确认匀速，采到游戏时间至少两秒。原始距离乘 2 再除以实际游戏秒数。全程无侧向碰撞。用未舍入数据计算三档最大值与最小值之差除以最小值，步行 0%，奔跑小于 0.00001%，均低于 5% 限值。

| 模式 | 请求 FPS | 帧数 | 游戏秒 | 实际秒 | 实测 FPS | 原始米 | 两秒等效米 |
|---|---:|---:|---:|---:|---:|---:|---:|
| 步行 | 30 | 60 | 2.002 | 2.002 | 29.964 | 7.009 | 7.000 |
| 奔跑 | 30 | 60 | 2.000 | 2.000 | 29.996 | 11.000 | 11.000 |
| 步行 | 60 | 120 | 2.000 | 2.000 | 59.985 | 7.002 | 7.000 |
| 奔跑 | 60 | 120 | 2.007 | 2.007 | 59.802 | 11.037 | 11.000 |
| 步行 | 120 | 240 | 2.006 | 2.006 | 119.668 | 7.020 | 7.000 |
| 奔跑 | 120 | 240 | 2.001 | 2.001 | 119.942 | 11.006 | 11.000 |

### 困难挑战短时采样

进入战斗后玩家停步，首领自主接近并攻击。按 30、60、120 FPS 顺序设置，每档预热 0.35 秒，逐帧记录协程恢复之间的实时时差，累计至少两秒，按升序取最接近上方名次的第 50 和 95 百分位。每段期间不主动截屏。原始数据在两份重启报告的 `challengeFrames`。不同目标帧率对应不同战斗时段，仅供观察该设备的短时帧间隔。未测 GPU 单帧时长、长时间运行、实际键鼠延迟或其他设备表现。

| 表现 | 请求 FPS | 帧数 | 实测 FPS | P50 毫秒 | P95 毫秒 | 最大毫秒 | 本段受击 |
|---|---:|---:|---:|---:|---:|---:|---:|
| 骨架 | 30 | 60 | 29.975 | 33.337 | 33.788 | 35.188 | 0 |
| 骨架 | 60 | 120 | 59.988 | 16.660 | 16.988 | 17.785 | 3 |
| 骨架 | 120 | 240 | 119.832 | 8.325 | 8.643 | 9.692 | 0 |
| 灰盒 | 30 | 60 | 29.999 | 33.331 | 33.566 | 33.845 | 0 |
| 灰盒 | 60 | 120 | 59.988 | 16.675 | 16.938 | 17.223 | 3 |
| 灰盒 | 120 | 240 | 119.939 | 8.348 | 8.604 | 8.791 | 0 |

### C11 人工试玩清单

所有项目均待人工验收。请记录构建 GUID、分辨率、难度、招式、操作顺序和观察到的异常。

1. 开始练习，按 Esc 选择“横断与回锋”并重新训练。先长按 F，再尝试每次接触前松开重按 F。确认两次金色火花、音色和节奏可辨，暂停后没有残音，调整音量有效。
2. 在练习中打开无限战意，轻击收招时同时按轻重击，双键都松开。出现“已收刀”后，分别用左键拔刀和右键识破。关闭辅助后观察战意消耗，尝试侧移和贴墙。查看第三刀上撩与第四刀下劈是否容易区分。
3. 分别练习擒身摔击、血月和天陨，再进入普通挑战。检查抓起、破势、正面处决、半血转换、闪避离圈时的视野、穿插和攻击节奏。记录一局自然胜负并核对导出数据。
4. 在 2560×1440 和实际系统缩放下查看死亡页、改键和战绩。前摇时 Alt+Tab，返回后手动继续。检查首击不误触、音量与绑定重启后保留。真实持续性能另做长时间测试。

## C11e 近身取景与终局动作

2026-12-31，Unity 6000.3.24f1 图形批处理。按实际投技、处决、连续弹反和死亡触发点取景。验证即时停战、倒地、复活与菜单衔接，并在相同场景比较角色根节点和相机方向。

- [首轮 33 通过、3 失败](Evidence/Combat-C11e-Motion-2026-12-31.xml)。旧断言要求首领死亡后骨架消失，与新增倒地冲突。另两例在固定模拟步长下到达预定帧时，未缩放的实际时间不足，表现和结果页尚未完成。改用游戏时间，检查失效的碰撞、保留的骨架、落剑、复活后的父节点和重开。保留原灰盒隐藏规则。[修正后 14/14](Evidence/Combat-C11e-Fall-2026-12-31.xml)。
- 复看画面发现远距离倒地时武士头部超出下边缘。降低终局取景中心，将刀刃方向改为沿地面伸展。[最终合并回归](Evidence/Combat-C11f-Delivery-2026-12-31.xml) 68 项全部通过，0 跳过，58.23 秒。包括近身、死亡、双人交互、结算、焦点与记录相关用例。本轮按影响范围合测，上一次全量基线为 [C11d 461/461](Evidence/Combat-C11d-Full-2026-12-30.xml)。
- [连续弹反](Evidence/Combat-C11f-Delivery-2026-12-31-Editor/Modes/Parry.png) · [投技抓起](Evidence/Combat-C11f-Delivery-2026-12-31-Editor/Boss/GrabLift.png) · [处决](Evidence/Combat-C11f-Delivery-2026-12-31-Editor/Boss/ExecutionContact.png) · [武士倒地](Evidence/Combat-C11f-Delivery-2026-12-31-Editor/Modes/SamuraiFall.png) · [同归于尽](Evidence/Combat-C11f-Delivery-2026-12-31-Editor/Modes/DoubleFall.png) · [结果页](Evidence/Combat-C11f-Delivery-2026-12-31-Editor/Modes/MutualDefeat.png)。头部接近时仍有局部遮挡，贴墙、远近切换和实际操作舒适度待人工确认。

## C11f 独立版与持续运行

[构建报告](Evidence/Combat-C11f-fd030972fe814520aa7a8bcb84e23022-20261231-012229-488/Combat-C11f-BuildResult.json)记录的 Windows64 Mono 开发版 GUID 为 `fd030972fe814520aa7a8bcb84e23022`。0 错误，1 条未关联 Unity Dashboard 项目 ID 的警告。i7-12650H、RTX 4060 Laptop、Direct3D 11、PC 画质。以下为带图形的批处理与模拟输入，本机运行。六次进程覆盖一份持续采样、一次移动测量、两套外观的主流程与重新启动。

[骨架](Evidence/Combat-C11f-fd030972fe814520aa7a8bcb84e23022-20261231-012229-488/PlayerRun.json)与[灰盒](Evidence/Combat-C11f-fd030972fe814520aa7a8bcb84e23022-20261231-012326-652/PlayerRun.json)各 140 条主流程检查通过。[骨架重启](Evidence/Combat-C11f-fd030972fe814520aa7a8bcb84e23022-20261231-012229-488/Relaunch.json)与[灰盒重启](Evidence/Combat-C11f-fd030972fe814520aa7a8bcb84e23022-20261231-012326-652/Relaunch.json)各 101 条通过，包括倒地后显示可操作的结算。主窗口 1280×720，重启后 1920×1080。两套外观各自保存隔离的战绩和 CSV，原始配置还原。[对照报告](Evidence/Combat-C11f-fd030972fe814520aa7a8bcb84e23022-20261231-012326-652/FileChecks.json)包含 7 组一致的动作样本和 3 组首领样本。[首领倒地](Evidence/Combat-C11f-fd030972fe814520aa7a8bcb84e23022-20261231-012229-488/KnightFall.png) · [结算](Evidence/Combat-C11f-fd030972fe814520aa7a8bcb84e23022-20261231-012229-488/Victory.png) · [导出](Evidence/Combat-C11f-fd030972fe814520aa7a8bcb84e23022-20261231-012229-488/History.png)。结算是验证入口注入伤害的样本。

### 新构建直道测量

[直道及输入原始记录](Evidence/Combat-C11f-fd030972fe814520aa7a8bcb84e23022-20261231-012229-488/Movement.json) 32 条通过，按任务书第八项相同方法计算，步行与奔跑三档的两秒等效距离相对差均小于 0.001%。

| 状态 | 请求 FPS | 帧数 | 实测 FPS | 游戏秒 | 实际秒 | 距离（米） | 两秒等效（米） |
|---|---:|---:|---:|---:|---:|---:|---:|
| 步行 | 30 | 60 | 29.99 | 2.00070 | 2.00085 | 7.00247 | 7.000000 |
| 奔跑 | 30 | 60 | 30.02 | 2.00015 | 1.99870 | 11.00081 | 11.000000 |
| 步行 | 60 | 120 | 59.99 | 2.00038 | 2.00040 | 7.00134 | 7.000000 |
| 奔跑 | 60 | 120 | 59.98 | 2.00063 | 2.00061 | 11.00345 | 11.000000 |
| 步行 | 120 | 240 | 119.83 | 2.00327 | 2.00282 | 7.01144 | 7.000000 |
| 奔跑 | 120 | 240 | 119.67 | 2.00539 | 2.00550 | 11.02966 | 11.000000 |

### 三分钟连续战斗

复现时运行 `Tools/Verify-CombatConfig.ps1 -Sustained`。独立副本进入普通挑战，默认双方骨架，1920×1080，关闭垂直同步与固定模拟步长，请求 60 FPS。锁定并预热 3 秒，连续记录协程逐帧恢复的实时间隔，测量段不写文件、不截图。完成后统一排序和保存。[逐帧 CSV](Evidence/Combat-C11f-fd030972fe814520aa7a8bcb84e23022-20261231-011742-774-Sustained/FrameIntervals.csv) · [完整报告](Evidence/Combat-C11f-fd030972fe814520aa7a8bcb84e23022-20261231-011742-774-Sustained/PlayerRun.json) · [分布图](Evidence/Combat-C11f-fd030972fe814520aa7a8bcb84e23022-20261231-011742-774-Sustained/FrameTiming.svg)。

| 实测时长 | 帧数 | 平均 FPS | 中位帧间隔 | P95 | P99 | 最长间隔 | 超过 33.33 毫秒 |
|---:|---:|---:|---:|---:|---:|---:|---:|
| 180.011 秒 | 10,793 | 59.96 | 16.674 ms | 17.125 ms | 17.397 ms | 19.129 ms | 0 帧 |

![三分钟逐秒帧间隔](Evidence/Combat-C11f-fd030972fe814520aa7a8bcb84e23022-20261231-011742-774-Sustained/FrameTiming.svg)

以 CSV 帧号和微秒精度的毫秒间隔复算，总时长与报告差小于 0.0001 秒。最长间隔出现在第 26 帧。全程记录到 1 次第 0 代垃圾收集。玩家出刀序号增加 69，首领增加 86，成功弹反 38 次。第 91.354 秒首次观测到二阶段。

本次用脚本模拟轻击、弹反，玩家低生命时累计补充 649 生命，首领未补血。为覆盖二阶段，中段额外扣除首领 821 生命。数据不能用于平衡评估、自然通关时间或真实按键延迟。测量值包含帧率限制与等待，不能据此推断 GPU 的纯渲染耗时或其他设备表现。

## 本地试玩目录核对

运行 `Tools/Prepare-Playtest.ps1 -EvidenceDirectory Docs/Evidence/Combat-C11f-fd030972fe814520aa7a8bcb84e23022-20261231-012229-488` 生成新的演示目录。先检查相同构建的报告、主程序、运行库和七份配置，保留旧目录。当前[试玩入口](../Builds/Windows/Playtest-Combat-C11f-20261231-012941-405/UnityARPG.exe)排除 Unity 标记的 Burst 调试目录，包含[中文说明](../Builds/Windows/Playtest-Combat-C11f-20261231-012941-405/试玩说明.txt)与灰盒启动脚本。已逐文件比较复制前后的 362 份运行文件，SHA-256 全部一致。两个启动脚本已核对参数，正式验证运行在同一构建的独立副本，尚未用物理鼠标双击验收。

## C11g 操作说明与试玩包

2026-12-31，Unity 6000.3.24f1。沿用 C11f 的战斗和终局规则，补充主菜单的招式说明与改键提示，并从独立版菜单验证新入口。重点检查长键名、返回按钮和挑战结算页。按用户要求合并验证，此处和 C11f 的测试范围部分重叠，不能相加作为去重用例总数。

- [Editor 合测](Evidence/Combat-C11g-Guide-2026-12-31.xml) 28/28，0 跳过，32.38 秒。默认键位[操作说明](Evidence/Combat-C11g-Guide-2026-12-31-Editor/MainMenu-UI1-Editor-2026-11-16/Controls.png)，长键名布局分别在 [1280×720](Evidence/Combat-C11g-Guide-2026-12-31-Editor/BindingLongLayout/1280x720/Help.png)、[1920×1080](Evidence/Combat-C11g-Guide-2026-12-31-Editor/BindingLongLayout/1920x1080/Help.png)、[2560×1440](Evidence/Combat-C11g-Guide-2026-12-31-Editor/BindingLongLayout/2560x1440/Help.png)渲染。额外取证[1440p 挑战结算](Evidence/Combat-C11g-Guide-2026-12-31-Editor/Modes/ChallengeResults1440.png)。目录中的 UI1 日期是沿用的测试路径名。
- [Windows64 开发版构建](Evidence/Combat-C11g-8274a8e634c547d6a277ba7b3b76a734-20261231-014520-028/Combat-C11g-BuildResult.json) GUID 为 `8274a8e634c547d6a277ba7b3b76a734`。0 错误，1 条未关联 Unity Dashboard 项目 ID 警告。[默认外观](Evidence/Combat-C11g-8274a8e634c547d6a277ba7b3b76a734-20261231-014520-028/PlayerRun.json)及[灰盒](Evidence/Combat-C11g-8274a8e634c547d6a277ba7b3b76a734-20261231-014648-396/PlayerRun.json)主流程各 140 条，[骨架重启](Evidence/Combat-C11g-8274a8e634c547d6a277ba7b3b76a734-20261231-014520-028/Relaunch.json)及[灰盒重启](Evidence/Combat-C11g-8274a8e634c547d6a277ba7b3b76a734-20261231-014648-396/Relaunch.json)各 104 条，[直道与输入](Evidence/Combat-C11g-8274a8e634c547d6a277ba7b3b76a734-20261231-014520-028/Movement.json)另 32 条，全部通过。两套报告中的[7 项动作及 3 项首领取样](Evidence/Combat-C11g-8274a8e634c547d6a277ba7b3b76a734-20261231-014648-396/FileChecks.json)一致。七份配置已还原。[独立版操作说明](Evidence/Combat-C11g-8274a8e634c547d6a277ba7b3b76a734-20261231-014520-028/Controls.png)中的 J 为跨进程改键测试，默认药键仍为 R。
- [最新试玩目录](../Builds/Windows/Playtest-Combat-C11g-20261231-014719-050/UnityARPG.exe)基于以上已运行的构建。逐个比对原构建的 362 个运行文件与演示副本，SHA-256 一致，另附[中文说明](../Builds/Windows/Playtest-Combat-C11g-20261231-014719-050/试玩说明.txt)和灰盒启动脚本。目录共 364 个文件。检查两个脚本中的启动参数。真实双击、外接显示器、键鼠与声音仍待用户验收。
- [三分钟连续战斗报告](#三分钟连续战斗)对应 C11f 构建。本版复核了菜单与跨进程流程，未重复三分钟采样。

## C12 收刀与近身反馈

2026-12-31，Unity 6000.3.24f1，Windows 64 位开发版。用户试玩旧版时反馈轻击后经常收刀失败、看不清敌人攻击、受击和命中不够明显。以下为 Input System 注入按键、实际运行时截图与自动化核对，未代替新版本的鼠标实操及听感验收。

| 项目 | 操作与预期 | 实际结果 |
|---|---|---|
| 收刀 | 在前摇双按并让本刀凑满一格、按住原轻击再补重击、普通续段过期后重击先按再隔 120 毫秒补轻击。都应只收刀一次 | [旧版复现](Evidence/Combat-C12a-Repro-2026-12-31.xml)三项均失败。[输入合测](Evidence/Combat-C12a-Input-2026-12-31.xml) 103/103。可见[排队](Evidence/Combat-C12c-Verified-2026-12-31-Editor/Readability/Queued.png)、[可收刀](Evidence/Combat-C12c-Verified-2026-12-31-Editor/Readability/Available.png)及[已收刀](Evidence/Combat-C12c-Verified-2026-12-31-Editor/Readability/Ready.png)。截图用首刀奖励 100 的测试配置，正式首刀基础奖励为 10 |
| 费用与缓存 | 99.5 战意、4 体力分别尝试收刀，拒绝后费用不变。无整格时，后摇先按重击后补轻击应能改接下一刀 | [首次联合复测](Evidence/Combat-C12c-Combined-2026-12-31.xml) 184/185。两次单键被误合并，撤掉重复的按住检测，保留原轻击一直按住的特例。最终费用提示和连击均通过 |
| 视觉反馈 | 空挥无接触火花、实际命中有火花，敌招蓄力线在收招消失，掉血红边在下一刀前淡出。失焦、切换骨架和死亡时检查复位 | [首次反馈合测](Evidence/Combat-C12b-Feedback-2026-12-31.xml) 117/118，闪色蓝通道过高，校正色值，另调整刀势接触点及火花位置。复测可见[轻击](Evidence/Combat-C12c-Verified-2026-12-31-Editor/Readability/LightHit.png)、[自由视角](Evidence/Combat-C12c-Verified-2026-12-31-Editor/Readability/Windup.png)、[锁定回锋](Evidence/Combat-C12c-Verified-2026-12-31-Editor/Readability/Locked.png)和[红边](Evidence/Combat-C12c-Verified-2026-12-31-Editor/Readability/Impact.png) |
| 最后合测 | 收刀、蓄力、连段、弹反、居合、首领动作、镜头、失焦与 HUD | [PlayMode 185/185](Evidence/Combat-C12c-Verified-2026-12-31.xml)，0 跳过，139.79 秒。各轮有重复用例，不累加 |

[Windows 构建](Evidence/Combat-C12c-cef1cfdef04a4041b67bd35706a71d52-20261231-151441-515/Combat-C12c-BuildResult.json) `cef1cfdef04a4041b67bd35706a71d52`，0 错误、1 条未关联 Unity Dashboard 项目 ID 的警告。[骨架](Evidence/Combat-C12c-cef1cfdef04a4041b67bd35706a71d52-20261231-151441-515/PlayerRun.json)与[灰盒](Evidence/Combat-C12c-cef1cfdef04a4041b67bd35706a71d52-20261231-151539-292/PlayerRun.json)主流程分别通过 140 项，[骨架重新启动](Evidence/Combat-C12c-cef1cfdef04a4041b67bd35706a71d52-20261231-151441-515/Relaunch.json)与[灰盒重新启动](Evidence/Combat-C12c-cef1cfdef04a4041b67bd35706a71d52-20261231-151539-292/Relaunch.json)各 106 项。首领首组横断和回锋命中间隔 0.57 秒，两种外观的固定步长关键数据一致。骨架版另通过[移动检查](Evidence/Combat-C12c-cef1cfdef04a4041b67bd35706a71d52-20261231-151441-515/Movement.json) 32 项。实机可查[横断](Evidence/Combat-C12c-cef1cfdef04a4041b67bd35706a71d52-20261231-151441-515/BossStrike.png)、[受击](Evidence/Combat-C12c-cef1cfdef04a4041b67bd35706a71d52-20261231-151441-515/BossImpact.png)和[裂地](Evidence/Combat-C12c-cef1cfdef04a4041b67bd35706a71d52-20261231-151441-515/BossCleave.png)。

[本地试玩目录](../Builds/Windows/Playtest-Combat-C12c-20261231-151639-236/UnityARPG.exe)中 362 个运行文件与构建逐份核对 SHA-256 一致，七份配置与工程一致，另附中文说明和灰盒启动脚本。建议先用无限战意测试两种手势，再关闭辅助检查战意和体力门槛。录入真实反馈时区分按键重叠、受击取消、资源不足以及镜头方向。未重做三分钟性能采样。

## C13 双方攻击距离与跟步

2027-01-01 至 01-02，在 Unity 6000.3.24f1 的 CombatSandbox 运行分组合测。随后通过 MainMenu 验证 Windows x64 Mono 开发构建。配置采用项目内七份 UTF-8 JSON，覆盖与错误回退在独立副本中执行。

- [首轮 190/196](Evidence/Combat-C13a-Range-2027-01-01.xml)。灰盒动画错误沿用骨架接触时间。四处测试沿用原踏步起点、范围或原地突刺，另一个锁向断言读取了收招后已经恢复转向的姿态。分开两种表现的采样，更新距离基准，在同一起点比较轻击和突刺，改在收招期间测量朝向。根据临界命中画面把蹬步完成点提前，调整甩刀时机。
- [第二轮 202/202](Evidence/Combat-C13b-Motion-2027-01-01.xml)。30、60、120 帧固定步长下四刀空挥合计 2.36 米。首刀对中央靶从 2.72 米能命中，从 3.25 米落空。普通突刺从 3.17 米能刺中且不扫到侧后靶。检查贴身 1.12 米限位、撞墙不补步、受击打断、低帧跨段、敌人跟步与重开复位。见[起手](Evidence/Combat-C13b-Motion-2027-01-01-Editor/Reach/Load.png)和[临界命中](Evidence/Combat-C13b-Motion-2027-01-01-Editor/Reach/Contact.png)。本轮在最后的镜头调整之前运行。
- Windows 骨架和灰盒初次对照均通过，但[举剑截图](Evidence/Combat-C13c-1b6b72a7fb2345478c9c22d3b42d0357-20270101-222455-224/BossCleave.png)的尖端触及画面上沿。调整普通近身镜头，在裂地、沉锋前摇采样剑尖视口位置。最终[构建](Evidence/Combat-C13c-77c00dc85fbb4b5c9d062e3c683f59ac-20270102-003349-093/Combat-C13c-BuildResult.json)为 `77c00dc85fbb4b5c9d062e3c683f59ac`，0 错误，1 条 Unity Dashboard 未关联项目提示。
- 1280×720、固定 60 Hz 输入下，[骨架](Evidence/Combat-C13c-77c00dc85fbb4b5c9d062e3c683f59ac-20270102-003349-093/PlayerRun.json)与[灰盒](Evidence/Combat-C13c-77c00dc85fbb4b5c9d062e3c683f59ac-20270102-003448-966/PlayerRun.json)主流程各 140 条通过。[骨架重启](Evidence/Combat-C13c-77c00dc85fbb4b5c9d062e3c683f59ac-20270102-003349-093/Relaunch.json)和[灰盒重启](Evidence/Combat-C13c-77c00dc85fbb4b5c9d062e3c683f59ac-20270102-003448-966/Relaunch.json)各 111 条通过。两种模式的记录点一致。首领停在 2.24 米，横断前进 0.38 米，回锋再进 0.22 米，第三刀停在 1.40 米。后撤 0.90 米。拉开距离后的横断向前 0.38 米、转向 0°，完整收招。[裂地](Evidence/Combat-C13c-77c00dc85fbb4b5c9d062e3c683f59ac-20270102-003349-093/BossCleave.png)与[沉锋](Evidence/Combat-C13c-77c00dc85fbb4b5c9d062e3c683f59ac-20270102-003349-093/BossDelayed.png)剑尖距上沿分别约 6.8% 和 6.0%。[骨架移动](Evidence/Combat-C13c-77c00dc85fbb4b5c9d062e3c683f59ac-20270102-003349-093/Movement.json)单独在 1920×1080 通过 32 项。
- [C13c 试玩包](../Builds/Windows/Playtest-Combat-C13c-20270102-003709-075/UnityARPG.exe)内 362 个构建文件逐一比对 SHA-256，七份配置同时与工程原件一致。另附试玩说明和灰盒启动脚本。固定时间步结果不代表性能，尚未人工验收连续跟步、挥刀轻重感、边墙取景与自然躲闪。

## C14 零战意收刀与居合

2027-01-02，Unity 6000.3.24f1。预期为零战意可以在普通轻击后收刀，按下和蓄势后的松开分开判定，未出手不扣费，单次反击至多结算一次。当前参数见[居合识破](CombatDesign.md#居合识破)。

- [首轮 197/203](Evidence/Combat-C14a-Iai-2027-01-02.xml)。双键等待改变了多项即时单键预期，一组重轻按键实际满足收刀。拆开交叠与非交叠场景，修正提示和等待时额外回体。保留 30、60、120 Hz 四刀和三阶识破回归。
- [骨架 99/100](Evidence/Combat-C14b-Poses-2027-01-02.xml)。断月刀尖采样和后摇逻辑相差一帧。按 LateUpdate 对齐姿势，调整回撩进度，并切断翻腕连线。[专项 18/18](Evidence/Combat-C14b-Paths-2027-01-02.xml)通过，但截图未显示无痕残影。
- 改为两个复用网格后，[合测 202/204](Evidence/Combat-C14c-Joint-2027-01-02.xml)。旧检查把未启用的残影算作武器，另有残影包围盒不足。改为核实可见武器确为一刀一鞘，烘焙后重算包围盒。检查三阶同时出现两道残影，收招后全部隐藏。[复测 3/3](Evidence/Combat-C14c-Rig-2027-01-02.xml)通过。
- [最终 208/208](Evidence/Combat-C14c-Final-2027-01-02.xml)。含打空收刀、组合跨帧、未满阶松开、蓄势中断、暂停、不可识破攻击、墙体、按阶扣费。挑战测试把普通难度首领生命配置为 15，圈外空挥收刀后以普通识破取胜。战绩 IaiNormal 的发动、识破、命中各一次，实际扣血 15，玩家未受伤，战意增加 50 且支出 0。
- [同步慢放](Evidence/Combat-C14c-Final-2027-01-02-Editor/Iai/index.html)来自 PlayMode 测试 `IaiRigSamplesThreeDistinctBladePathsAndReturnsToGuard`。固定 60 Hz、800×480 正侧方镜头，在初始 300 战意下模拟一次正面来击，隔离显示角色。三阶分别有 46、56、64 帧。测试命令附加 `-captureIai` 和 `-uiEvidenceRoot` 后，用 [New-IaiPreview.ps1](../Tools/New-IaiPreview.ps1) 的 `-Directory` 指向该输出根目录。核对 166 张连续帧，使用 Node 模拟控件检查跳帧、播放到末帧和重播。未做浏览器人工验收。
- [Windows 64 位 Mono 开发构建](Evidence/Combat-C14c-70945312d1f24249bafbc70bdf0dce74-20270102-024431-630/Combat-C14c-BuildResult.json) 0 错误，1 条 Dashboard 项目未关联警告。1280×720、固定 60 Hz 输入下，[骨架](Evidence/Combat-C14c-70945312d1f24249bafbc70bdf0dce74-20270102-024431-630/PlayerRun.json)和[灰盒](Evidence/Combat-C14c-70945312d1f24249bafbc70bdf0dce74-20270102-024529-373/PlayerRun.json)各通过 170 条。[骨架重启](Evidence/Combat-C14c-70945312d1f24249bafbc70bdf0dce74-20270102-024431-630/Relaunch.json)和[灰盒重启](Evidence/Combat-C14c-70945312d1f24249bafbc70bdf0dce74-20270102-024529-373/Relaunch.json)各通过 111 条。[对照](Evidence/Combat-C14c-70945312d1f24249bafbc70bdf0dce74-20270102-024529-373/FileChecks.json)的 10 个主角采样相同，骨架另通过[移动 32 条](Evidence/Combat-C14c-70945312d1f24249bafbc70bdf0dce74-20270102-024431-630/Movement.json)。
- 独立版按隔离配置验证首刀起手、收刀和真实来击。[普通](Evidence/Combat-C14c-70945312d1f24249bafbc70bdf0dce74-20270102-024431-630/NormalIai.png)从 10 点升至 60 点，[一闪](Evidence/Combat-C14c-70945312d1f24249bafbc70bdf0dce74-20270102-024431-630/Flash.png)从 100 点降至 0，[断月](Evidence/Combat-C14c-70945312d1f24249bafbc70bdf0dce74-20270102-024431-630/Cross.png)从 250 点降至 50，[无痕](Evidence/Combat-C14c-70945312d1f24249bafbc70bdf0dce74-20270102-024431-630/Trace.png)从 300 点降至 0。各命中一次，伤害依次为 18、40、85、150，削架势 12、30、65、100。三阶验证仅在诊断副本补满战意并把靶子生命设为 300。[回鞘](Evidence/Combat-C14c-70945312d1f24249bafbc70bdf0dce74-20270102-024431-630/TraceReturn.png)期间没有新的收刀派生。
- [C14c 本地试玩目录](../Builds/Windows/Playtest-Combat-C14c-20270102-024723-123/UnityARPG.exe)的 362 个构建文件按 SHA-256 逐一核对，7 份 JSON 与工程原件一致。实体键鼠、三阶释放节奏、真实首领压力和美术对位待人工验收。

## C14c 三分钟运行复测

2027-01-02，使用本地 C14c Windows 开发构建运行 `./Tools/Verify-CombatConfig.ps1 -Sustained`。i7-12650H，RTX 4060 Laptop GPU，物理内存 16088 MB，Direct3D 11，PC 画质，1920×1080，目标 60 FPS。用独立副本预热 3 秒，再按实时时钟连续采样。预期为运行满三分钟、进入第二阶段、双方均有出招。详见[采样结果](Evidence/Combat-C14c-70945312d1f24249bafbc70bdf0dce74-20270102-025142-805-Sustained/PlayerRun.json)、[逐帧间隔](Evidence/Combat-C14c-70945312d1f24249bafbc70bdf0dce74-20270102-025142-805-Sustained/FrameIntervals.csv)和[分布图](Evidence/Combat-C14c-70945312d1f24249bafbc70bdf0dce74-20270102-025142-805-Sustained/FrameTiming.svg)。

| 采样时间 | 帧数 | 平均 FPS | P50 | P95 | P99 | 最大间隔 |
|---:|---:|---:|---:|---:|---:|---:|
| 180.017 秒 | 10783 | 59.90 | 16.68 ms | 17.30 ms | 17.68 ms | 27.92 ms |

- 脚本使用普通挑战、模拟轻击与弹反，主角出招 64 次，首领出招 71 次，弹反 26 次。为维持观察累计给主角补血 682，中段额外扣除首领生命 781，在 91.36 秒进入二阶段。运行目标通过。该场景未专门压测三阶残影，不能用来推断自然胜率、真实通关时长或其他设备性能。
- [同构建直道](Evidence/Combat-C14c-70945312d1f24249bafbc70bdf0dce74-20270102-024431-630/Movement.json)请求 30、60、120 FPS，步行实际平均约 30.00、59.94、119.95 FPS，奔跑约 30.00、59.99、119.89 FPS。按各组游戏时间折算两秒直线距离，步行 7.00 米，奔跑 11.00 米。
- 慢放对照页另用本机 Edge 无头模式确认[三列画面能加载](Evidence/Combat-C14c-Final-2027-01-02-Editor/Iai/Preview.png)。预览默认显示双斩已有两条刀光的帧，首次播放回到起点，手动拖动后从指定帧播放。真实鼠标和键盘操作待人工验证。

## C15 四刀读段与命中反馈

2027-01-02，Unity 6000.3.24f1，Windows 64 位开发版，Mono。来自 C14c 的人工反馈为收刀可用、首领招式基本能看清、体力偏紧、轻击段数和斩中反馈不够明显。C15 以下为自动化及画面检查。

- [首轮 220/253](Evidence/Combat-C15b-Combat-2027-01-02.xml)。Direct3D 11 将新着色器形参 point 解析为保留字。部分用例中断，后续测试出现连续沿用临时配置的情况。改用 positionOS，重新启动独立 Unity 进程，核对 StreamingAssets 读取日志和画面。
- [合测 251/253](Evidence/Combat-C15c-Joint-2027-01-02.xml)。按键间存在自然收招空闲帧，恢复延迟缩短后，30 Hz 下第四刀实测剩 59 点而非 58 点。改为逐次核对按键前后费用，保留连续缓存四刀只剩 58 的检查。处决测试在第 28 帧 LateUpdate 提交前就读取生命，改为第 27 帧验证仍存活、第 29 帧核实死亡和胜负，规则时间不变。
- [专项复测 30/30](Evidence/Combat-C15c-Check-2027-01-02.xml)，覆盖前述两项及轻击、体力、握刀、收势等，未重复运行其余全部用例。30/60/120 Hz 下逐刀成本 8、8、11、15。训练敌人从 2.77 米起手并命中，锁向后横移 2.1 米可躲开。图片复核后把第四刀预备姿态抬高，避免视角下刀尖与头重叠。
- [四段预览](Evidence/Combat-C15c-Check-2027-01-02-Editor/Light/index.html)使用 LightAttackFourStagesShowCurrentSwingAndActualContact 加 `-captureLight` 选项，固定 60 Hz、960×540，中央敌人暂停主动攻击，按顺序输入轻击。[198 张连续画面](Evidence/Combat-C15c-Check-2027-01-02-Editor/Light/Frames/)不带声音。已核对离线页面的帧路径、播放、步进、四个命中跳转和 [Edge 加载截图](Evidence/Combat-C15c-Check-2027-01-02-Editor/Light/Preview.png)。空挥无命中切口，四次有效命中合计扣除 66 点生命，恢复后段数及弧光清除。
- [Windows 构建](Evidence/Combat-C15c-5709c8b06e944595b550bb0ca726598e-20270102-141026-228/Combat-C15c-BuildResult.json) 0 错误，1 条 Unity Dashboard 项目未关联警告。[骨架](Evidence/Combat-C15c-5709c8b06e944595b550bb0ca726598e-20270102-141026-228/PlayerRun.json)及[灰盒](Evidence/Combat-C15c-5709c8b06e944595b550bb0ca726598e-20270102-141126-003/PlayerRun.json)各通过 178 项，另各通过 111 项[骨架重启](Evidence/Combat-C15c-5709c8b06e944595b550bb0ca726598e-20270102-141026-228/Relaunch.json)和[灰盒重启](Evidence/Combat-C15c-5709c8b06e944595b550bb0ca726598e-20270102-141126-003/Relaunch.json)验证。[双外观对照](Evidence/Combat-C15c-5709c8b06e944595b550bb0ca726598e-20270102-141126-003/FileChecks.json)主角 10 项一致，[直道及移动](Evidence/Combat-C15c-5709c8b06e944595b550bb0ca726598e-20270102-141026-228/Movement.json)通过 32 项。对照[斜斩](Evidence/Combat-C15c-5709c8b06e944595b550bb0ca726598e-20270102-141026-228/Light1.png)、[横扫](Evidence/Combat-C15c-5709c8b06e944595b550bb0ca726598e-20270102-141026-228/Light2.png)、[上撩](Evidence/Combat-C15c-5709c8b06e944595b550bb0ca726598e-20270102-141026-228/Light3.png)、[重劈](Evidence/Combat-C15c-5709c8b06e944595b550bb0ca726598e-20270102-141026-228/Light4.png)与[沉锋起手](Evidence/Combat-C15c-5709c8b06e944595b550bb0ca726598e-20270102-141026-228/BossDelayed.png)。[试玩目录](../Builds/Windows/Playtest-Combat-C15c-20270102-141306-366/UnityARPG.exe)的 362 个构建文件与 7 份配置通过 SHA-256 核对。
- 待人工复核。关闭辅助，打四刀后接闪避，比较空挥、击中、被格挡时的触感和声音，观察段数是否易读、近身视角是否遮挡起手。未在新版复跑 C14c 的三分钟性能采样。

## C16 界面与动画

2027-01-02，Unity 6000.3.24f1，Windows x64。验证范围包括原有菜单导航和改键、主菜单图形、训练与挑战、暂停、HUD 显隐、受击与恢复。改动与代码入口见[架构](Architecture.md#c16-界面与战斗反馈)。

1. 首次编译修正脚本闭合和 Color32 的运算类型。[初版截图](Evidence/Combat-C16a-Preview-2027-01-02-Editor/Layout/1920x1080/MainMenu.png)未绘制远景。自绘层显式创建 CanvasRenderer 并使用 VertexHelper 绘制路径，增加网格和深度断言。[新版主菜单](Evidence/Combat-C16c-Check-2027-01-02-Editor/Layout/1920x1080/MainMenu.png)出现完整月景。
2. [定位记录](Evidence/Combat-C16b-Trace-2027-01-02.xml)显示 1080p 暂停设置页“应用”已注册，中心投影点却被判在矩形外。修正诊断代码对 Unity 索引集合的遍历方式。调整按钮射线余量，保留中心点命中自身的原断言。[布局与反馈复测 10/10](Evidence/Combat-C16b-Layouts-2027-01-02.xml)。
3. [合测 222/223](Evidence/Combat-C16c-Joint-2027-01-02.xml)发现轻击中暂停将闪避改成 J 时，收刀说明没有显示新键。补入实际闪避键名，调整设置分隔线绘制顺序。[专项复测 90/90](Evidence/Combat-C16c-Check-2027-01-02.xml)覆盖原失败项、长键名、菜单导航、锁定、[掉血残影](Evidence/Combat-C16c-Check-2027-01-02-Editor/CombatHUD-UI4-Editor-2026-11-17/HealthLoss.png)、恢复与目标切换。720p、1080p、1440p 离屏各 9 页，共 [27 张](Evidence/Combat-C16c-Check-2027-01-02-Editor/Layout/)，校验文字高度、字形、边界和射线。
4. Windows 开发版 9f90cb08bdeb42baa066326c48d0b721，构建错误 0，警告 1 条，内容为 Unity Dashboard 未关联项目 ID。[默认外观](Evidence/Combat-C16c-9f90cb08bdeb42baa066326c48d0b721-20270102-151713-690/PlayerRun.json)与[灰盒](Evidence/Combat-C16c-9f90cb08bdeb42baa066326c48d0b721-20270102-151812-781/PlayerRun.json)主流程各 178 条，[重启首领流程](Evidence/Combat-C16c-9f90cb08bdeb42baa066326c48d0b721-20270102-151713-690/Relaunch.json)各 111 条，默认外观另有[移动 32 条](Evidence/Combat-C16c-9f90cb08bdeb42baa066326c48d0b721-20270102-151713-690/Movement.json)。两版命中与首领样本一致。对照[试玩目录](../Builds/Windows/Playtest-Combat-C16c-20270102-205136-740/)核验 362 个构建文件及 7 份 JSON。实机截图覆盖[主菜单](Evidence/Combat-C16c-9f90cb08bdeb42baa066326c48d0b721-20270102-151713-690/Modes.png)、[读段](Evidence/Combat-C16c-9f90cb08bdeb42baa066326c48d0b721-20270102-151713-690/Light3.png)、[训练](Evidence/Combat-C16c-9f90cb08bdeb42baa066326c48d0b721-20270102-151713-690/Training.png)、[战绩](Evidence/Combat-C16c-9f90cb08bdeb42baa066326c48d0b721-20270102-151713-690/History.png)及[结算](Evidence/Combat-C16c-9f90cb08bdeb42baa066326c48d0b721-20270102-151713-690/Victory.png)。

待人工确认实际键鼠、切窗、长时间观察动效和战斗时的视线分配。离屏渲染和自动化 Windows 运行不代表其他设备的帧率、显示效果或主观手感。
