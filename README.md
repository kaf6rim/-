# 雾谷战区

《雾谷战区》是一款单机体素军事 RTS。山谷里各方靠矿石发展，在山脊后隐蔽、过河架桥、穿山开路，也能切断对方的增援。每一方只能依据自己掌握的情报行动。

## 开始游戏

Windows 本机双击 [Start-Fogvale.cmd](Start-Fogvale.cmd)。使用本机整包时，先完整解压 `releases/Fogvale-Win64.zip`，运行包内同名脚本。两处使用同一份启动代码。Git 检出需要先恢复素材并构建。

点己方建筑生产和升级，点空地派兵或施工，点已发现的敌楼下达攻击任务。按 **T** 管理任务。开局 720 矿，旧矿区防护阵列在第三分钟开始衰减，第五分钟失效。趁有保护时侦察外矿和进出路线。[作战席操作](docs/design/MISSIONS.md) · [背景与胜负规则](docs/design/README.md)

## 当前进度

本机 Alpha 已合入任务指挥、防护阵列、聚落与废弃农田、多尺度选址、外矿分配、三维观察和可破坏的工业风工事。五组联赛中两组在时限内没有决出胜负，出生位平衡和长局仍需复测。[本次验收](docs/iterations/INTEGRATION.md) · [地形仿真](docs/iterations/STRATEGY_TERRAIN.md) · [工程模型预览](docs/art/ENGINEERING.md)

## 文件与维护

|要做什么|从这里进入|
|---|---|
|查玩法和数值|[规则](docs/design/README.md) · [生成参数表](docs/design/PARAMETERS.md)|
|理解源码|[Unity 工程](UnityStrategy/) · [世界模型](docs/architecture/WORLD_MODEL.md) · [模块关系](docs/architecture/CURRENT.md)|
|接手或复盘|[资料地图](docs/README.md) · [目录使用规范](docs/engineering/WORKSPACE.md) · [变更记录](CHANGELOG.md)|
|协作开发|[开发约定](AGENTS.md) · [工作树与所有权](docs/engineering/PARALLEL.md) · [恢复和验证](docs/engineering/README.md)|

## 新电脑恢复

需要 Windows x64、Git、PowerShell 7、Python 3.10+ 和具备 Windows Mono 构建支持的 Unity 6000.7.1f1。使用本机有效的 Unity 许可。四项素材因来源核验单独保管，**打开工程前先从获授权的补充包恢复**。仓库没有游戏开源授权或完整公开发行授权。

~~~powershell
python -B tools/governance/local_assets.py restore "本机补充包.zip"
./tools/governance/verify.ps1 -Full
./tools/unity/strategy/build.ps1
~~~

非 Hub 默认安装可设置环境变量 `FOGVALE_EDITOR` 为包含 Unity.exe 的 Editor 目录。详细说明见[恢复、测试和打包](docs/engineering/README.md)与[第三方清单](THIRD_PARTY.md)。无补充包时可读代码与文档，不能完成可玩发行验收。
