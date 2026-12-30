# 多 Agent 开发与独立验收

目标是让一个开发者能在自己的检出里改动、编译和测试一个领域。实际对局仍在一个模拟线程结算。[权限源表](../../tools/parallel/owners.json) · [各层文档](../architecture/domains/README.md) · [并行实测](../iterations/PARALLEL_EVIDENCE.md) · [环境恢复、打包与实机](README.md)

## 角色和写入范围

源码根指 `UnityStrategy/Assets/Fogvale`。每个角色在 `.parallel/<角色>` 使用 `local/<角色>-agent`。默认允许在表中负责目录新增实现、相应 .meta 和 `tools/parallel/tests/<角色>/` 下的测试。接口文件与保护清单优先于目录许可。依赖按[编译图](../architecture/CURRENT.md)逐程序集核对，已批准的签名可调用。**只有集成负责人可修改公共接口**。未分配的文件也归集成负责人。

|角色|可写范围和主要依赖|独立验证|
|---|---|---|
|terrain|World 下 Terrain、Generation、Environment，使用 Contracts、Navigation 与施工输入|生成复现、营地、地形事件。改环境还要单编 Environment 和跑 contracts|
|navigation|World 下 Navigation、Movement，使用地形、能力和实体|断桥、绕行、接触碾压、水深与飞行|
|combat|World/Combat 的结算实现，使用 ICombatField、IWorkInterrupt 和实体|护盾、爆炸、受击顺序、延迟 AP|
|construction|World/Construction 的实现，使用工人、账本、运动与地形|预览无写入、报价失效、任务区分|
|economy|World/Economy，使用规则、事件和实体|收支、仓容、排队、应急训练|
|ai|World/AI 和 tools/parallel/ai/Isolation.cs，经 FactionOrders 与 FactionView|三方视野、玩家选择不变、实际发令|
|presentation|View/Presentation 和 World/Meshing，读取观察及空间|本树 Unity 场景检查、网格与版本|
|ui|View/UI 非保护文件与清单指定的 Testing 探针，使用指令和渲染组件|本树 Unity 编译与场景检查，交互变更另验实机|
|tools|治理脚本、策略测试与构建脚本、图和指定检查器，保护项除外|分层与路径检查器自测|
|integration|根工作树中的共享类型、规则、事件、实体、装配、记录、场景、资源、包、程序集及保护文件|判定受影响模块，过全套回归，独立构建|

同一路径只交一个人。场景、Prefab、asmdef、asmref、公共配置、生成表、API 锁及其元数据由集成负责人排队处理。不要在不同工作树分别编辑同一资源。UI 与指挥当前共属 ui，地形和环境共属 terrain，需要拆细时先重新划清文件归属。不能把 worktree 当作访问控制或对同一逻辑任意并改的保证。

## 实际操作顺序

**1　集成负责人先冻结。** 记录规则、状态所有权、测试和 API 快照，提交到 `local/parallel-integration`。从其他检出恢复时，先检出该本地分支。按[恢复指南](README.md)准备环境与授权补充包。脚本使用根目录 `local-archive/Strategy-1.0-required.zip`，不得入库。

~~~powershell
git status --short --branch
git rev-parse HEAD
./tools/parallel/worktrees.ps1 -Base HEAD
git worktree list
~~~

[脚本](../../tools/parallel/worktrees.ps1)首次建树、还原四个离线输入并分开 UnityStrategy/Library、Temp、Builds 和 reports。已有树不会默认切换。只需部分角色时可传 `-Domains terrain,navigation`。各自启动本树 UnityStrategy。禁止用链接共享缓存。每个工作树的 Unity 编辑器与批处理互斥。不要运行另一个人的工作树或向对方目录输出。

**2　开发者独立交付。** 在本树开始任务前保存共同的冻结提交。下面以 combat 为例。使用本机 FOGVALE_EDITOR 环境变量，或传 `-Editor` 指定 Editor 目录。命令须逐条成功。

~~~powershell
Set-Location .parallel/combat
$base = git rev-parse HEAD
./tools/parallel/domain.ps1 -Domain combat
./tools/parallel/smoke.ps1 -Case contracts
python -B tools/parallel/scope.py --base $base
./tools/parallel/api/verify.ps1
git diff --check
~~~

[领域入口](../../tools/parallel/domain.ps1)在角色分支先查当前差异和 API，再按模块及前置依赖编译。七个独立测试仅引用程序集公开接口。部分全局旧夹具另授予测试友元权限。UI 与渲染使用本树编辑器，工具角色执行检查器单测。测试结果在本树 `reports/parallel` 或 `reports/checks`。要单编任一无引擎模块，例如环境，使用新目录。

~~~powershell
python -B tools/governance/compile.py --editor $env:FOGVALE_EDITOR --module Environment --output "reports/parallel/environment-$([guid]::NewGuid())"
~~~

每次提交后再跑 `scope.py --base $base`。它按基线权限检查已提交差异、暂存、未暂存与未忽略新增项，验证 .meta、移动和 GUID。不要只在合并后执行默认比较，合并基点届时可能已经前移。忽略产物、文件系统越权、同签名语义变化另需复核。交付基点、提交、测试输出和失败记录，不把原始日志纳入历史。

**3　公共变化先协调。** 角色树发现签名变化就暂停依赖该接口的合入，交给集成负责人。Roslyn [接口检查](../../tools/parallel/api/verify.ps1)报告发生变化的程序集及下游引用者。`-Test` 在临时夹具中验证故障检测。它覆盖默认、UNITY_EDITOR 和 BALANCE 的独立分支，未覆盖全部宏组合和内部友元。负责人核实输入、返回、错误和时序，调整受影响调用及契约测试，才可用 `-Write` 刷新锁、执行 `./tools/governance/graph.ps1` 更新图。发布新冻结提交后各树同步，不让消费者各自改同一接口。

**4　合并与退回。** 集成者确认各交付路径互斥、测试通过和工作树干净，逐个 `git merge --no-ff local/combat-agent`。冲突先停，按责任退回对应作者。集成后执行 `./tools/governance/verify.ps1 -Full`，从全新目录独立恢复、编译、运行、解析和打包。验收后根目录执行 `./tools/parallel/worktrees.ps1 -Advance`，仅快进干净工作树。遇到分叉保留原分支，禁止 reset 或强推。回滚优先从上一个通过点另检出验证，需撤销时由负责人对对应提交或合并做新的反向提交，复测后再快进。

## 固定种子差异检查

[输出比对器](../../tools/governance/regression.py)与[基线摘要](../../tools/governance/regression.json)可在不复制旧日志的情况下使用。运行 `python -B tools/governance/regression.py 本次完整检查目录 --match 本次已解析对局目录`。对局参数沿用 seed 38、平原 512、两个对手、Engineering、默认脚本蓝方。无实机时省略 --match，只验 16 项。缺文件、字段或内容不同必须查因。只忽略联赛 result.csv 的 wall 列，其他文件逐字节计算 SHA-256。参考来源与局限见[重整验收](../iterations/PARALLEL.md)。审查通过前不得用新结果替换参考。
