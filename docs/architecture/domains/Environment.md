# 环境与遗迹 · Fogvale.Environment

**运行职责和输入输出**　装配层提供地形、障碍和能力。爆炸决定树木倒伏，在倒伏完成时释放障碍。

**状态归属**　环境物、树根与倒伏阶段。爆炸请求来自战斗，人员任务交工程处理。

**入口**　LandscapeInputs、Landscape、Feedback。战略地图先完成桥线、矿区与弹坑布置，再由 [Townships](../../../UnityStrategy/Assets/Fogvale/World/Environment/Townships.cs) 检查干燥地基、门前通路和泵站取水方向，登记真实阻挡，最后种树。树根中心及相邻八格必须干燥。[合并复核](../../iterations/VALLEY_MERGE.md)。跨域调用遵守[线程、事件与错误约定](../DOMAINS.md)。

**直接依赖**　Contracts、Terrain、Navigation、Rules、Entities、Generation、Construction。这里只列项目内程序集，完整边见[编译图](../CURRENT.md)。

**文件归属**　`terrain` 负责 [World/Environment](../../../UnityStrategy/Assets/Fogvale/World/Environment/) 下本程序集的实现。子程序集独立归属。新增和修改仅限[所有权清单](../../../tools/parallel/owners.json)允许的实现与本域测试。未分配文件归集成负责人，禁止越权编辑其他工作树、公共签名、场景、资源配置或程序集定义。

**验证**　`./tools/parallel/domain.ps1 -Domain terrain`，另跑 `./tools/parallel/smoke.ps1 -Case contracts`。在工作树根执行，见[环境与集成](../../engineering/PARALLEL.md)。

**已知边界**　Landscape 的七个分部共用环境状态。改倒伏时必须检查寻路失效与受击停工。

[领域索引](README.md) · [本层指南](../../../UnityStrategy/Assets/Fogvale/World/Environment/AGENTS.md)
