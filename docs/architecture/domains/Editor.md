# 编辑器与构建 · Fogvale.Editor

**运行职责和输入输出**　仅编辑器打开场景、检查脚本与资源并生成 Win64 玩家。失败即阻止交付。

**状态归属**　源场景和打包入口由集成负责人独占，构建写独立目录。

**入口**　ProjectChecks.Verify、ProjectSetup.Build、Workshop、ValleyStudio。场景检查分别校验 Workshop 和动态加载的 Valley 资源。ValleyStudio.Check 仅读取，显式执行 Sync 才会写回贴图导入设置、材质和预制件。跨域调用遵守[线程、事件与错误约定](../DOMAINS.md)。

**直接依赖**　World、Client、Contracts、Rules、Terrain、Navigation、Generation、Construction、Meshing、Recording、Entities、Economy、AI、Combat、Presentation、UI、Environment、Perception、Events。这里只列项目内程序集，完整边见[编译图](../CURRENT.md)。

**文件归属**　`integration` 负责 [Editor](../../../UnityStrategy/Assets/Fogvale/Editor/) 下本程序集的实现。子程序集独立归属。新增和修改仅限[所有权清单](../../../tools/parallel/owners.json)允许的实现与本域测试。未分配文件归集成负责人，禁止越权编辑其他工作树、公共签名、场景、资源配置或程序集定义。

**验证**　`./tools/unity/strategy/build.ps1`。在工作树根执行，见[环境与集成](../../engineering/PARALLEL.md)。

**已知边界**　批处理验证不代表 GPU 性能或完整人类试玩，包必须带 Mono 和数据目录。

[领域索引](README.md) · [本层指南](../../../UnityStrategy/Assets/Fogvale/Editor/AGENTS.md)
