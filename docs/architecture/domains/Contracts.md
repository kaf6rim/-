# 共享标识与命令 · Fogvale.Contracts

**运行职责和输入输出**　由发令方把双精度坐标、阵营和工人集合转为请求值。复制工人 ID，拒绝负阵营和非正对象号。

**状态归属**　只定义身份、形状和调用语义，不持有世界实例。

**入口**　Place、EntityId、WorkId、OrderContext、IWorkInterrupt。跨域调用遵守[线程、事件与错误约定](../DOMAINS.md)。

**直接依赖**　无项目内依赖。这里只列项目内程序集，完整边见[编译图](../CURRENT.md)。

**文件归属**　`integration` 负责 [World/Core](../../../UnityStrategy/Assets/Fogvale/World/Core/) 下本程序集的实现。子程序集独立归属。新增和修改仅限[所有权清单](../../../tools/parallel/owners.json)允许的实现与本域测试。未分配文件归集成负责人，禁止越权编辑其他工作树、公共签名、场景、资源配置或程序集定义。

**验证**　`./tools/parallel/smoke.ps1 -Case types`。在工作树根执行，见[环境与集成](../../engineering/PARALLEL.md)。

**已知边界**　同号跨种类不同，空工人集合允许自动选人。持久化转换归记录端。

[领域索引](README.md) · [本层指南](../../../UnityStrategy/Assets/Fogvale/World/Core/AGENTS.md)
