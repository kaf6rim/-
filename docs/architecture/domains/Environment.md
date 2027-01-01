# 环境与遗迹 · Fogvale.Environment

聚落选田时沿道路可达范围寻找整片等高的天然土。逐行检查田内、田埂和同高接路口，禁止为种田削坡或填水。无合格地块就跳过。耕地方向与地类由环境层提供，麦草外观由表现层生成。[验收](../../iterations/SETTLEMENTS.md)

**运行职责和输入输出**　装配层提供地形、障碍和能力。爆炸决定树木倒伏，在倒伏完成时释放障碍。

**状态归属**　环境物、树根、倒伏阶段、聚落道路、设施端点、耕地与持续烧痕。爆炸请求来自战斗，人员任务交工程处理。维护支路和田块不改导航成本。设施与作物不产出资源。

**生成顺序**　[TownRoutes](../../../UnityStrategy/Assets/Fogvale/World/Environment/TownRoutes.cs) 连接镇心与桥隧，地块沿街落位。[Utilities](../../../UnityStrategy/Assets/Fogvale/World/Environment/Utilities.cs) 选整组电网、取水点、溢流坝和路灯。[Farmland](../../../UnityStrategy/Assets/Fogvale/World/Environment/Farmland.cs) 沿可达道路筛平地，记录作物行向及独立的对局烧痕。半径来自现有爆炸。初始遗迹着色保持独立。

**入口**　LandscapeInputs、Landscape、Feedback。战略地图先完成桥线、矿区与弹坑布置，再由 [Townships](../../../UnityStrategy/Assets/Fogvale/World/Environment/Townships.cs) 检查干燥地基、门前通路和泵站取水方向，登记真实阻挡，最后种树。树根中心及相邻八格必须干燥。[合并复核](../../iterations/VALLEY_MERGE.md)。跨域调用遵守[线程、事件与错误约定](../DOMAINS.md)。

**直接依赖**　Contracts、Terrain、Navigation、Rules、Entities、Generation、Construction。这里只列项目内程序集，完整边见[编译图](../CURRENT.md)。

**文件归属**　`terrain` 负责 [World/Environment](../../../UnityStrategy/Assets/Fogvale/World/Environment/) 下本程序集的实现。子程序集独立归属。新增和修改仅限[所有权清单](../../../tools/parallel/owners.json)允许的实现与本域测试。未分配文件归集成负责人，禁止越权编辑其他工作树、公共签名、场景、资源配置或程序集定义。

**验证**　`./tools/parallel/domain.ps1 -Domain terrain`，另跑 `./tools/parallel/smoke.ps1 -Case contracts`。在工作树根执行，见[环境与集成](../../engineering/PARALLEL.md)。

**已知边界**　Landscape 的七个分部共用环境状态。改倒伏时必须检查寻路失效与受击停工。

[领域索引](README.md) · [本层指南](../../../UnityStrategy/Assets/Fogvale/World/Environment/AGENTS.md)
