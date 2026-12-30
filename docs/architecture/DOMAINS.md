# 04 领域边界与目标依赖

一局比赛只有一套实际地形、兵力和收支。玩家与 AI 提交意图，模拟判断资格并推进，界面读取本方能看到的结果，记录器保留实际发生的事件。这个分工决定谁可以写入数据。目录和程序集只能限制一部分引用，不能自动保证写入权限。

范围为 [UnityStrategy](../../UnityStrategy/) 正式策略对局。具体状态、坐标、时序和建桥受击示例见 [02–03 世界模型](WORLD_MODEL.md)。下文区分代码现状、静态风险和目标边界。目标图用于指导增量整理，没有将候选领域拆成一批新程序集。

## 当前程序集边界

- [模拟程序集](../../UnityStrategy/Assets/Fogvale/World/Fogvale.World.asmdef)已有 `noEngineReferences` 限制。地形、导航、经济、战斗、AI、地形显示副本、网格数据生成和对局文件写入同在 `Fogvale.World`。无 Unity 引用有利于无画面复测，仍需约束共享可变状态和磁盘依赖。
- [客户端](../../UnityStrategy/Assets/Fogvale/View/)负责宿主、输入、显示和交互。[运行测试](../../UnityStrategy/Assets/Fogvale/Testing/)有多处与客户端共享 `FogvaleGame` 的分部类。已添加 [Fogvale.Client](../../UnityStrategy/Assets/Fogvale/View/Fogvale.Client.asmdef)，测试通过[程序集引用文件](../../UnityStrategy/Assets/Fogvale/Testing/Fogvale.Probes.asmref)归入同一编译单元。其测试代码仍能使用客户端私有字段。
- [编辑器构建](../../UnityStrategy/Assets/Fogvale/Editor/ProjectSetup.cs)负责场景引用与 Windows 构建。已添加仅编辑器使用的 [Fogvale.Editor](../../UnityStrategy/Assets/Fogvale/Editor/Fogvale.Editor.asmdef)，引用模拟与客户端程序集。外部[实验脚本](../../tools/unity/strategy/)也可直接编译模拟源文件。脚本与源文件一起编译时可以访问内部成员，因此脚本通过不等于客户端程序集也能编译。

## 按责任查找代码

以下路径以 [Fogvale](../../UnityStrategy/Assets/Fogvale/) 为根。候选领域是同一批代码的责任划分，一个类可能承担多项责任。

