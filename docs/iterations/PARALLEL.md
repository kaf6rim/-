# 多 Agent 解耦验收 · 2026-12-31

结论是**在冻结接口和文件归属下，已经验证独立开发、独立测试和合并**。共享契约、世界装配与场景仍由一名负责人串行维护。两个 Agent 选择不同文件仍可能改变相同的业务语义，合并前必须复核。没有修改玩法、阶段定位、艺术设计或对外版本号。

[文档地图](../README.md) · [世界模型](../architecture/WORLD_MODEL.md) · [前后依赖图与权限](../architecture/DOMAINS.md) · [精确静态图](../architecture/CURRENT.md) · [逐域入口](../architecture/domains/README.md) · [工作树规则](../engineering/PARALLEL.md) · [两轮实测](PARALLEL_EVIDENCE.md) · [决策](../decisions/005-PARALLEL.md) · [发行](../releases/README.md)

## 基线与结构

本机 main 停在 `ce3a899`，保留原 GitHub origin。集成工作在 `local/parallel-integration`。先将另一个窗口的美术成果保存在 `70a069e`，再按接口分阶段重构。以下使用实际 UnityStrategy，不动历史 Unity、Three.js、旧构建或对局。本轮没有推送、修改远端、改写历史或新增开源许可。

|指标|用户提供的历史值|美术后实测|本轮代码 fe8c8f1|
|---|---:|---:|---:|
|C# 文件 / asmdef|99 / 3|103 / 3|145 / 22|
|含 partial class 的文件|77|78|52|
|FogvaleGame 文件|27|28|1，非分部|
|ArmyView / FortMesh 文件|11 / 9|11 / 9|11 / 9，同一表现域|
|Army / Engagement 文件|8 / 未列|8 / 7|5 / 2，同一模拟装配域|
|World 目录源码 / 类型|未列|44 / 90|75 / 145|
|逻辑领域 / 跨域有向边|未列 / 83|12 / 83|16 / 74|
|参与非平凡互达组的逻辑领域|10|10|0|
|类型互达组 / 程序集环|4 / 未列|4 / 0|4 / 0|

只统计 UnityStrategy/Assets/Fogvale 的 C# 与项目程序集。partial 按包含分部类声明的文件去重，类型分析合并同名分部。World 图在拆分后将实际实现和会话适配器分别归类，增加规则、事件、运动和感知等分组。83 和 74 不能直接换算为解耦百分比。更强的证据是编译器按程序集限制引用、七组公开接口测试和完整对局一致。旧图可在 `70a069e` 查看同路径文档，本地另存 `reports/parallel/before.md` 与 `before.json`。

~~~text
重整前    UnityStrategy/Assets/Fogvale
          World/                共享模拟、采集、战斗、AI、网格及记录
          View/ + Testing/      客户端和场景根分部、画面及探针
          Editor/               编辑器

重整后    UnityStrategy/Assets/Fogvale
          World/                会话装配、部署、命令和结算适配器
            Core/ Rules/ Events/ Entities/ Perception/
            Terrain/ Generation/ Environment/ Navigation/ Movement/
            Construction/ Economy/ Combat/ AI/ Recording/ Meshing/
          View/                 单一场景脚本
            Presentation/ UI/ Probes/
          Testing/              asmref 接入 Probes
          Editor/               构建与真实引用检查
          tools/parallel/       位于仓库根，放置路径、接口和单测工具
          .parallel/            九个本地独立检出
          releases/             本地完整运行包
~~~

## 四个核心问题与时序

