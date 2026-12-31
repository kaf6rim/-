# 河谷废墟与树木 · 任务指挥版源码合并复核

本次核对 [任务指挥版](MISSION_SOURCES.md) 的本地交接点 `a16b9dc`、[Towns 美术交付](TOWNS.md) 与当前 UnityStrategy 源码。保留已接入的湖岸修正、战况栏及其收起功能。旧 R2 包和 Towns 演示包各自保留。本轮没有启动 Unity 编辑器或生成 Windows 玩家，以下结果覆盖源码、资源和独立模拟。

## 合并边界

|环节|本次核对及处理|
|---|---|
|模型来源|[清单](../art/valley.csv)包含 11 件街区和废墟模型、5 种树 × 3 种树形 × 2 级细节。原 Workshop 的 69 件模型独立保留。源稿、FV02 网格、预制件、独立材质、图集及元数据齐全。|
|资源标识|与独立美术验收树对比，211 份源稿和资产文件有 210 份逐字节相同。差异为 Art/Valley 文件夹元数据。另有编辑器脚本元数据与验收树不同。两项均保留美术正式交付清单中的标识。已检查当前资源无验收副本标识引用。|
|世界与地形|[Landscape](../../UnityStrategy/Assets/Fogvale/World/Environment/Landscape.cs) 保留 Aftermath、[Townships](../../UnityStrategy/Assets/Fogvale/World/Environment/Townships.cs)、Plants 顺序。水面稳定后判定底材。临水树木仍要求根部及邻近八格干燥。真实阻挡由世界登记。|
|视野与显示|[Scenery](../../UnityStrategy/Assets/Fogvale/View/Presentation/Scenery.cs) 继续选择近远树冠和地标，StreetPlan 补充低矮细节。辅助镜头沿用本方可见性，重合区块只提交一次。收起战况栏后释放画面，保留己方受击提示。小窗内部绑定改名为 BindSubject，避免被识别为写入世界的 Set。未放宽边界检查。|
|编辑器|[校验入口](../../UnityStrategy/Assets/Fogvale/Editor/ProjectChecks.cs) 已接入 [ValleyStudio.Check](../../UnityStrategy/Assets/Fogvale/Editor/ValleyStudio.cs)。验证与刷新共用同一批模型和尺寸上限。验证只读取 body、网格、材质、贴图、外廓和碰撞体。缺失或不匹配会报告对应路径。实际编辑器执行待复验。|
|接口与指导文件|对照全部 22 个程序集的直接依赖、领域说明和局部 AGENTS.md。补充地标、画面、编辑器与战况栏的调用边界。由工具重建[依赖图](../architecture/CURRENT.md)，包括 UI 的两份战况脚本及地形对 Cover 的引用。公共签名锁、场景、TrialRules、任务调度和火控相对任务交接点未变。|

## 验收结果

- 两套模型清单分别验证通过。41 件模型的导出原点、外廓、根与子层级、网格与材质引用通过离线复核。原美术的截图、帧率与建模四视图只作历史对照。
- 22 个程序集共 164 份 C# 源码的静态语法和符号诊断无错误。公共接口检查通过 1,674 行，12 个故意改变接口的反例均被拒绝。552 个资源标识通过一致性检查。
- 独立副本执行完整治理回归，25 项通过，含本次加入的 valley 项。39 组地图通过，另有 2 组不支持的配置按预期拒绝。两组水系专项测试均未出现额外漫流。
- [聚落测试](../../tools/unity/strategy/atelier/valleyCheck.cs)覆盖 13 组地形和种子，外加一次平原复现。14 次运行共检查 20,912 个树根样本，含复现样本。树根九格、地基、泵口、坦克主路、工人矿道通过。
- 5 场自动对局中有 4 场产生结果。六方 1024 平原种子 3932389379 达到 2,850 秒时仍未分胜负。脚本执行通过不代表所有对局都能在时限内结束。

两方、512 米、地形高度参数 640 的当前样本如下。泵站按实际岸线选择，不要求每张地图都有泵站。

|地形与种子|聚落中心|新增住宅、商铺与厂棚|泵站|树木|
|---|---:|---:|---:|---:|
|平原 38，复现一致|6|64|1|1475|
|湖区 7|4|34|1|1241|
|湖区 101|5|54|0|1100|
|峡谷 3521958119|2|20|0|738|

原 Towns 交付中湖区 101 有 6 处中心和 1 座泵站。岸线修正后的地块条件已改变，旧截图不能当作当前落位标准。没有为重现旧布局削坡、改水位或修改数值。

## 复核方法

从仓库根目录运行。文档链接检查以 Git 索引为准，新增文件应计入验收副本。本次使用独立索引，未覆盖主工作区的暂存区。完整回归以 .NET 独立测试模拟逻辑，不会生成 Windows 游戏包。

~~~powershell
node tools/unity/strategy/atelier/valleyCatalog.mjs --check
node tools/unity/strategy/atelier/catalog.mjs --check
./tools/parallel/api/verify.ps1 -Test
./tools/governance/verify.ps1 -Full
~~~

原始日志在本机 reports/valley-merge 目录，full.log 为总表，audit-final.log 为来源和接口核对，symbols.log 为静态诊断，api-negative.log 为反例。复验编辑器时执行 Fogvale → Validate saved world。另按[美术验收说明](../art/TOWNS.md)查看远近树冠、遗迹实景、泵站和地基，并对照实时迷雾、战况栏展开及收起。不得用资源刷新命令替代验证。
