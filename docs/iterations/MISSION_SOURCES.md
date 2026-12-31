# 任务式指挥 · 源码、资源与工作分配

代码以 UnityStrategy/Assets/Fogvale 为根。冻结起点 7d9a11f 包含上轮尚未提交的指挥台和本轮接口。d48f10d 集成任务与窗口，828f5fb 在同一观察刷新中复用地形高度并保留原始收支编号校验。以该版本编译 R2。主目录同时有独立美术工作，交付分支 local/mission-final 隔离了那些未纳入本次任务的变化。

|分工|代码所有权|检查或独立交付|
|---|---|---|
|A、B、G，local/mission-ui|View/UI 的上下文、输入、任务册、路线、HUD 与工程面板|docs/research/MISSION_UI.md、MISSION_PROTOTYPE.html 和 route-matrix.csv。实测重叠楼宇曾误选，改按可见标签绘制顺序与投影中心轴判定，#018 复测正确|
|C，local/mission-core-agent|World/MissionDirector、MissionDeployment、MissionAssault、MissionWorks、Testing/MissionScenarios|docs/research/MISSION_CORE.md。检查占用、巡逻、射界、失视、部分可达、出营和工程释放|
|D、F，local/mission-fire-agent|World/Combat/FireControl、MissionBombing、Testing/FireScenarios、tools/parallel/tests/mission-fire|docs/research/MISSION_FIRE.md 与 fire-r2 原始实验，主副武器和取消对照|
|H，跨组独立反审|原型和实现互审，按九个反例质疑|docs/research/MISSION_REVIEW.md。复核脚本、实机画面、事件流和提交前置条件|
|E、I、公共接口和集成，local/mission-final|世界步进、工程、公共数据、观察、录制检查、窗口与回归|先检查实际代码差异，按所有权集成。旧版暂停移兵缺线、退出层级、重叠误选、压力尖峰均保留对照|

## 公共接口和生成资产

- World/Core/Structure.cs 的道路类型，Entities/Unit.cs 的任务归属和区域投弹状态，Entities/Post.cs 的撤销标记，Rules/TrialRules.cs 的 BombWeapon，Logistics.cs 的弹药管理，Construction/Foundations.cs 与 Workforce.cs 的授权检查均在起点冻结阶段接入。
- 新画面采用运行时绘制。点阵图标、时钟、实心面板与路径见 View/UI/HudCanvas.cs、MissionDesk.cs、SquadOrders.cs，按键音效由 View/FogvaleGame.cs 生成。复用原有场景、模型、材质和字体来源。没有增加兵种、建筑、经济表或更换美术原稿。
- 正式构建引用的现行资产在 UnityStrategy/Assets/Scenes/World.unity、UnityStrategy/Assets/Fogvale、UnityStrategy/Assets/StreamingAssets，分发包内 manifest.json 逐文件列出散列。主目录的 docs/PROGRESS.md、docs/MODULE_INDEX.md 是原有本机资料，单独追加索引。根 AGENTS.md 和相关领域指南同步维护。

## 冻结后文件列表

以下按相对路径列出 7d9a11f 至 828f5fb 的变化，包含 Unity 元数据和验证工具。后续验收表及报告不改变构建代码。

