# 雾谷战区 · 开发入口

先读[当前验收](docs/iterations/INTEGRATION.md)与[目录使用规范](docs/engineering/WORKSPACE.md)。根目录的 Start-Fogvale.cmd 是唯一启动源，Windows 整包复用同一文件。旧版证据里的启动路径按归档映射查找。

桥梁、坡道和洞门按[工事模型规范](docs/art/ENGINEERING.md)维护。表现层只读取本方观测，坡下保留真实净空。模型变化后复测断桥、失视、洞口和跨区块衔接。选址、矿点或视野改动先看[地形仿真](docs/iterations/STRATEGY_TERRAIN.md)与[生成规则](docs/architecture/STRATEGY_TERRAIN.md)。

废弃农田须整块天然同高，含田埂与接路田口。没有足够平地就跳过。地形或材质改动后检查天然田坎与炮坑剖面，远近景均不得出现草皮侧边。用平原种子 38 复测旧台阶，种子 7 检查空垄、残麦与杂草混生。见[农田验收](docs/iterations/SETTLEMENTS.md)。

战略地图先定镇心与街路，再选公用设施、田块和树根。见[聚落和地被规范](docs/art/TOWNS.md)及[实机记录](docs/iterations/SETTLEMENTS.md)。管线、农田和低草不增加导航障碍。开火后核实各方记忆、原貌对照、切走镜头再返回。全量回归查 valley，Windows 用 `-fvMissionCheck` 配 `-fvMissionSection village`。附正常相机全图、实时局部和同角度 F5 对照，注明预置侦察机。

早期经济与残余防护阵列先查[作战席操作](docs/design/MISSIONS.md)与[模拟契约](docs/architecture/MISSIONS.md)。各方使用相同保护曲线。规则改动后复测 contracts、grid 和 rig。对局原件、玩家行为和本机重放留在本机，勿入库。

此前已合入河谷废墟、林地、湖岸修正和可收起的远方战况栏。历史参见[合并复核与验收边界](docs/iterations/VALLEY_MERGE.md)。下列 Windows 记录对应各自构建，不能代替合并后的实机复测。

任务指挥版的[交付与限制](docs/iterations/MISSIONS.md)和[性能证据](docs/iterations/MISSION_PERFORMANCE.md)对应构建 828f5fb。修改观察或调度需复测失视、同阵营快照和固定种子账本。

城镇和树木从 `docs/art/TOWNS.md` 进入。沿用 `UnityStrategy/ArtSource/Valley` 的可编辑工程，地形层管理建筑占地，画面层只取树形与碎料。先复核水岸、地基、通路和远近树冠，再用正式版检查。原美术演示版验收见 `docs/iterations/TOWNS.md`。构建前只读检查两套模型，禁止用重新生成源稿来掩盖引用错误。

默认玩家操作改为任务式指挥。先看[操作](docs/design/MISSIONS.md)、[模拟契约](docs/architecture/MISSIONS.md)、[验证](docs/engineering/MISSIONS.md)和[追踪表](docs/iterations/MISSION_CHECKS.md)。下文 COMMAND 是改版前对照。保留 UnityStrategy 数值，Balance-1.2 单独回归。无轰炸能力时两个菜单均灰显且点击说明。-fvMissionCheck 跑新窗口，-fvCommandCheck 仅跑旧探针对照。

指挥与地表任务先看 `docs/research/COMMAND.md`、`docs/art/COMMAND.md` 和 `docs/engineering/COMMAND.md`。先核实原操作，做对照、反例与独立原型复核，再推广。用实心军事面板和像素图标，保留右键捷径、选区和工程参数。不得让表现写回模拟、绕过战争迷雾或赋予道路速度加成。复测真窗口与 -fvCommandCheck，区分自动化与真人。F5 图另配实时视野图。

先读 [README](README.md) 和[任务路由](docs/README.md)。开发前查[独立领域与局部指南](docs/architecture/domains/README.md)、[工作树操作](docs/engineering/PARALLEL.md)及[最近验收](docs/iterations/PARALLEL.md)。不要全量检索历史或构建目录。

- 当前源码在 `UnityStrategy/`，场景是 `Assets/Scenes/World.unity`。遵循[世界优先决策](docs/decisions/README.md)。模拟拥有事实。玩家和 AI 根据本方观察提交命令，结果由模拟产生。只在明确要求时改玩法和数值。
- 美术任务先看[Blockbench 生产与验收](docs/art/README.md)。保留已验收的源稿、关节、Prefab 和 URP 资产。
- 空间、工程、资源、战争迷雾或战斗先看[世界模型](docs/architecture/WORLD_MODEL.md)和[模块边界](docs/architecture/DOMAINS.md)。保留单位间不阻挡、道路无直接加速、涉水减速、真实到岗与受击中断规则。对局参数由 [TrialRules](UnityStrategy/Assets/Fogvale/World/Rules/TrialRules.cs) 和实际对象能力共同定义。
- 先确定状态归属、冻结接口，再分配独立工作树。每个角色只写[授权范围](tools/parallel/owners.json)，同一脚本或资产只交一人。签名、程序集、共享配置与场景由集成负责人统一改。保留 .meta 与 GUID。新增规则先验证是否能复用空间、能力与同一套结算。新生成表和依赖图由工具维护。
- 每树先跑 [domain](tools/parallel/domain.ps1)、[scope](tools/parallel/scope.py) 和 [API](tools/parallel/api/verify.ps1)。逐个合并后运行 [完整验证](tools/governance/verify.ps1) 加 -Full。测试和构建写到未使用的目录。失败要保留证据，先定位原因。对比固定种子结果时不能把脚本当真人。更新生效规范、受影响索引和迭代证据即可。
- 旧项目、过程图和历史脚本在本机 `local-archive/history/20270101/` 下按原路径归档。补充包保留在 `local-archive/`。仅按明确任务访问。默认排除归档、独立工作树、依赖、构建和缓存。旧资料不裁决当前行为。
- 不提交凭据、原始日志、本机路径与隔离资产。分发条件见 [THIRD_PARTY](THIRD_PARTY.md)。未收到明确指示，不设置远程、不推送、不发布、不选择许可证。
