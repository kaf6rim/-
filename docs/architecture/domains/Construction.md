# 工程与建筑 · Fogvale.Construction

**运行职责和输入输出**　请求先报价，提交时复核，绑定人员并收款。失效预览抛参数异常，失败有原因。执行结果通知记录器。

**状态归属**　派工、工序进度、设施地基、升级和重建。地形交 VoxelWorld，款项交阵营账本。

**入口**　ICrewOrders、IWorkSession、BuildingWorks、WorkInterrupt。跨域调用遵守[线程、事件与错误约定](../DOMAINS.md)。

**直接依赖**　Contracts、Rules、Terrain、Entities、Navigation、Movement、Events、Economy。这里只列项目内程序集，完整边见[编译图](../CURRENT.md)。

**文件归属**　`construction` 负责 [World/Construction](../../../UnityStrategy/Assets/Fogvale/World/Construction/) 下本程序集的实现。子程序集独立归属。新增和修改仅限[所有权清单](../../../tools/parallel/owners.json)允许的实现与本域测试。未分配文件归集成负责人，禁止越权编辑其他工作树、公共签名、场景、资源配置或程序集定义。

**验证**　`./tools/parallel/domain.ps1 -Domain construction`，另跑 `./tools/parallel/smoke.ps1 -Case contracts`。在工作树根执行，见[环境与集成](../../engineering/PARALLEL.md)。

**已知边界**　主动取消与受击失败的退费不同。清场对异方可移动单位的处理仍待复核。

[领域索引](README.md) · [本层指南](../../../UnityStrategy/Assets/Fogvale/World/Construction/AGENTS.md)