```text
AGENTS.md
README.md
UnityStrategy/Assets/Fogvale/Testing/AGENTS.md
UnityStrategy/Assets/Fogvale/Testing/CommandProbe.cs
UnityStrategy/Assets/Fogvale/Testing/FireScenarios.cs
UnityStrategy/Assets/Fogvale/Testing/FireScenarios.cs.meta
UnityStrategy/Assets/Fogvale/Testing/MissionProbe.cs
UnityStrategy/Assets/Fogvale/Testing/MissionProbe.cs.meta
UnityStrategy/Assets/Fogvale/Testing/MissionScenarios.cs
UnityStrategy/Assets/Fogvale/Testing/MissionScenarios.cs.meta
UnityStrategy/Assets/Fogvale/Testing/WorksScenarios.cs
UnityStrategy/Assets/Fogvale/Testing/WorksScenarios.cs.meta
UnityStrategy/Assets/Fogvale/View/FogvaleGame.cs
UnityStrategy/Assets/Fogvale/View/UI/AGENTS.md
UnityStrategy/Assets/Fogvale/View/UI/FieldHud.cs
UnityStrategy/Assets/Fogvale/View/UI/HudCanvas.cs
UnityStrategy/Assets/Fogvale/View/UI/MatchSession.cs
UnityStrategy/Assets/Fogvale/View/UI/MissionDesk.cs
UnityStrategy/Assets/Fogvale/View/UI/MissionDesk.cs.meta
UnityStrategy/Assets/Fogvale/View/UI/MissionOrders.cs
UnityStrategy/Assets/Fogvale/View/UI/MissionOrders.cs.meta
UnityStrategy/Assets/Fogvale/View/UI/MissionPanels.cs
UnityStrategy/Assets/Fogvale/View/UI/MissionPanels.cs.meta
UnityStrategy/Assets/Fogvale/View/UI/ProjectControls.cs
UnityStrategy/Assets/Fogvale/View/UI/RulesDesk.cs
UnityStrategy/Assets/Fogvale/View/UI/SquadOrders.cs
UnityStrategy/Assets/Fogvale/View/UI/Strategy.cs
UnityStrategy/Assets/Fogvale/View/UI/TacticalMap.cs
UnityStrategy/Assets/Fogvale/World/AGENTS.md
UnityStrategy/Assets/Fogvale/World/Combat/AGENTS.md
UnityStrategy/Assets/Fogvale/World/Combat/FireControl.cs
UnityStrategy/Assets/Fogvale/World/Construction/AGENTS.md
UnityStrategy/Assets/Fogvale/World/Construction/Construction.cs
UnityStrategy/Assets/Fogvale/World/Construction/Engineering.cs
UnityStrategy/Assets/Fogvale/World/Engagement.cs
UnityStrategy/Assets/Fogvale/World/MissionAssault.cs
UnityStrategy/Assets/Fogvale/World/MissionAssault.cs.meta
UnityStrategy/Assets/Fogvale/World/MissionBombing.cs
UnityStrategy/Assets/Fogvale/World/MissionBombing.cs.meta
UnityStrategy/Assets/Fogvale/World/MissionDeployment.cs
UnityStrategy/Assets/Fogvale/World/MissionDeployment.cs.meta
UnityStrategy/Assets/Fogvale/World/MissionDirector.cs
UnityStrategy/Assets/Fogvale/World/MissionDirector.cs.meta
UnityStrategy/Assets/Fogvale/World/MissionTypes.cs
UnityStrategy/Assets/Fogvale/World/MissionWorks.cs
UnityStrategy/Assets/Fogvale/World/MissionWorks.cs.meta
UnityStrategy/Assets/Fogvale/World/Perception/AGENTS.md
UnityStrategy/Assets/Fogvale/World/Perception/Recon.cs
docs/README.md
docs/architecture/CURRENT.md
docs/architecture/MISSIONS.md
docs/architecture/domains/README.md
docs/design/MISSIONS.md
docs/design/README.md
docs/engineering/MISSIONS.md
docs/engineering/README.md
docs/iterations/MISSION_CHECKS.md
docs/research/MISSION_CORE.md
docs/research/MISSION_FIRE.md
docs/research/MISSION_PROTOTYPE.html
docs/research/MISSION_REVIEW.md
docs/research/MISSION_UI.md
tools/governance/layers.json
tools/governance/mission_ledger.py
tools/parallel/api/public.lock
tools/parallel/owners.json
tools/parallel/tests/construction/ConstructionChecks.cs
tools/parallel/tests/mission-fire/EngageStudy.cs
tools/parallel/tests/mission-fire/StudyArena.cs
tools/parallel/tests/mission-fire/engage.py
tools/unity/strategy/fvr2.py
```
