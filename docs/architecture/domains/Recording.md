# 事件保存与恢复 · Fogvale.Recording

**运行职责和输入输出**　读取实际决策、双精度位置、增量和快照，写入独立文件。记录异常由宿主提示。

**状态归属**　仅输出与缓冲。战斗判定和随机结果来自模拟。

**入口**　MatchRecord、MatchStream、FVR2。跨域调用遵守[线程、事件与错误约定](../DOMAINS.md)。

**直接依赖**　Contracts、Rules、Terrain、Navigation、Construction、World、Entities、Economy、Combat、Environment、Perception、Events。这里只列项目内程序集，完整边见[编译图](../CURRENT.md)。

**文件归属**　`integration` 负责 [World/Recording](../../../UnityStrategy/Assets/Fogvale/World/Recording/) 下本程序集的实现。子程序集独立归属。新增和修改仅限[所有权清单](../../../tools/parallel/owners.json)允许的实现与本域测试。未分配文件归集成负责人，禁止越权编辑其他工作树、公共签名、场景、资源配置或程序集定义。

**验证**　`python -B tools/unity/strategy/fvr2_test.py`。在工作树根执行，见[环境与集成](../../engineering/PARALLEL.md)。

**已知边界**　旧格式保留带符号任务字段。禁止将文件编码重新用于派工。

[领域索引](README.md) · [本层指南](../../../UnityStrategy/Assets/Fogvale/World/Recording/AGENTS.md)
