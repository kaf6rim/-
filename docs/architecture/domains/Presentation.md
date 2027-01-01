# 渲染与美术 · Fogvale.Presentation

[工事模型](../../art/ENGINEERING.md)由 ChunkView 随观察区块更新。SurfaceMesh 保留承重面的外观，IndustrialWorks 仅绘制对应的桥塔、桁架、架空斜撑和洞门。断桥和挖填按本方最后观测重建。

耕地网格在远近景都保留地块边界。田坎与弹坑剖面用独立土层，不能依赖草方块的顶色覆盖。垄脊起伏只进网格，不改地形检测。残麦与野草由固定种子和世界坐标共享分布，各阵营只显示已观察的烧痕。[美术尺度](../../art/TOWNS.md)

**运行职责和输入输出**　按世界观测更新模型、迷雾、关节和镜头。缺失引用由编辑器验证和实机图册排查。

**状态归属**　模型、材质、动画和特效缓存。不能通过 GameObject 反推 HP、建成或存活。

**地表**　UtilityView 依模拟提供的标点按镇合批，沿用遗迹视野着色。FieldMemory 只在阵营看见冲击或重新观察时更新该方记忆。ChunkView 用同一份观察结果刷新局部植被与远景地色。F5 对照使用开局原貌，不能写回任一阵营记忆。

**入口**　ArmyView、FortMesh、ReconDisplay、ModelCatalog、MapCamera。Scenery 根据世界提供的地标选择 [Valley 近远景](../../art/TOWNS.md)，StreetPlan 只补装饰。远方镜头与主镜头共用当前阵营的视野和倒树记忆。仅远方镜头可见的区块使用远景树，重叠区块只提交一次。跨域调用遵守[线程、事件与错误约定](../DOMAINS.md)。

**直接依赖**　Contracts、Terrain、Rules、Navigation、Generation、Construction、Entities、Economy、Combat、Meshing、World、Environment、Perception、Events。这里只列项目内程序集，完整边见[编译图](../CURRENT.md)。

**文件归属**　`presentation` 负责 [View/Presentation](../../../UnityStrategy/Assets/Fogvale/View/Presentation/) 下本程序集的实现。子程序集独立归属。新增和修改仅限[所有权清单](../../../tools/parallel/owners.json)允许的实现与本域测试。未分配文件归集成负责人，禁止越权编辑其他工作树、公共签名、场景、资源配置或程序集定义。

**验证**　`./tools/parallel/domain.ps1 -Domain presentation`。在工作树根执行，见[环境与集成](../../engineering/PARALLEL.md)。

**已知边界**　ArmyView 和 FortMesh 各自保留同域分部，避免两人同时改一个类型的内部协议。

[领域索引](README.md) · [本层指南](../../../UnityStrategy/Assets/Fogvale/View/Presentation/AGENTS.md)
