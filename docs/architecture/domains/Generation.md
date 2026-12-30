# 战区生成 · Fogvale.Generation

**运行职责和输入输出**　由开局参数生成地貌、候选营地与道路勘察结果，不可行的布局交启动端报告。

**状态归属**　只负责开局布置和验收，开局后的可通行性以实际世界为准。

**入口**　MapGenerator.Generate、Survey、CampAtlas。跨域调用遵守[线程、事件与错误约定](../DOMAINS.md)。

**直接依赖**　Contracts、Rules、Terrain、Navigation。这里只列项目内程序集，完整边见[编译图](../CURRENT.md)。

**文件归属**　`terrain` 负责 [World/Generation](../../../UnityStrategy/Assets/Fogvale/World/Generation/) 下本程序集的实现。子程序集独立归属。新增和修改仅限[所有权清单](../../../tools/parallel/owners.json)允许的实现与本域测试。未分配文件归集成负责人，禁止越权编辑其他工作树、公共签名、场景、资源配置或程序集定义。

**验证**　`./tools/parallel/domain.ps1 -Domain terrain`，另跑 `./tools/parallel/smoke.ps1 -Case map`。在工作树根执行，见[环境与集成](../../engineering/PARALLEL.md)。

**已知边界**　生成器能访问全图，不能把出生顺序提供给 AI。

[领域索引](README.md) · [本层指南](../../../UnityStrategy/Assets/Fogvale/World/Generation/AGENTS.md)
