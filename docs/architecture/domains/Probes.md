# 运行探针与测试 · Fogvale.Probes

**运行职责和输入输出**　由场景根按验证参数启动。读取指定场景和运行结果，输出到本次独立目录。

**状态归属**　仅持有脚本输入和量测，失败保留日志与现场。

**入口**　Testing 下的探针、WindowInput、Fogvale.Probes.asmref。跨域调用遵守[线程、事件与错误约定](../DOMAINS.md)。

**直接依赖**　Contracts、Terrain、Rules、Navigation、Generation、Construction、Entities、Economy、Combat、Meshing、World、AI、Recording、Presentation、UI、Environment、Perception、Events。这里只列项目内程序集，完整边见[编译图](../CURRENT.md)。

**文件归属**　`integration` 负责 [View/Probes](../../../UnityStrategy/Assets/Fogvale/View/Probes/) 下本程序集的实现。子程序集独立归属。新增和修改仅限[所有权清单](../../../tools/parallel/owners.json)允许的实现与本域测试。未分配文件归集成负责人，禁止越权编辑其他工作树、公共签名、场景、资源配置或程序集定义。

**验证**　`./tools/parallel/domain.ps1 -Domain ui`。在工作树根执行，见[环境与集成](../../engineering/PARALLEL.md)。

**已知边界**　[Testing 指南](../../../UnityStrategy/Assets/Fogvale/Testing/AGENTS.md)适用于宿主契约，清单列出的具体探针可由 UI 独立修改。夹具可使用额外权限，不能作为正式 AI 的数据入口。

[领域索引](README.md) · [本层指南](../../../UnityStrategy/Assets/Fogvale/View/Probes/AGENTS.md)
