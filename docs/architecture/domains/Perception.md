# 阵营观察 · Fogvale.Perception

**运行职责和输入输出**　按观察源和遮挡更新每方当前可见格、地表记忆与最后所见设施。无视野不更新敌情。

**状态归属**　探索记录与当前有效感知。渲染用的地形副本只能消费已观察变化。

**入口**　Recon、VisionOrders、ReconTerrain。跨域调用遵守[线程、事件与错误约定](../DOMAINS.md)。

**直接依赖**　Contracts、Terrain、Entities、Rules。这里只列项目内程序集，完整边见[编译图](../CURRENT.md)。

**文件归属**　`integration` 负责 [World/Perception](../../../UnityStrategy/Assets/Fogvale/World/Perception/) 下本程序集的实现。子程序集独立归属。新增和修改仅限[所有权清单](../../../tools/parallel/owners.json)允许的实现与本域测试。未分配文件归集成负责人，禁止越权编辑其他工作树、公共签名、场景、资源配置或程序集定义。

**验证**　`./tools/parallel/smoke.ps1 -Case contracts`。在工作树根执行，见[环境与集成](../../engineering/PARALLEL.md)。

**已知边界**　刷新间隔使情报时间与物理变化不同，显示对照不改变侦察。

[领域索引](README.md) · [本层指南](../../../UnityStrategy/Assets/Fogvale/World/Perception/AGENTS.md)
