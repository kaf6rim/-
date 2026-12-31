# 雾谷战区

**当前源码**　任务指挥、河谷废墟与树形、湖岸修正、远方战况栏已合入同一工程。[合并复核与复测方法](docs/iterations/VALLEY_MERGE.md)列出源码与本机历史 Windows 包的区别。

**任务式指挥版**　完整解压本机包 releases/Fogvale-Missions-R2-Win64.zip，运行 Start-Fogvale.cmd。点击己方建筑管理、空地派兵或修建、敌楼进攻，按 T 管理任务。[上手操作](docs/design/MISSIONS.md) · [任务接口](docs/architecture/MISSIONS.md) · [复测](docs/engineering/MISSIONS.md) · [验收表](docs/iterations/MISSION_CHECKS.md)。下文的指挥台版、各自启动器和旧按键仅用于历史对照。

单机体素军事 RTS。玩家与独立的 AI 阵营在同一张动态地图上侦察、争矿、施工、攻防。桥面受损会改变实际支撑，前线部队与后续增援都受影响。

**当前可玩构建为 Strategy-1.0 Alpha，仅限本地评测**。Balance-1.2 与 Three.js 原型独立保留。25–30 分钟的目标尚未稳定达到。[已知限制](docs/iterations/STRATEGY.md) · [版本清单](docs/releases/README.md) · [变更记录](CHANGELOG.md)

## 指挥台版

本机新包位于 `releases/Fogvale-Command-Win64`，使用包内 `Start-Fogvale.cmd`。保留原 Strategy 启动器。选兵后右击可见敌军，或点集火后左击目标。P 施工，B 基地，点战术图标题展开。按键、持续告警、地表与实机验证见 `docs/iterations/COMMAND.md`。

## 启动

已拿到完整 Windows 包时，先解压整个目录，双击 `Start-Fogvale.cmd`。源码工作区已构建时，双击[启动雾谷多方争夺](启动雾谷多方争夺.cmd)。设置齿轮可以调整俯角、水平朝向、首个对手策略和下局 AI 数量。左键框选，右键下令，空格暂停，P 施工。[指挥和规则](docs/design/README.md)

## 新电脑恢复

需要 Windows x64、Git、PowerShell 7、Python 3.10+ 和具备 Windows Mono 构建支持的 Unity 6000.7.1f1。使用本机有效的 Unity 许可。四项素材因来源核验单独保管，**打开工程前先从获授权的补充包恢复**。仓库没有游戏开源授权或完整公开发行授权。

~~~powershell
python -B tools/governance/local_assets.py restore "本机补充包.zip"
./tools/governance/verify.ps1
./tools/unity/strategy/build.ps1
~~~

非 Hub 默认安装可设置环境变量 `FOGVALE_EDITOR` 为包含 Unity.exe 的 Editor 目录。详细说明见[恢复、测试和打包](docs/engineering/README.md)与[第三方清单](THIRD_PARTY.md)。无补充包时可读代码与文档，不能完成可玩发行验收。

## 工程入口

[多 Agent 工作树与单测](docs/engineering/PARALLEL.md) · [领域契约与权限](docs/architecture/domains/README.md) · [本轮交付与已知边界](docs/iterations/PARALLEL.md)

本地集成分支为 `local/parallel-integration`。最近独立验证的 Windows 包在 `releases/Fogvale-Parallel-fe8c8f1-Win64/`。启动该目录内的 `Start-Fogvale.cmd`。其他历史启动器保留原目标。

[文档地图](docs/README.md) · [世界模型](docs/architecture/WORLD_MODEL.md) · [程序集与归属](docs/architecture/DOMAINS.md) · [当前依赖图](docs/architecture/CURRENT.md) · [工作包与验收](docs/iterations/REORGANIZATION.md) · [协作入口](AGENTS.md)

只提交经过筛选的源码、资产、工具与文档。构建、原始对局和旧工程保留在本机，不会随该仓库传输。
