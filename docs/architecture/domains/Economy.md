# 矿石与生产 · Fogvale.Economy

**运行职责和输入输出**　接收阵营、训练或撤销请求及采集进度。检查资格、容量与预算，返回结果和流水。

**状态归属**　唯一余额、采集余量、训练与应急计时。工单按自身规则计算金额后通过受控入口入账。

**入口**　Force.Ore、Production、IOrderIssuer。跨域调用遵守[线程、事件与错误约定](../DOMAINS.md)。

**直接依赖**　Contracts、Rules、Entities、Events。这里只列项目内程序集，完整边见[编译图](../CURRENT.md)。

**文件归属**　`economy` 负责 [World/Economy](../../../UnityStrategy/Assets/Fogvale/World/Economy/) 下本程序集的实现。子程序集独立归属。新增和修改仅限[所有权清单](../../../tools/parallel/owners.json)允许的实现与本域测试。未分配文件归集成负责人，禁止越权编辑其他工作树、公共签名、场景、资源配置或程序集定义。

**验证**　`./tools/parallel/domain.ps1 -Domain economy`，另跑 `./tools/parallel/smoke.ps1 -Case crisis`。在工作树根执行，见[环境与集成](../../engineering/PARALLEL.md)。

**已知边界**　撤销退款可超过即时仓容。销毁仓库和应急恢复须保留旧结算。

[领域索引](README.md) · [本层指南](../../../UnityStrategy/Assets/Fogvale/World/Economy/AGENTS.md)
