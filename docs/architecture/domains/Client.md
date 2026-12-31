# 场景生命周期 · Fogvale.Client

**运行职责和输入输出**　创建、连接、更新和释放会话、输入、画面及诊断，加载失败由宿主和编辑器报告。

**状态归属**　只管理实例引用与序列化入口，场景脚本 GUID 必须保持。

**入口**　FogvaleGame.Compose、Unity 生命周期回调。LateUpdate 先向战况栏请求本帧辅助镜头，再把主镜头和可选辅助镜头交给 ArmyView.DrawScenery。关闭战况栏后仅处理主镜头。跨域调用遵守[线程、事件与错误约定](../DOMAINS.md)。

**直接依赖**　World、Contracts、Rules、Terrain、Navigation、Generation、Construction、Meshing、Recording、Entities、Economy、AI、Combat、Presentation、UI、Probes、Environment、Perception、Events。这里只列项目内程序集，完整边见[编译图](../CURRENT.md)。

**文件归属**　`integration` 负责 [View](../../../UnityStrategy/Assets/Fogvale/View/) 下本程序集的实现。子程序集独立归属。新增和修改仅限[所有权清单](../../../tools/parallel/owners.json)允许的实现与本域测试。未分配文件归集成负责人，禁止越权编辑其他工作树、公共签名、场景、资源配置或程序集定义。

**验证**　`./tools/parallel/domain.ps1 -Domain ui`。在工作树根执行，见[环境与集成](../../engineering/PARALLEL.md)。

**已知边界**　保留旧工具的少数转发入口，禁止重新引入分部类或写入经济和战斗规则。

[领域索引](README.md) · [本层指南](../../../UnityStrategy/Assets/Fogvale/View/AGENTS.md)
