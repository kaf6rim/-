# 雾谷战区 · 资料地图

第一次玩先看[作战席操作](design/MISSIONS.md)。接手开发先看[本轮合并与验收](iterations/INTEGRATION.md)和[目录使用规范](engineering/WORKSPACE.md)。同一条规则只在一个位置维护，历史记录保留当时的种子、版本和失败样本。

## 本轮功能

|内容|规则与实现|实验和证据|
|---|---|---|
|任务、开局经济、防护阵列|[操作](design/MISSIONS.md) · [任务契约](architecture/MISSIONS.md)|[窗口复测](engineering/MISSIONS.md) · [追踪表](iterations/MISSION_CHECKS.md) · [交战研究](research/MISSION_FIRE.md)|
|山谷聚落、给水供电、农田和记忆|[美术规范](art/TOWNS.md) · [环境归属](architecture/domains/Environment.md)|[聚落实测](iterations/SETTLEMENTS.md) · [模型清单](art/valley.csv)|
|选址、矿石、地形与视野|[生成机制](architecture/STRATEGY_TERRAIN.md) · [三维观察](research/STRATEGY_VISION.md)|[仿真](iterations/STRATEGY_TERRAIN.md) · [实战与断桥](iterations/STRATEGY_BATTLES.md) · [反方复核](iterations/STRATEGY_REDTEAM.md)|
|桥梁、坡道、隧道|[模型与截面](art/ENGINEERING.md) · [表现归属](architecture/domains/Presentation.md)|[可复现几何检查](../tools/unity/strategy/atelier/engineering/) · [交通变化](research/STRATEGY_TRAFFIC.md)|

## 长期维护

|问题|权威入口|状态和维护责任|
|---|---|---|
|山谷为何成为战场，玩家为谁而战|[故事背景](design/README.md#故事背景)|核心设定。山谷地理、战前聚落、矿脉争夺与玩家目标|
|如何开局和下令，规则是什么|[设计](design/README.md) · [全参数表](design/PARAMETERS.md)|现行。规则作者改源码后重新生成表|
|事实和写权限在哪里|[世界模型](architecture/WORLD_MODEL.md) · [领域边界和调用图](architecture/DOMAINS.md)|按字段确定实际写入者与更新顺序|
|如何并行修改和验收|[22 个领域说明](architecture/domains/README.md) · [分支与所有权](engineering/PARALLEL.md) · [两轮并行记录](iterations/PARALLEL_EVIDENCE.md) · [交付和遗留风险](iterations/PARALLEL.md)|集成负责人冻结接口和共享文件，开发者在各自工作树复测|
|实际依赖了什么|[编译依赖](architecture/CURRENT.md) · [决策记录](decisions/README.md)|代码作者重建图，迁移前后核对增量|
|如何测试、构建、读对局|[工程指南](engineering/README.md) · [世界契约](engineering/CONTRACTS.md) · [记录格式](engineering/RECORDS.md)|工程作者复跑，原始日志仅存本机|
|如何修改单位和建筑外观|[Blockbench 制作入口](art/README.md) · `art/WORKSHOP.md` · `art/REFERENCES.md` · `art/workshop.csv`|沿用原关节、阵营材质与可编辑源稿，复查客户端六视图和街区|
|可用哪些素材|[美术管线](art/README.md) · [来源](../THIRD_PARTY.md) · [改造前资源基线](art/inventory.csv)|素材导入者补齐来源、授权和哈希|
|实际改了什么|[变更记录](../CHANGELOG.md) · [对战实验](iterations/STRATEGY.md) · [重整验收](iterations/REORGANIZATION.md)|每个阶段说明证据、未通过项和回退方案|
|可以公开吗|[版本与归档](releases/README.md) · [入库审查](releases/REPOSITORY.md)|仅限本地。发布负责人复核素材、许可及包清单|
|原则源自哪里|[研究](research/WORLD_FIRST.md)|设计研究，不能直接改变规则|
|助手如何接手|[全局入口](../AGENTS.md) · [模拟](../UnityStrategy/Assets/Fogvale/World/AGENTS.md) · [客户端](../UnityStrategy/Assets/Fogvale/View/AGENTS.md) · [工具](../tools/governance/AGENTS.md)|先读全局，再看本次负责的局部契约|

状态用语为**已实现**、**已决定待实施**、**待验证**、**历史/停用**。已实现以当前源码与可重现结果为准，运行差异另留记录，不能仅靠文档判定通过。

## 版本复盘

按[版本索引](releases/README.md)定位历次构建。早期[指挥台](engineering/COMMAND.md)、[任务指挥](iterations/MISSIONS.md)、[性能数据](iterations/MISSION_PERFORMANCE.md)、[河谷合并](iterations/VALLEY_MERGE.md)和[原美术版](iterations/TOWNS.md)分别对应各自的代码和验收环境。历史文件中的“当前”指记录写成时。旧资产、日志与本机项目按[归档映射](engineering/WORKSPACE.md#历史资料)查找。