| 候选领域 | 当前落点与调用者 | 输入、输出及失败归属 |
|---|---|---|
| Core 基础类型 | `World/Navigation/Passage.cs` 中的 Place、`Structure.cs` 中的 GridPoint、`Noise.cs`，由规划、地形、模拟和记录共同使用 | 只做坐标、数值及几何运算。调用方决定越界和缺值怎样处理，不能在基础运算中选择玩家或改余额 |
| World 世界 | `MapGenerator.cs`、`CampPlan.cs`、`CampAtlas.cs`、`FieldTerrain.cs`、`Landscape.cs`，由宿主创建，Army 部署 | 生成环境、营地、矿点、初始障碍及世界实例。布局不可行由生成器报告，宿主提示。生成器拥有的全图信息不可直接交给 AI |
| Simulation 模拟协调 | 客户端 `ProjectControls.TickWorld`、`Construction.Tick`、`Army.Step`、`Engagement.Step` | 接受命令，按固定步推进、淘汰和判胜，发布结果。宿主决定何时推进，模拟决定这一步发生什么。拒绝要留原因，结束后停止继续结算 |
| Terrain 地形 | `VoxelWorld.cs`、`WorldGeometry.cs`、`Structure.cs`、`WaterSimulation.cs` | 构件和水源变更进入统一地形，返回实体几何、流体及版本通知。非法写入失败，由工序或战斗调用方处理 |
| Navigation 导航 | `Passage.cs`、`Route.cs`、`Army.cs`、`Flight.cs` | 接受单位能力、起终点及足迹，输出合法落点、候选路线、实际运动及受阻原因。规划不改地，执行阶段才提交接触碾压 |
| Entities 实体 | `Army.cs`、`Engagement.cs`、`Garrison.cs`、`Logistics.cs`、`Roster.g.cs`、`TrialRules.cs` | 管身份、规格、状态、装卸、驻营与部署。战斗和施工当前可直接写部分字段。目标是经实体生命周期接口维护存活、归属与引用一致性 |
| Combat 战斗 | `FireControl.cs`、`Feedback.cs`、`Logistics.cs`，由对战步驱动 | 当前接触、武器、护盾及几何决定发射、拦截、命中、伤害和爆炸范围。目标丢失和吸收写实际结果，施工和地形各处理自己的后续变化 |
| Construction 工程 | `Engineering.cs`、`Construction.cs`、`Workforce.cs`、`Foundations.cs`、`Engagement.AdvancePost` | 由 UI 和 AI 提交请求，报价、派工、重验、落地。暂时受阻可重试，前提失效需重新规划，受击失败和主动取消分别记账 |
| Economy 经济与科技 | `TrialRules.cs`、`Engagement.cs` 中的 Force、Train、Produce、Build、Upgrade，另有工单、补弹和战损入口 | 本方预算与资格决定收支、生产及解锁。预览不扣款，正式提交复验，收支必须关联阵营、原因及对象。不能把 AI 的预算估计作为实际扣款 |
| AI 指挥 | `TrialCommander.cs`、`CommandOperations.cs`、`CommandEconomy.cs`，每个非玩家方一个控制器 | 读取本方部队、经济、可见接触、历史观察和公开矿点，提交普通命令。任务接收、途中失败、到达和战果要分开处理。重试与换线由指挥器决定 |
| Presentation 表现 | `View/Presentation/ChunkView.cs`、`ArmyView.cs`、`BattleView.cs`、`ReconDisplay.cs`、`Scenery.cs`，及 World 内的 `ReconTerrain.cs`、`ChunkMesher.cs` | 消费过滤后的观察、地形变化和可见事件，输出网格、材质、动画和提示。缓存失效应重建显示，不得反写地形、可见性或 HP |
| UI 操作 | `View/UI/RulesDesk.cs`、`SquadOrders.cs`、`TacticalMap.cs`、`PlayerSettings.cs`、`ProjectControls.cs` | 处理选择、参数、地图点击和命令反馈。用户取消选择仅撤销意图。已受理的工单要经模拟取消并返回真实退款 |
| Tools 工具与记录 | `View/UI/MatchSession.cs`、`World/Events/ActionJournal.cs`、`MatchRecord.cs`、`MatchTerrain.cs`、`MatchStream.cs`，外部解析工具位于 `tools/unity/strategy` | 宿主启停记录，模拟提供事件和快照，异步线程压缩已封口缓冲。写盘错误回报宿主，离线分析可以看全局，不能把全局观测回送给 AI |
| Tests 测试 | `Testing/StrategyCheck.cs`、`Testing/FieldCheck.cs`、`Testing/PlayerCheck.cs`，外部有 `League.cs`、`Crisis.cs` | 夹具可构造初态和断言，独立区分规则层、客户端及播放器证据。测试失败由脚本返回，禁止把夹具的造兵和改地作为正常对局能力 |
| Build 构建 | `Editor/ProjectSetup.cs` 和 `tools/unity/strategy/build.ps1` | 选择场景、目标和产物，构建失败由编辑器与脚本报告。玩家代码不引用编辑器接口 |

**感知横跨多个领域。** [Recon](../../UnityStrategy/Assets/Fogvale/World/Perception/Recon.cs)隶属模拟，掌管各方的知识和可见性。战斗查询当前可见，指挥器可使用最后观察，客户端按观察历史显示地形。离线记录器同时掌握真实世界与各方观测，训练样本的决策输入必须选择对应方的观测。公开矿点不等于公开矿主、敌方起点或其设施状态。

## 当前依赖中的具体风险

下表按代码调用关系列出。循环指对象相互持有、互调或共享写入，同一程序集内可以顺利编译。除标明实测的条目，其余为静态证据或待复现风险。

