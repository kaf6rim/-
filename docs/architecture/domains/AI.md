# 独立指挥 · Fogvale.AI

**运行职责和输入输出**　接受绑定阵营及策略，读取己方、公开矿点、可见与记忆情报，按时发令并根据拒绝或战损重新决策。

**状态归属**　每位指挥器独立持有计划、威胁、预算评估、失败和冷却。

**入口**　TrialCommander.Tick、FactionOrders、FactionView。跨域调用遵守[线程、事件与错误约定](../DOMAINS.md)。

**直接依赖**　Contracts、Rules、World、Construction、Entities。这里只列项目内程序集，完整边见[编译图](../CURRENT.md)。

**文件归属**　`ai` 负责 [World/AI](../../../UnityStrategy/Assets/Fogvale/World/AI/) 下本程序集的实现。子程序集独立归属。新增和修改仅限[所有权清单](../../../tools/parallel/owners.json)允许的实现与本域测试。未分配文件归集成负责人，禁止越权编辑其他工作树、公共签名、场景、资源配置或程序集定义。

**验证**　`./tools/parallel/domain.ps1 -Domain ai`，另跑 `./tools/parallel/smoke.ps1 -Case crisis`。在工作树根执行，见[环境与集成](../../engineering/PARALLEL.md)。

**已知边界**　能看到的目标不保证届时可达。只经绑定入口访问，禁止直接读全图、其他库存和 UI。

[领域索引](README.md) · [本层指南](../../../UnityStrategy/Assets/Fogvale/World/AI/AGENTS.md)
