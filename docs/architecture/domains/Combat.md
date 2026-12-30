# 交火与伤害 · Fogvale.Combat

**运行职责和输入输出**　根据可见性、弹型和真实位置结算攻击、护盾与溅射。回调环境、受击停工与死亡处理。

**状态归属**　弹丸、攻击时刻和有效伤害。完全吸收不触发停工，死亡交世界退场。

**入口**　FireControl、ICombatField、IWorkInterrupt。跨域调用遵守[线程、事件与错误约定](../DOMAINS.md)。

**直接依赖**　Contracts、Rules、Terrain、Navigation、Entities、Events。这里只列项目内程序集，完整边见[编译图](../CURRENT.md)。

**文件归属**　`combat` 负责 [World/Combat](../../../UnityStrategy/Assets/Fogvale/World/Combat/) 下本程序集的实现。子程序集独立归属。新增和修改仅限[所有权清单](../../../tools/parallel/owners.json)允许的实现与本域测试。未分配文件归集成负责人，禁止越权编辑其他工作树、公共签名、场景、资源配置或程序集定义。

**验证**　`./tools/parallel/domain.ps1 -Domain combat`，另跑 `./tools/parallel/smoke.ps1 -Case contracts`。在工作树根执行，见[环境与集成](../../engineering/PARALLEL.md)。

**已知边界**　不依赖具体工单、AI 或经济实现。不可由视觉弹道推算命中。

[领域索引](README.md) · [本层指南](../../../UnityStrategy/Assets/Fogvale/World/Combat/AGENTS.md)
