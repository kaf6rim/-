# 区块几何 · Fogvale.Meshing

**运行职责和输入输出**　从地形采样构造区块表面数据，交表现端上传。无可见面时不改变物理支撑。

**状态归属**　仅有可重建几何。碰撞和净空不依赖网格。

**入口**　ChunkMesher。跨域调用遵守[线程、事件与错误约定](../DOMAINS.md)。

**直接依赖**　Contracts、Terrain。这里只列项目内程序集，完整边见[编译图](../CURRENT.md)。

**文件归属**　`presentation` 负责 [World/Meshing](../../../UnityStrategy/Assets/Fogvale/World/Meshing/) 下本程序集的实现。子程序集独立归属。新增和修改仅限[所有权清单](../../../tools/parallel/owners.json)允许的实现与本域测试。未分配文件归集成负责人，禁止越权编辑其他工作树、公共签名、场景、资源配置或程序集定义。

**验证**　`./tools/parallel/domain.ps1 -Domain presentation`，另跑 `./tools/parallel/smoke.ps1 -Case contracts`。在工作树根执行，见[环境与集成](../../engineering/PARALLEL.md)。

**已知边界**　网格单测不能验证 URP、阴影和实际材质。

[领域索引](README.md) · [本层指南](../../../UnityStrategy/Assets/Fogvale/World/Meshing/AGENTS.md)