|原有风险|实际修改及调用关系|验证|
|---|---|---|
|场景入口横跨业务、交互和探针|[FogvaleGame](../../UnityStrategy/Assets/Fogvale/View/FogvaleGame.cs)只绑定、转发和管理生命周期。BattleSession 管会话，UnitOrders 与 SquadOrders 管选择与下令，RulesDesk 和 ProjectControls 管建筑、生产与工单。移出 13 个探针，单独编译渲染、UI 和测试|场景原脚本 GUID、序列化、16 个依赖、实机开局和图册通过|
|借正负数控制停工|WorkId 与 WorkKind 显式派工，施工侧 [WorkInterrupt](../../UnityStrategy/Assets/Fogvale/World/Construction/WorkInterrupt.cs)执行失败、释放和结算。战斗只经 IWorkInterrupt 请求。地形 Project 状态和建筑 Busy 各有实际所有者。历史 FVR2 只在记录边界编码|同号异类、无效 ID、护盾、先停工后扣血、桥面耐久、受击恢复与回账|
|指挥器切换玩家视角和工人|每位 [TrialCommander](../../UnityStrategy/Assets/Fogvale/World/AI/TrialCommander.cs)绑定一套阵营观察和命令。六条策略共享原规则。OrderContext 携带阵营与工人快照。记录取实际发令方，不改 HUD|三方隔离、六策略、15 命令对应 15 结果。双 AI 连跑 360 步，玩家选人和视角未被切换|
|建筑枚举顺序决定数值|Facility 保持十个显式编号，按键建立只读副本，缺项报具体设施名。RulesDesk 按键报价。强度按 Grade 取 0.75、1、1.6，保留原舍入。目标身份用 EntityId|反序输入、欠缺 Extractor、无效强度与轻型/加强取整测试。参数表相对基线只改变源码链接|

**世界更新**仍为原来的同步 0.05 秒。客户端在步前询问 AI。工程时钟经会话适配器驱动水体、运动、建筑、生产、感知、战斗、胜负和后续工程。每个阶段的细节见[一步内的顺序](../architecture/WORLD_MODEL.md)。桥面实测表明同一块支撑被摧毁后导航自行重验，无需逐兵种解释断桥。

## 类型循环的处理

|拆分前的互达集合|本次处理与保留理由|
|---|---|
|ActionJournal、Army、Construction、Engagement、Landscape、TrialCommander|事件取 IOrderFacts，工程通过 IWorkSession 调用，环境接受 LandscapeInputs，AI 绑定阵营。保留在 World 内的 Army、Engagement、Logistics、WorkSession 一组，共享本局生命周期、运输退场和步进回调。此处由集成负责人维护|
|CampPlan、Site、Column、Passage、VoxelWorld、WaterSimulation、Stack|通行移到上层，地形不依赖具体寻路实现。剩 VoxelWorld 与 WaterSimulation 同域互相通知净空和水位，保留同一步更新顺序|
|Contact、Unit|同域。目标由接触对象引用，单位保存当前目标。AI 跨边界用标识与观测。保留直接引用以维持实时瞄准语义|
|MapGenerator、MapGenerator.Sample|同域嵌套采样类型与生成器协作，保留种子及采样顺序|

四组类型环均未跨程序集。保留原有同域分部类和内部引用仍会影响同一所有者内的并行度。禁止仅按文件名把同一类的私有状态拆给不同人。

## 实施顺序和回退

|阶段与前置|交付及验证|风险和回退点|
|---|---|---|
|1　核对美术工作区|以 ce3a899 加当时工作区的美术变更跑初始检查，随后保存在 70a069e。原检查目录 `reports/checks/20261231-021239-598`|记录里的 HEAD 是提交前的 ce3a899。保留 70a069e 可完整查阅美术状态|
|2　冻结标识、映射和命令|b00edc3，随后由集成者修正选择顺序、旧键与探针。测试发现旧调用不能对 WorkId 取负，按类型解决|跨端同时使用同一版标识，必要时重新检出 70a069e|
|3　按契约拆模拟|585d2c7、97da913，地形、规则、能力、生产、施工与 AI 分编。首轮合并记录见并行实测|遇到引用反向或观察泄漏，停在前一可编译点，整组回退引用和 .meta|
|4　表现与探针|5a6c7c8、d474d6f、6d4b1df，场景根归一，拆分画面、探针、战斗与事件。领域代码和资产分开验证|旧工具曾只允许三程序集，改用实际清单。失败时保留日志，查 70a069e 原场景与同 GUID 文件|
|5　独立开发与集成|第一版契约后建立工作树，第一轮并行实现，第二轮从 6d4b1df 并行补测。4c78915 集成 7 个公开套件，完整验证通过|角色冲突退回原分支，按合并父提交复核，不重写历史|
|6　最终验收|fe8c8f1 收束强度映射并加入测试前路径检查。新检出验证及 Win64 构建，附加治理比对器单独运行|发现结果变化先保留现场，回看 4c78915 和 6d4b1df 的证据。6d4b1df 的独立包也保留|