| 优先核查点 | 具体证据与可能后果 | 最小收口方式与验收 |
|---|---|---|
| 工区清场的阵营权限 | [WaitForClearance](../../UnityStrategy/Assets/Fogvale/World/Construction/Workforce.cs)遍历所有重叠地面单位。对可移动、空闲、无路线且冷却结束的单位，找到落点后会直接 `Order`，未比较所属方与工单方。存在敌方闲置单位也被自动移走的路径 | 用敌方进入已开工区域的夹具确认。碰撞检测仍检查所有人，自动派遣权限只来自工单所属方。不得用临时活动阵营代替工单归属 |
| 命令入口的写权限 | [后勤 Control](../../UnityStrategy/Assets/Fogvale/World/Logistics.cs)检查阵营和终局，[Army.MoveGroup 与 Stop](../../UnityStrategy/Assets/Fogvale/World/Army.cs)主要检查可用和工作状态。正常[规则界面](../../UnityStrategy/Assets/Fogvale/View/UI/RulesDesk.cs)先筛选己方，底层公有方法仍能接受外方引用 | 在玩家和 AI 共同提交入口验证阵营、存活及终局，再转内部移动。对错误阵营、死亡、已结束和混编请求分别核对命令结果及单位状态 |
| 当前阵营与选中人员耦合 | [CommanderTurn](../../UnityStrategy/Assets/Fogvale/World/AI/TrialCommander.cs)临时切换 `Active`，清空并恢复 `SelectedCrew` 和提示。工程、生产、观察和日志都读取当前阵营。现有 `finally` 支持同步调用，嵌套和并行调用有上下文串用风险 | 先明确命令所属方和人员快照。保留串行执行。复用受袭专项（本机 `reports/strategy/crisis/RESULTS.md`）检查 AI 决策前后玩家选择、提示、余额与活动方不变 |
| 观察权限分散 | 指挥器持有整个 Army 和 Engagement，[当前目标筛选](../../UnityStrategy/Assets/Fogvale/World/Combat/FireControl.cs)、[小地图](../../UnityStrategy/Assets/Fogvale/View/UI/TacticalMap.cs)、[记录器观测](../../UnityStrategy/Assets/Fogvale/World/Recording/MatchRecord.cs)各自组合存活、所属方与视野判断。部分对象能访问 `Camps.Sites` 和全部 `Teams` | 建立本方观察查询，保留战斗可瞄准、可显示和历史记忆三种语义。用同输入的隐藏敌方对照和失去视野后的地形变动核对。全局诊断只给工具 |
| 施工预览的信息顺序 | [Construction.Preview](../../UnityStrategy/Assets/Fogvale/World/Construction/Construction.cs)先读取真实地形做规划，再遍历实际工序检查可见性。规划错误可能先于视野拒绝。建筑地基也分别检查各格 | 先测试隐藏格含不同障碍时预览提示是否泄漏。保持提交时真实复验，展示层只接收允许透露的原因。不要让地形副本负责物理合法性 |
| 军队、施工与战斗循环 | Army 创建 Construction 并以 `IWorkforce` 注入自身，施工时钟回调 Army 再调 Engagement。施工类又把人员接口转换为 Army 查阵营和记录。Engagement 持有 Army，伤害会反调工单失败、释放人员和注销障碍 | 先把固定步顺序集中为可测契约。按需传入阵营、施工人员和记账能力，保留同步失败处理。验收同一步先爆炸后施工、同一笔款只记一次 |
| 地形与水体循环 | [VoxelWorld.Set](../../UnityStrategy/Assets/Fogvale/World/Terrain/VoxelWorld.cs)通知水体重新计算净空，[水模拟](../../UnityStrategy/Assets/Fogvale/World/Terrain/WaterSimulation.cs)再读取地形并更新区块版本。地形另经根系保护回调联系植被 | 保留同一空间边界内的同步通知，区分实体修改和流体事件。验证薄桥、挖通、涨水及树干释放后各自触发正确重验 |
| 指挥与执行脱节，已有实测 | [任务超时](../../UnityStrategy/Assets/Fogvale/World/AI/CommandOperations.cs)会终止无进展命令，目标评分仍可再次选同一设施。六方试验（本机 `reports/strategy/late/RESULTS.md`）出现连续 805.75 秒无射击和 463 次无位移超时。分钟受阻计数容易漏报 | 先区分规划中、无路、受阻和无战果，记录真实进展与进路。仅凭出击次数不能证明行动有效，样本也不足以断定搜索预算是唯一原因 |
| 测试与正式宿主耦合 | [启动器](../../UnityStrategy/Assets/Fogvale/View/FogvaleGame.cs)分派实验协程并保留自由编辑的 `Paint`。[PlayerCheck](../../UnityStrategy/Assets/Fogvale/Testing/PlayerCheck.cs)可生成单位、直接挖填。正式策略输入有独立分支，并未据此认定普通玩家能越权 | 启动参数、夹具入口和安装包运行模式分别核验。测试与客户端共用编译单元时，程序集隔离不能替代运行分支检查 |

### 重复事实和需要保留的区别

