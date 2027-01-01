# 雾谷战区 · 目录使用规范

从仓库根目录运行命令。当前游戏只有一个 Unity 工程。运行内容由源码构建，验收证据和历史版本在本机分开存放。

## 从入口找到文件

```text
Start-Fogvale.cmd
  ├─ 源码工作区  → UnityStrategy/Builds/Strategy/FogvaleStrategy.exe
  └─ 完整解压包  → 同目录 FogvaleStrategy.exe

UnityStrategy/ArtSource → 美术制作与复核
UnityStrategy/Assets    → World.unity → 模拟、指挥、表现、测试
tools/                  → 导表、接口核验、回归、构建与打包
docs/                   → 现行规则、技术边界、验收结论
reports/                → 当次测试的本机输出
releases/               → 当前本机 Windows 整包
local-archive/          → 授权补充包与完成归档的旧资料
```

启动器附加 `--check` 只检查运行文件，不启动游戏。提示缺文件时，先确认是否完整解压。在源码工作区按[恢复指南](README.md)构建。游戏启动参数原样传给播放器，脚本不搜索历史版本。

|目录|放什么|维护方式|
|---|---|---|
|[UnityStrategy](../../UnityStrategy/)|唯一活动场景 [World.unity](../../UnityStrategy/Assets/Scenes/World.unity)、规则、画面、模型与工程配置|保留 .meta 和 GUID。World 持有事实，玩家和 AI 依本方情报发令，View 只显示结果。Library、Logs、Builds 为本机输出|
|[ArtSource](../../UnityStrategy/ArtSource/)|Blockbench 楼体、车辆和植被，Blender 工事复核场景|可编辑工程在 Assets 外。工事的运行参数来自[表现代码](../../UnityStrategy/Assets/Fogvale/View/Presentation/IndustrialWorks.cs)。图集、网格和导入配置变动需回归|
|[docs](../README.md)|design 写玩家规则，architecture 写实现归属，art 写制作要求，research 写依据，engineering 写运行方法，iterations 写带版本的证据，releases 写渠道和历史|首页只指路。规则只维护一份。变更同步 [CHANGELOG](../../CHANGELOG.md)，失败样本随结论保留。图和数值表由工具生成|
|[tools](../../tools/)|governance 负责完整检查与打包，parallel 负责领域权限与 API，unity/strategy 负责实测、地形研究和美术工具|能重现回归的用例与种子保留。临时导出器与截图脚本放在当次 reports 目录|
|reports、releases|本机原始证据和可运行整包|每轮新建目录。禁止将玩家数据、回放、日志、私有资产或播放器入库。ZIP 与 exe 不上传 GitHub|
|local-archive|根部的 Strategy-1.0-required.zip 用于恢复四项本机输入，history 存历史快照|恢复脚本核对清单，不能把补充包移入旧版目录。归档不参与现行启动和打包|

## 一轮修改如何收尾

1. **定范围。** 先看[当前验收](../iterations/INTEGRATION.md)、[领域约定](../architecture/domains/README.md)与[并行流程](PARALLEL.md)。记录目标提交和改动路径。同一文件只交给一人。若其他工作树已有变动，先比对基线与差分，由集成负责人逐项合并。不要直接替换整棵目录。
2. **保留来源。** 取清晰的功能名，避免同一路径下出现多份“最终版”。测试放 `reports/<功能>/<日期或批次>/`。记录种子、地图、阵营、版本和测量模式。正式图选能说明问题的代表视图，连续截图和试验稿保留在本机。
3. **验证。** 各树运行 domain、scope 和 API 检查。集成后复核生成表、依赖图与索引中的文档链接。运行 `./tools/governance/verify.ps1 -Full`。按改动追加[窗口验收](MISSIONS.md)、[工事几何](../art/ENGINEERING.md)或[地形实验](../iterations/STRATEGY_TERRAIN.md)。失败保留输出，修复后换新目录。
4. **提交与交付。** 检查暂存差异和 `python -B tools/governance/review.py`。按授权提交和同步源码。按[恢复、构建和复测](README.md)在独立检出生成 Windows 包。核对清单提交与哈希，完整解压后复测启动入口和录像。包名沿用 `Fogvale-Win64.zip`，旧包先归档。打包工具直接读取根启动脚本，无需维护第二份命令行。
5. **归档。** 等构建和所有写入者退出。列出路径、跟踪状态和归档目标，确认无路径跳转或同名覆盖。独立工作树只用 Git 管理，保留未提交工作。先留源稿、异常样本、日志和版本记录。重复解压件逐文件核对 SHA-256 后再移除。清理可再生缓存、一次性脚本和重复预览，最后从根入口复测。没有来源或不能重建的文件优先留档。

## 历史资料

本机本轮归档根为 `local-archive/history/20270101/`。旧文档中的相对路径在此前缀下查找。后续使用新的日期或批次目录，保持组内相对关系，不覆盖上一轮。

|原路径|归档内容与用法|
|---|---|
|Unity/、code/、tools/unity/|Balance-1.2、Three.js 原型及对应历史工具。原型依赖由锁文件恢复。Balance 数值对照可在当前根目录运行 `./tools/unity/strategy/duels.ps1 -Profile both -Output reports/comparison/run01`。其他位置可传 -LegacyProject 指定旧 Unity 工程。只有当前源码时使用 -Profile strategy|
|UnityStrategy/Builds/、releases/、旧 .cmd|独立打样构建与历史 ZIP。旧启动器仅作路径记录。独立版本需解压对应包并使用包内入口|
|docs/、AGENT_GUIDE.md、instruction/、images/|早期指南、指令、过程与对照图。按当时的文件名追溯|
|reports/|原始对局、调查和复盘。地形数据见 terrain-lab/metrics，配对实战见 terrain-lab/matches，农田见 fallow，聚落见 settlements。不得把旧构建的帧率标为当前版|

已归档的旧路径可能只保留复盘素材。若要还原早期工程，应在独立副本中准备其原始依赖。不得把旧配置覆盖到当前工程。
