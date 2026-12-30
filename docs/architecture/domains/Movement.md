# 运动与飞行 · Fogvale.Movement

**运行职责和输入输出**　接收已接受的移动任务，逐段重验后推进真实位置。支撑失效时下落、阻塞或重规划。

**状态归属**　运行中的姿态、目标、路径、搜索与受阻状态。初始化和装卸由部署及后勤处理。

**入口**　Movement、IMovementOrders 由上层 Army 实现。跨域调用遵守[线程、事件与错误约定](../DOMAINS.md)。

**直接依赖**　Contracts、Rules、Terrain、Navigation、Entities。这里只列项目内程序集，完整边见[编译图](../CURRENT.md)。

**文件归属**　`navigation` 负责 [World/Movement](../../../UnityStrategy/Assets/Fogvale/World/Movement/) 下本程序集的实现。子程序集独立归属。新增和修改仅限[所有权清单](../../../tools/parallel/owners.json)允许的实现与本域测试。未分配文件归集成负责人，禁止越权编辑其他工作树、公共签名、场景、资源配置或程序集定义。

**验证**　`./tools/parallel/domain.ps1 -Domain navigation`，另跑 `./tools/parallel/smoke.ps1 -Case contracts`。在工作树根执行，见[环境与集成](../../engineering/PARALLEL.md)。

**已知边界**　保留接触时碾压、分段移动、空中净空和无单位体积阻塞。

[领域索引](README.md) · [本层指南](../../../UnityStrategy/Assets/Fogvale/World/Movement/AGENTS.md)
