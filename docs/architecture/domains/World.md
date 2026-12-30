# 模拟装配与调度 · Fogvale.World

**运行职责和输入输出**　正式开局装配服务与各方指令入口，按固定步调用结算，处理拒单反馈、部署、退场和终局。

**状态归属**　对局关系、实体登记、阵营操作资格和胜负。工程时钟触发固定步。

**入口**　Army、Engagement、IFactionOrders、FactionView、WorkSession。跨域调用遵守[线程、事件与错误约定](../DOMAINS.md)。

**直接依赖**　Contracts、Rules、Terrain、Navigation、Generation、Construction、Entities、Economy、Combat、Movement、Environment、Perception、Events。这里只列项目内程序集，完整边见[编译图](../CURRENT.md)。

**文件归属**　`integration` 负责 [World](../../../UnityStrategy/Assets/Fogvale/World/) 下本程序集的实现。子程序集独立归属。新增和修改仅限[所有权清单](../../../tools/parallel/owners.json)允许的实现与本域测试。未分配文件归集成负责人，禁止越权编辑其他工作树、公共签名、场景、资源配置或程序集定义。

**验证**　`./tools/parallel/smoke.ps1 -Case crisis`。在工作树根执行，见[环境与集成](../../engineering/PARALLEL.md)。

**已知边界**　兼容单机操作仍使用本局玩家视角。多代理只传显式上下文，禁止以切换视角代替发令。

[领域索引](README.md) · [本层指南](../../../UnityStrategy/Assets/Fogvale/World/AGENTS.md)
