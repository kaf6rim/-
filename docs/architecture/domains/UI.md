# 玩家与指挥 · Fogvale.UI

**运行职责和输入输出**　接收键鼠、设置和本方视图，生成操作意图，展示报价和命令反馈，重开时换绑对局。

**状态归属**　交互选区、编组、当前预览和面板状态。工人候选通过明确选择入口传给玩家适配器。

**入口**　BattleSession、UnitOrders、SquadOrders、ProjectControls、RulesDesk、TacticalMap。RemoteWatch 从本方观察取得远方部队、受击地点和可见对手。WatchPanels 处理侧栏开合、滑块及主镜头定位。收起时保留本方分组及警报，停止辅助镜头取景并释放纹理。跨域调用遵守[线程、事件与错误约定](../DOMAINS.md)。

**直接依赖**　Contracts、Terrain、Rules、Navigation、Generation、Construction、Entities、Economy、Combat、Meshing、World、AI、Recording、Presentation、Environment、Perception、Events。这里只列项目内程序集，完整边见[编译图](../CURRENT.md)。

**文件归属**　`ui` 负责 [View/UI](../../../UnityStrategy/Assets/Fogvale/View/UI/) 下本程序集的实现。子程序集独立归属。新增和修改仅限[所有权清单](../../../tools/parallel/owners.json)允许的实现与本域测试。未分配文件归集成负责人，禁止越权编辑其他工作树、公共签名、场景、资源配置或程序集定义。

**验证**　`./tools/parallel/domain.ps1 -Domain ui`。在工作树根执行，见[环境与集成](../../engineering/PARALLEL.md)。

**已知边界**　界面可接触具体模型，不得修改世界字段。高频显示不推进模拟时钟。

[领域索引](README.md) · [本层指南](../../../UnityStrategy/Assets/Fogvale/View/UI/AGENTS.md)