回退一律先在独立目录检出对应点，恢复同一授权输入后验证。需要回退集成分支时使用新增反向提交，程序集、接口、调用与元数据成组处理。

## 自动化与规则回归

`fe8c8f1` 从两个独立本地克隆验证，均先恢复四项本机输入。Unity 6000.7.1f1，Windows x64 Mono。无原开发工程 Library 依赖，允许复用系统包缓存及本机许可。`reports/parallel/verify-b/reports/checks/20261231-031636-114` 的 `verify.ps1 -Full` 共 24 项通过。此前 `4c78915` 的独立套件在 `reports/parallel/verify-final/reports/checks/20261231-031049-205`。

- 6 个分层检查器测试、9 个路径检查器测试、5 个 FVR2 解析测试。公开 API 1613 行，负例覆盖 12 种签名变化，内部实现变化允许。17 个无引擎层按依赖次序编译，另 5 个在实际 Unity 中编译。路径与签名检查不会识别所有同签名逻辑变化。
- 7 个公开接口套件覆盖地形复现、运动、攻击、施工计划、生产、AI 和网格。地图 39 个通过，2 个不受支持的阵营数正确拒绝。98 条行军与 50,176 条轨迹数据行同历史输出一致。
- 桥梁 91 格耗矿 182，耐久 120 → 95 → 0，通行从断开到可通行，受损后仍通，摧毁后断开。坦克 Y 从 68 变为 63.01。视野状态 0 → 2 → 1 → 2，第三方仍为 0。高差 5 拒绝，高差 2 填 3 格，总价 104，附加 7.2 秒，重建 95。人物和坦克的涉水深度上限 1 和 2。
- Strategy 的 11 个危机场景、29 条战斗和 10 条经济数据以及四项世界契约与拆分前输出一致。历史 Balance-1.2 独立对照的 combat.csv 和 economy.csv 与 `reports/strategy/duels/paired2/legacy` 原产物逐字节相同。本轮未迁移或重编旧版播放器。
- 依赖检查确认 447 个 GUID 无重复，原 346 个 GUID 均保留。相对 70a069e，UnityStrategy 只涉及脚本、程序集引用与定义、局部开发说明和元数据。场景、Prefab、Shader、模型、ProjectSettings 及包锁未改。

### 五场固定种子联赛

|总阵营|种子、地貌|首次开火秒|模拟秒|结果码|开火数|重建数|
|---:|---|---:|---:|---:|---:|---:|
|2|7 山地|63.15|1469.75|1|2074|6|
|3|38 平原|60.70|1270.65|2|3015|7|
|4|101 混合|52.90|1463.45|2|5156|6|
|5|3521958119 峡谷|73.25|1954.35|5|6334|9|
|6|3932389379 平原|76.75|2850.00|0|6239|3|

结果码是胜方索引加一。0 表示到时未决。该组是自动联赛，和下方客户端脚本对局的蓝方行为不同。运行时间随主机负载变化，未用于判定规则。经[比对器](../../tools/governance/regression.py)核对，16 份固定输出一致。基线取重整前四份契约、危机和对决汇总，以及历史 `reports/strategy/travel` 与 `league` 的两份行军和十份对局输出。五份 result.csv 仅忽略 wall 列，逐分钟文件逐字节比较。检查证明这些可观察结果未变，未证明所有可能输入下每一帧完全等价。

### Windows 实机及发行包

