# 变更记录

## 2027-01-01 · 山谷战场整合，Alpha

- 统一任务式指挥、开局经济和各方防护阵列。作战席显示升级差额、驻军与轰炸状态。[操作指南](docs/design/MISSIONS.md)
- 合并谷地街路、给水供电、天然平地农田、分阵营烧痕记忆与地表剖面。[聚落规范](docs/art/TOWNS.md)
- 按整张布局复核营地和外矿，结合目标高度、观察高度与真实遮挡计算可见范围，断路后重新规划。[实验和反例](docs/iterations/STRATEGY_TERRAIN.md)
- 工程外观改用工业桁架、架空斜撑和连续净空洞门。装饰随已观察到的破坏更新。[工程模型](docs/art/ENGINEERING.md)
- 统一源码和 Windows 启动入口，历史版本、过程图和旧开发工具转入本机归档。修复历史对战夹具的营地初始化。[合并验收](docs/iterations/INTEGRATION.md) · [目录规范](docs/engineering/WORKSPACE.md)

## 2026-12-31 · Strategy-1.0 Alpha 工程解耦

保留美术基线。分离场景入口、表现、指挥、探针和模拟领域。任务、目标、设施、施工强度和阵营命令显式化。九个独立角色工作树、路径检查、API 快照、分域单测与本地 Windows 验收已接入。版本号、数值和存档格式沿用原版。[验证范围与遗留项](docs/iterations/PARALLEL.md)

## Strategy 美术更新 · 本机验证

17 种单位、10 种设施各三档和 22 件街区资产接入可编辑 Blockbench 工程及 Unity Prefab。统一六方标识，重做破损街区立面、地表与街沿。模拟与 AI 保持原样。制作规范和验收入口见[美术管线](docs/art/README.md)。

## 世界模型与发行治理 · 本地验收

采用现有 Strategy-1.0 Alpha 规则。加入客户端和编辑器程序集约束、引擎引用验证、领域依赖图、世界规则契约、参数表核对及本地发行包工具。四个受限输入独立校验。原场景的脚本类型指向新客户端程序集，引用 GUID 保留。见[本轮记录](docs/iterations/REORGANIZATION.md)。

## Strategy-1.0 Alpha

多阵营独立竞争、矿点扩张、遇袭重建、防空反应、施工填筑、编队及 FVR2。见[实测](docs/iterations/STRATEGY.md)。该阶段独立调过数值，后续治理冻结这套参数。

## Balance-1.2 与历史原型

旧版双阵营数值、人机对战及同数值的 Field 视觉与 FVR1 记录交付分别保留。Three.js 为原型。见[归档边界](docs/releases/README.md)。
