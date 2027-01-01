# 恢复、验证和本地发行

目录、归档和交付分工见[工作区规范](WORKSPACE.md)。当前任务式指挥的真窗口、三方回归和 Windows 交付按[复测说明](MISSIONS.md)。

分域开发先看[工作树与测试](PARALLEL.md)。本机保留原远端，以下仅在独立副本移除本地克隆来源。

新工作区需要 Git、Python 3.10+、PowerShell 7、Unity 6000.7.1f1（d6f3d73be958）以及 Windows x64 Mono 支持。图工具使用该 Unity 自带 .NET SDK 与 Roslyn。Unity 包版本由 [manifest](../../UnityStrategy/Packages/manifest.json) 和 [lock](../../UnityStrategy/Packages/packages-lock.json) 确定，首次恢复需要可访问的 Unity 包源或已有包缓存。不要提交缓存或许可凭据。

## 输入与画面验收

[旧版指挥台](COMMAND.md)记录信息架构、操作图、窗口输入试验、地形图册及指标口径。合并版结果见[本轮验收](../iterations/INTEGRATION.md)。

## 从本地提交检出

以下在原项目根目录执行。使用未占用的新目录，导出到本地独立路径。restore 使用可核对的输入，不依赖用户的旧工程。以 Hub 默认安装或环境变量 FOGVALE_EDITOR 指向 Editor 目录为前提。显卡计数器是可选项，只有安装 nvidia-smi 时才加 -GPU。

~~~powershell
git clone --no-local . reports/recheck
Set-Location reports/recheck
git remote remove origin
python -B tools/governance/local_assets.py restore ../../local-archive/Strategy-1.0-required.zip
./tools/governance/verify.ps1 -Full
./tools/unity/strategy/build.ps1
./tools/unity/strategy/player.ps1 -Output reports/game -Seed 38 -Land plains -Opponents 2 -Limit 2500 -Window
./tools/unity/strategy/audit.ps1 reports/game
python -B tools/governance/package.py --root . --output ../../releases/Fogvale-Win64.zip
~~~

上方移除的是**新验证副本**自动产生的本地来源。原仓库无需远端。如已有同名整包，先按归档规范保存，或选用新输出名。每一步应成功后再继续。缺外置材料见[恢复说明](../art/README.md)。构建脚本拒绝覆盖已有播放器。窗口运行使用正式模拟和自动蓝方，默认按批次执行，加 `-Realtime` 才是 1 倍速。会在指定目录写入玩家日志、截图、帧和 FVR2。无窗口时使用离屏 URP，相同画面负载不能直接假定。出现错误保留日志和输出，另取目录重试。

## 维护入口

|工具|输入及验收|
|---|---|
|[verify.ps1](../../tools/governance/verify.ps1)|检查恢复、GUID、程序集、链接、记录、依赖、参数、工事、危机、地图、兵种。每组独立进程。-Full 加地图扫描、七个领域公开接口套件、行军与五组联赛，耗时及胜负仅记录，不能将进程完成当成节奏达标|
|[check.py](../../tools/governance/check.py)|检查资产和目录的元数据、重复标识、场景脚本、程序集边界、部分直接写入、新文件 IO、包本地引用。--docs 用 Git 索引验证文档相对路径。词法规则不等于完整的访问控制|
|[graph.ps1](../../tools/governance/graph.ps1) · [tables.ps1](../../tools/unity/strategy/tables.ps1)|正常执行分别重建语义依赖图和数值表，-Check 只检查差异。新增边先说明原因，再审阅生成差异|
|[ProjectChecks](../../UnityStrategy/Assets/Fogvale/Editor/ProjectChecks.cs)|构建前在 Editor 真正打开场景，校验单一游戏组件、序列化字段、缺脚本和材质着色器。异常阻断构建|
|[review.py](../../tools/governance/review.py)|检查 Git 索引和可达历史，报告写入 reports/governance。人工复核第三方授权和联系方式，不能用无命中替代安全保证|
|[打包工具](../../tools/governance/package.py)|以干净检出、同一提交构建和未占用的包名为前提。输出完整 Windows 文件、启动器、清单和摘要。只供本地验收|

性能比较保持相同地图、策略、画质、渲染方式与记录开关，分开报告整帧、逻辑和进程内存。显卡采样为设备总量。并发测试不能推导单进程 GPU 负载。软件不应依赖场景或渲染帧改变 0.05 秒模拟步长。

程序集引用规则参考 [Unity 6 手册](https://docs.unity3d.com/6000.0/Documentation/Manual/assembly-definitions-intro.html)。本工程以指定版本实际编译及[契约测试](CONTRACTS.md)为准。[对局记录](RECORDS.md)
