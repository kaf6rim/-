# 雾谷战区 · 开发入口

先读 [README](README.md) 和[任务路由](docs/README.md)。按任务只加载对应领域与最近迭代记录。不要全量检索历史或构建目录。

- 当前源码在 `UnityStrategy/`，场景是 `Assets/Scenes/World.unity`。遵循[世界优先决策](docs/decisions/README.md)。模拟拥有事实。玩家和 AI 根据本方观察提交命令，结果由模拟产生。只在明确要求时改玩法和数值。
- 美术任务先读[美术入口](docs/art/README.md)及 `docs/art/WORKSHOP.md`。沿用 Blockbench 5.2.4 的可编辑源稿和既有关节。默认重新打开源稿导出，只有明确要从脚本重建时才用 `-Rebuild`。逐项核对现实参考、轮廓、承重与功能部件、像素材质、阵营标识、四面和 Windows 实际远近景。保留四视图、导出模型、Prefab、六方对照和两张地图的证据。禁止用运行时基础方块或换色复制代替正式建模。不要改变占地、视野、数值或 AI。
- 空间、工程、资源、战争迷雾或战斗先看[世界模型](docs/architecture/WORLD_MODEL.md)和[模块边界](docs/architecture/DOMAINS.md)。保留单位间不阻挡、道路无直接加速、涉水减速、真实到岗与受击中断规则。对局参数由 [TrialRules](UnityStrategy/Assets/Fogvale/World/Rules/TrialRules.cs) 和实际对象能力共同定义。
- 先记录受影响行为与风险，同一资产、场景、脚本只由一个人修改。保留 .meta 与 GUID。新增规则先验证是否能复用空间、能力与同一套结算。新生成表和依赖图由工具维护。
- 运行 [验证入口](tools/governance/verify.ps1)。测试和构建写到未使用的目录。失败要保留证据，先定位原因。对比固定种子结果时不能把脚本当真人。更新生效规范、受影响索引和迭代证据即可。
- 本机保留 `Unity/` Balance-1.2、`code/` Three.js、`reports/` 证据、历史根目录启动器和旧版资料。只按明确任务访问。默认排除 `docs/archive/`、`instruction/`、`images/`、依赖与缓存。原本机指南在 `reports/governance/AGENTS-before.md`。旧资料不裁决当前行为。
- 不提交凭据、原始日志、本机路径与隔离资产。分发条件见 [THIRD_PARTY](THIRD_PARTY.md)。未收到明确指示，不设置远程、不推送、不发布、不选择许可证。
