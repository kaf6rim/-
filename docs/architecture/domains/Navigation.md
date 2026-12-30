# 可达性与路径 · Fogvale.Navigation

**运行职责和输入输出**　接收移动能力、起点、终点与当前空间，返回支撑、阻断或分段路径，由运动执行层决定重试。

**状态归属**　候选边和搜索缓存。无权写入天然列、工单和矿石。

**入口**　Passage、Route、Leg。跨域调用遵守[线程、事件与错误约定](../DOMAINS.md)。

**直接依赖**　Contracts、Rules、Terrain。这里只列项目内程序集，完整边见[编译图](../CURRENT.md)。

**文件归属**　`navigation` 负责 [World/Navigation](../../../UnityStrategy/Assets/Fogvale/World/Navigation/) 下本程序集的实现。子程序集独立归属。新增和修改仅限[所有权清单](../../../tools/parallel/owners.json)允许的实现与本域测试。未分配文件归集成负责人，禁止越权编辑其他工作树、公共签名、场景、资源配置或程序集定义。

**验证**　`./tools/parallel/domain.ps1 -Domain navigation`，另跑 `./tools/parallel/smoke.ps1 -Case contracts`。在工作树根执行，见[环境与集成](../../engineering/PARALLEL.md)。

**已知边界**　道路不加速。水深按实际支撑层判断，规划阶段禁止碾压。

[领域索引](README.md) · [本层指南](../../../UnityStrategy/Assets/Fogvale/World/Navigation/AGENTS.md)
