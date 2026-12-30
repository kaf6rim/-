# 04 领域、状态所有权与调用契约

一次指令只代表一方的意图。所属领域核对资格与费用，世界保留执行结果，观察者按阵营权限取得反馈。一个桥格消失后，水体、路线、渲染和记录分别更新自己的结果。没有第二张决定桥是否能通行的表。

[逐程序集职责和局部指南](domains/README.md) · [精确依赖表与循环图](CURRENT.md) · [世界与固定步](WORLD_MODEL.md) · [工作树与保护范围](../engineering/PARALLEL.md) · [实测](../iterations/PARALLEL.md)

## 重整前后

基线为含另一个窗口美术成果的 `70a069e`。图中箭头指向提供者。旧版 Editor 同时引用客户端和模拟。旧 World 内同时包含所有业务、网格和持久化。旧场景客户端与测试共享私有成员。

~~~mermaid
flowchart LR
    Editor --> Client
    Client --> World
    Editor --> World
~~~

现有 22 个程序集。下图突出关键路径，省略传递边及部分直接边。以 [CURRENT](CURRENT.md) 中 asmdef 引用、独立编译和 Roslyn 实际符号表为准。[允许清单](../../tools/governance/layers.json)定义每个程序集的最大访问范围。变更后重新生成图，再用检查模式比对。

~~~mermaid
flowchart TD
    Editor --> Client
    Client --> Probes
    Probes --> UI
    Client --> UI
    UI --> Presentation
    UI --> AI
    UI --> Recording
    Presentation --> Meshing
    Meshing --> Terrain
    Presentation --> World
    AI --> World
    Recording --> World
    World --> Perception
    World --> Combat
    World --> Construction
    World --> Environment
    Environment --> Generation
    Environment --> Construction
    Generation --> Navigation
    Construction --> Movement
    Construction --> Economy
    Movement --> Entities
    Economy --> Events
    Combat --> Events
    Events --> Entities
    Perception --> Entities
    Entities --> Navigation
    Navigation --> Rules
    Navigation --> Terrain
    Rules --> Contracts
    Terrain --> Contracts
~~~

`Fogvale.World` 负责装配、阵营适配和模拟过程。真实格状态由 Terrain 持有。Core 对应 Contracts，模拟时间仍在工程时钟，既有固定步和回调顺序由集成负责人维护。17 个无引擎程序集可脱离 Unity 场景编译。上层五个程序集使用 Unity 编译。Probes 是运行探针，Editor 仅在编辑器参与编译。地形 Shader、Prefab、URP、Blockbench 源稿与 Three.js 历史原型沿用原路径。

## 事实、操作、失效和输出

这里限定**谁在什么情况下写**。同一对象的出生、战斗和退场发生在不同处理阶段，始终操作同一个实例。完整算法与计量见[世界模型](WORLD_MODEL.md)。

|唯一事实与维护方|请求和查询|执行结果、派生数据与消费方|
|---|---|---|
|Terrain 的天然列、差量、构件耐久与水格|Generation 初始化，工程、接触碾压和爆破通过地形操作提交|PieceChanged、区块修订与水体更新。桥、坡、洞共享几何，导航按版本重验，网格只消费变化|
|静态占用由地形及其障碍登记维护，环境维护树木阶段|设施登记、销毁、倒树结束改变阻挡|Passage 查询支撑与净空，Route 缓存候选边。移动单位不互作实体阻挡|
|World 的 Army、Engagement 登记身份、出生与淘汰，Entities 承载 Unit 和 Post|生产交付、部署、重建、死亡与结果处理|ID 与所属方沿用原实例。不得在 UI 或 AI 维护第二份存活表|
|Movement 持有运动进度，Army 受理命令|IMovementOrders 传阵营、单位集合和真实坐标，后勤处理装卸入营|更新真实位置、朝向、路径和受阻状态。插值、行军线与选择轮廓归客户端|
|Combat 持有攻击与伤害过程|FireControl 查询 ICombatField 的受击目标、视野和屏障|命中、减盾、扣 HP 和伤害事件。归零交 Destroyed。初始化、补给、退场分属部署、后勤与淘汰|
|Construction 持有项目、工位、建造和升级进度|ICrewOrders、BuildingWorks 收请求，IWorkInterrupt 只收 WorkId|工序落地触发 Applied，完工设置等级和对应 HP。升级、重建按设施本身处理，受击失败与撤销分账|
|Economy 的 Force 和 Production 持有余额、采集余量、队列与计时|显式指定 Side，工程经 IWorkSession 查询或入账|交易更新同一余额，ActionJournal 只观察。账本用于核验，不能回灌本局|
|Perception 的 Recon 持有各方视野与探索记忆|VisionOrders 使用实际观察源、地形、周期与所属方|FactionView 输出 FriendlyUnit、FriendlySite 和 ObservedContact。记忆地形和小地图按观察更新|
|AI 每个指挥器独立持有战略、任务与失败计时|从绑定的 FactionView 读取并经 FactionOrders 下单|受理、拒绝及随后可见结果影响后续判断。记录器只观测，不能向 AI 提供全图|
|UI 持有选区、编组、设置和当前预览|玩家适配器构造 OrderContext，工人集合按命令复制|返回报价、反馈或失败原因。场景根只连接组件。画面和音效不参与模拟结果|

## 接口实际约定

- **身份。** [请求值](../../UnityStrategy/Assets/Fogvale/World/Core/Orders.cs)区分空闲、地形任务和建筑任务。同号不同类不相等。实体标识区分单位与设施，Facility 是稳定设施种类。FVR2 的历史带符号字段保留在日志兼容层。严禁用符号判断施工逻辑。
- **同步调用。** [阵营命令](../../UnityStrategy/Assets/Fogvale/World/CommandPorts.cs)和[工单接口](../../UnityStrategy/Assets/Fogvale/World/Construction/WorkPorts.cs)仅在本局模拟线程调用。玩家可在步间发令，AI 在固定步前检查决策时刻。步长 0.05 秒。步首、步尾和落地通知说明已发生的结果。订阅者不要重入同一步。持久化只能在捕获结果后异步写盘。
- **失败语义。** 发令前先绑定合法阵营。普通命令返回是否受理，群体移动返回数量。报价给出障碍或拒绝原因，地形预览和失效提交可抛 ArgumentException。受理后仍可能遇到战损、路断或施工阻塞。发令方读取本方反馈和后续观察。空工人选择允许自动派工。
- **权限。** [战斗查询与效果出口](../../UnityStrategy/Assets/Fogvale/World/Combat/Field.cs)由世界适配器实现。完全吸收不触发停工。有效伤害先请求停工再结算 HP。战斗不引用 Construction。AI 只有绑定入口可取得己方信息，旧双边手动切换仍供本地玩家适配器使用。不要把其无 actor 重载用于异步队列。
- **限制。** 同一领域仍有分部类。部分实体可变集合和友元权限尚未细分至每个字段，界面部分调用仍接收模型实例。语法检查和测试覆盖已知入口，无法证明所有未来写入合法。文件或 API 未改变也可能改变语义，必须做跨域回归。[保留的四组环与风险](../iterations/PARALLEL.md)。