| 事实 | 当前多处出现的位置 | 应保留的唯一来源与核对方法 |
|---|---|---|
| 规格与能力 | [生成的运动规格](../../UnityStrategy/Assets/Fogvale/World/Rules/Roster.g.cs)、[对战表和静态速度覆盖](../../UnityStrategy/Assets/Fogvale/World/Rules/TrialRules.cs)、变体复制、按名称判断的侦察兵、护盾车和轰炸机 | 基础身体来自生成表，正式规则由对战表组装。通行、施工、载荷和打击优先查能力。将护盾适用范围、侦察职责、补弹资格逐项与现有特殊兵种比对后才考虑改为能力字段。战略偏好仍由策略选择 |
| 地形几何 | 施工排障、站立净空、地形受爆、流体空隙和网格都要读构件。工人爆炸波及与单位 HE 伤害各算一次圆柱距离 | 构件几何以 [Piece](../../UnityStrategy/Assets/Fogvale/World/Core/Structure.cs) 为准。可以复用距离计算，保留边界接触即停工、伤害要求有效半径等不同规则。测试斜面低端、薄板下方、触边和完全吸收 |
| 建筑和工程报价 | 建筑地基按土方计费，工程按工序计费。AI 先估预算，界面预览后提交，规则再次计算。非对战工程还有 Legacy 分支 | 及早筛选、预览和提交重验各有用途。以正式报价与实际操作清单为准，保留旧靶场基线。实际账本归本方余额，`ActionJournal.Ore` 记录结果，不作为第二套余额 |
| 身份与占用 | `Engagement.Posts` 与 `Force.Sites` 引用同一建筑，地面 `Barrier`、空间分桶和观察历史另存索引或快照 | 设施实例决定等级与存活。注册、毁坏、重建和淘汰同步检查占用与引用，历史观察只按当前可见性更新。清理缓存不得清除玩家已有情报 |
| 进度和时间 | 宿主帧累计、模拟时钟、命令序号、AI 决策号、记录 Tick 和动画时长各自存在 | 比赛顺序由固定步和步间事件决定。实测以模拟时刻、阵营和关联 ID 对账。禁止用渲染插值反推真实命中或移动轨迹 |

## 目标依赖图

箭头表示左侧代码依赖右侧的契约或数据类型。结果与事件可以反向传回。图中为逻辑边界，节点名不要求成为独立目录或程序集。模拟协调器持有世界及各规则服务，服务通过输入、返回值和有限的写入接口协作。

```mermaid
flowchart TD
    Build[Build 构建] --> Client[客户端宿主]
    Tests[Tests 测试] --> Client
    Tests --> Sim[Simulation 模拟协调]
    Tools[Tools 离线分析与记录适配] --> Contracts[命令、观察与事件契约]
    Client --> UI[UI 操作]
    Client --> Presentation[Presentation 表现]
    Client --> AI[AI 指挥]
    Client --> Sim
    Client --> Tools
    UI --> Contracts
    Presentation --> Contracts
    AI --> Contracts
    Sim --> Contracts
    Sim --> World[World 世界与初始化]
    Sim --> Intel[感知]
    Sim --> Combat[Combat 战斗]
    Sim --> Construction[Construction 建设与工程]
    Sim --> Economy[Economy 经济与科技]
    Sim --> Navigation[Navigation 导航与运动]
    World --> Entities[Entities 实体与能力]
    World --> Terrain[Terrain 地形与水体]
    Navigation --> Terrain
    Navigation --> Entities
    Combat --> Terrain
    Combat --> Entities
    Construction --> Terrain
    Construction --> Entities
    Economy --> Entities
    Intel --> Entities
    Intel --> Terrain
    Entities --> Core[Core 基础类型]
    Terrain --> Core
    Contracts --> Core
```

这张图对应三个可逐步落实的约束。

1. **保持模拟的进入方向。** 宿主把命令、阵营和模拟时间交给协调器。AI、UI 和表现只取得各自允许的观察，工具通过单独的全局快照出口读取。核心类型不依赖工程、战斗或 Unity。
2. **保持同一步内的因果顺序。** 战斗产生伤害和破坏结果，协调器在同一步组织中断、释放、扣款及地形变更。施工向协调器申请人员、查询预算和合法工位。不要把当前同步中断延迟到下个渲染帧。
3. **先验行为，再拆职责。** 先保留现有模拟程序集和通行机制，用命令归属、工序收费、薄桥破坏、视野隔离和固定种子对账约束改动。将来收紧跨域写入时按一条完整调用链逐项处理，避免同时搬动全部文件。
