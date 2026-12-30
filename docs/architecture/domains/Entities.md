# 实体状态 · Fogvale.Entities

**运行职责和输入输出**　部署或生产分配身份。向感知、战斗、工程和运动提供目标、能力和实际存活状态。

**状态归属**　承载唯一的单位和设施数据。写入按字段分配给各结算方，实例登记和退场归 World。

**入口**　Unit、Post、Contact。跨域调用遵守[线程、事件与错误约定](../DOMAINS.md)。

**直接依赖**　Contracts、Rules、Navigation。这里只列项目内程序集，完整边见[编译图](../CURRENT.md)。

**文件归属**　`integration` 负责 [World/Entities](../../../UnityStrategy/Assets/Fogvale/World/Entities/) 下本程序集的实现。子程序集独立归属。新增和修改仅限[所有权清单](../../../tools/parallel/owners.json)允许的实现与本域测试。未分配文件归集成负责人，禁止越权编辑其他工作树、公共签名、场景、资源配置或程序集定义。

**验证**　`./tools/parallel/smoke.ps1 -Case types`。在工作树根执行，见[环境与集成](../../engineering/PARALLEL.md)。

**已知边界**　部分列表和字段仍可变，友元有内部写权限，禁止跨领域保存并修改引用。

[领域索引](README.md) · [本层指南](../../../UnityStrategy/Assets/Fogvale/World/Entities/AGENTS.md)