- `reports/parallel/clean-b` 新检出后完成编辑器场景引用核验，16 项依赖，Win64 构建成功。`player.ps1 -Output reports/match -Seed 38 -Land plains -Opponents 2 -Limit 3100` 启动实际 EXE，使用有渲染的离屏脚本输入和加速模拟。独立执行 `audit.ps1 reports/match`，记录到 Tick 27215，即 1360.75 模拟秒，Engineering 获胜。全局 2289 条命令，913 受理、1376 拒绝，1296 条 AI 决策，24,211 笔矿石变化，2689 次射击。余额 480、1021、49。该局无爆炸，爆炸和工程由独立契约测试覆盖。
- teams.csv、ledger.csv、decisions.csv 与历史 1 倍速 `reports/strategy/live2` 的三份输出分别逐字节一致。脚本玩家频繁重试产生 1373 条拒绝，未改动策略。整份 FVR2 含 UTC 等非确定信息，不要求文件哈希相同。未进行新一轮人工全程 1 倍速试玩或性能基准。
- 同一客户端运行 `atelier/proof.ps1 -Pass Strategy -RunOnly`，完成 69 项资产和 3 个街区，`reports/atelier/Strategy-38` 下有 156 张 PNG。验证场景加载与显示流程，未做每张图的像素级审核。编辑器保留旧有 allowOcclusionWhenDynamic 弃用警告。
- 本地 `releases/Fogvale-Parallel-fe8c8f1-Win64.zip` 共 46,380,303 字节、261 项，清单复验并完整解压。SHA-256 为 `3493e6bac1753e0bb5e14eb2aca15dba77d7fc2e52657077827a61df2073aadf`。解压目录的 `Start-Fogvale.cmd` 启动 FogvaleStrategy.exe。仅本地测试，沿用[第三方限制](../../THIRD_PARTY.md)。

## 仍存边界

- 文件检查按 Git 差异工作，不能阻止文件系统越权。公共签名快照不覆盖全部条件编译组合、友元 internal 和方法体行为。Unit、Force 等仍有可变集合，部分状态写入依赖授权友元与代码审查。UI 有本局玩家便捷重载，AI 不使用这些重载。等级曲线和部分纯显示标签仍用有序表。
- 同一场景、Prefab、公共配置、装配器和同域分部类型仍需单人负责。UI 和表现的独立工作树可由 Unity 各自编译，当前自动化会加载该树的完整项目依赖。没有测九实例同时导入或 GPU 容量。
- 保留既有规则疑点。Workforce.WaitForClearance 对施工格上的可移动单位未先筛选阵营，存在把异方单位调离的风险，尚未单独动态复现。threeTierGap 样本受空袭后到 400 秒仍未发出防空指令。六方样本未决胜。均单独登记，不改变当前平衡。

## 入库与独立性审查

`review.py` 扫描本次索引和可达历史，输出只保留在 `reports/parallel/review-final/`。追踪清单 1089 项，最大单文件为美术源稿 city_library1.bbmodel，1,656,318 字节。无超过 10 MiB 的单个历史文件命中，未发现命令检查范围内的密钥、令牌、本机路径和误入库构建。三项文本邮箱提示来自两份第三方许可和测试专用无效地址。另查 Git 作者信息，历史 `94ea300` 含个人邮箱，本轮未改写作者或历史，公开前需单独复核。未向外部上传。

[四项素材](../art/LOCAL_ONLY.txt)及本机旧记录未随源码提交。从仓库恢复可玩工程仍需获授权的原补充包、Unity 安装和许可。`docs/PROGRESS.md` 与 `docs/MODULE_INDEX.md` 沿用本机历史资料管理，已更新本轮入口。新检出从 [docs/README.md](../README.md) 和本报告获取同一套现行说明，不依赖历史指南。

解压后按清单重新计算了全部 260 项文件的长度与 SHA-256，另有清单本身。角色分支实测错用其他角色参数被拒，错误对局摘要也被拒。三个第二轮单文件提交逐一核对合并后的内容、路径与第二父提交，均未变更。
