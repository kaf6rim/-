# 领域契约索引

跨域任务归属见[军事任务系统](../MISSIONS.md)。调度和任务查询由 World 负责，UI 只向模拟提交草案。

同一领域可包含多个程序集。本文列出项目内的直接依赖。`integration` 在本地集成分支串行维护公共边界。独立角色只修改授权实现，任何公共 API 变化先过集成复核。工具链、分支、测试和构建见[独立开发](../../engineering/PARALLEL.md)。[初版冻结契约](V1.md)记载拆分起点。

|程序集与独立说明|职责|工作树角色|
|---|---|---|
|[Contracts](Contracts.md)|共享标识与命令|`integration`|
|[Rules](Rules.md)|制度与配置|`integration`|
|[Terrain](Terrain.md)|地形与水|`terrain`|
|[Generation](Generation.md)|战区生成|`terrain`|
|[Environment](Environment.md)|环境与遗迹|`terrain`|
|[Navigation](Navigation.md)|可达性与路径|`navigation`|
|[Movement](Movement.md)|运动与飞行|`navigation`|
|[Entities](Entities.md)|实体状态|`integration`|
|[Events](Events.md)|事件与回执|`integration`|
|[Economy](Economy.md)|矿石与生产|`economy`|
|[Construction](Construction.md)|工程与建筑|`construction`|
|[Combat](Combat.md)|交火与伤害|`combat`|
|[Perception](Perception.md)|阵营观察|`integration`|
|[World](World.md)|模拟装配与调度|`integration`|
|[AI](AI.md)|独立指挥|`ai`|
|[Recording](Recording.md)|事件保存与恢复|`integration`|
|[Meshing](Meshing.md)|区块几何|`presentation`|
|[Presentation](Presentation.md)|渲染与美术|`presentation`|
|[UI](UI.md)|玩家与指挥|`ui`|
|[Probes](Probes.md)|运行探针与测试|`integration`|
|[Client](Client.md)|场景生命周期|`integration`|
|[Editor](Editor.md)|编辑器与构建|`integration`|
