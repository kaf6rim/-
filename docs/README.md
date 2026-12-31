# 资料地图

[当前源码合并复核](iterations/VALLEY_MERGE.md) · [废墟和树木制作](art/TOWNS.md) · [Valley 资产清单](art/valley.csv) · [原美术演示版验收](iterations/TOWNS.md)

[交接与已知问题](iterations/MISSIONS.md) · [性能报告](iterations/MISSION_PERFORMANCE.md) · [源码和工作分配](iterations/MISSION_SOURCES.md)

现行入口为[作战席操作](design/MISSIONS.md)、[军事任务系统](architecture/MISSIONS.md)、[复测方法](engineering/MISSIONS.md)、[逐项验收](iterations/MISSION_CHECKS.md)和[自动接敌实验](research/MISSION_FIRE.md)。下文 COMMAND 记录前一版。

指挥台与地表从 `research/COMMAND.md` 进入。视觉规则、操作图与实测分别见 `art/COMMAND.md`、`engineering/COMMAND.md`、`iterations/COMMAND.md`。

从问题进入。表中每行是一个事实的维护位置。更新实现时同步对应说明，复测追加证据。历史意见、目标与当前可验证的行为分开维护。

|问题|权威入口|状态和维护责任|
|---|---|---|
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

## 本机历史索引

原始资料沿用原路径，避免破坏旧链接。旧项目指南、历史过程、原版架构、专项验收不作为当前规范，不随新检出复制。下列路径均相对本机工作区。

|组|旧资料|
|---|---|
|协作与里程碑|`AGENT_GUIDE.md`、`docs/PROGRESS.md`、`docs/MODULE_INDEX.md`、`docs/UNITY_MIGRATION.md`|
|设计与旧数值|`docs/GAME_DESIGN.md`、`docs/BALANCE.md`、`docs/RULES_TEST.md`|
|工程和美术|`docs/ART_ASSETS.md`、`docs/CAMPS.md`、`docs/GARRISON.md`、`docs/RTS_HANDOFF.md`|
|历史原型与审计|`docs/ARCHITECTURE.md`、`docs/AUDIT_REPORT.md`|
|原始上下文及归档|`docs/archive/`、`instruction/`、`reports/`。仅按明确的追溯需求读取，不迁入现行设计层|
