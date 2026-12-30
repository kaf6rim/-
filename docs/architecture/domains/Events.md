# 事件与回执 · Fogvale.Events

**运行职责和输入输出**　接收发令时事实、结果、流水与战斗事件，交观察端。未启用日志时不阻断正常决策。

**状态归属**　仅持有事件关联号和记录上下文，不接管模拟判断。

**入口**　ActionJournal、IOrderFacts、ICombatLog。跨域调用遵守[线程、事件与错误约定](../DOMAINS.md)。

**直接依赖**　Contracts、Entities。这里只列项目内程序集，完整边见[编译图](../CURRENT.md)。

**文件归属**　`integration` 负责 [World/Events](../../../UnityStrategy/Assets/Fogvale/World/Events/) 下本程序集的实现。子程序集独立归属。新增和修改仅限[所有权清单](../../../tools/parallel/owners.json)允许的实现与本域测试。未分配文件归集成负责人，禁止越权编辑其他工作树、公共签名、场景、资源配置或程序集定义。

**验证**　`./tools/parallel/smoke.ps1 -Case contracts`。在工作树根执行，见[环境与集成](../../engineering/PARALLEL.md)。

**已知边界**　同一步内顺序有意义，不能异步重排，也不能回调重发原命令。

[领域索引](README.md) · [本层指南](../../../UnityStrategy/Assets/Fogvale/World/Events/AGENTS.md)
