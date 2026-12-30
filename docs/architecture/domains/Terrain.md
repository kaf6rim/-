# 地形与水 · Fogvale.Terrain

**运行职责和输入输出**　接收工序、冲击和移动接触引起的格修改。检查保护并更新支撑、水格、区块版本和通知。

**状态归属**　天然列、差量、构件耐久和水体队列。拒绝时由调用工序处理。

**入口**　VoxelWorld.Set、WaterSimulation、WorldGeometry。跨域调用遵守[线程、事件与错误约定](../DOMAINS.md)。

**直接依赖**　Contracts。这里只列项目内程序集，完整边见[编译图](../CURRENT.md)。

**文件归属**　`terrain` 负责 [World/Terrain](../../../UnityStrategy/Assets/Fogvale/World/Terrain/) 下本程序集的实现。子程序集独立归属。新增和修改仅限[所有权清单](../../../tools/parallel/owners.json)允许的实现与本域测试。未分配文件归集成负责人，禁止越权编辑其他工作树、公共签名、场景、资源配置或程序集定义。

**验证**　`./tools/parallel/domain.ps1 -Domain terrain`，另跑 `./tools/parallel/smoke.ps1 -Case contracts`。在工作树根执行，见[环境与集成](../../engineering/PARALLEL.md)。

**已知边界**　同列可有多层面，不能只查最高面。水模拟与地形同一编译边界。

[领域索引](README.md) · [本层指南](../../../UnityStrategy/Assets/Fogvale/World/Terrain/AGENTS.md)
