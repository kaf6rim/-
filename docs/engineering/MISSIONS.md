# 作战席复测与交付

按[交互说明](../design/MISSIONS.md)操作。通常启动只需完整解压本机 Win64 包并运行 Start-Fogvale.cmd。工程保持 UnityStrategy 当前规则，Balance-1.2 另作性能对照。旧的直接选兵入口只为原探针兼容保留。

## 脚本窗口

每次使用未占用的目录。运行包内 FogvaleStrategy.exe，追加以下参数。替换 OUTPUT 为可写的新目录，SECTION 为下表之一。固定 38 号种子以便复核。

```text
-force-d3d11 -screen-fullscreen 0 -screen-width 1440 -screen-height 900 -fvQuality standard -seed 38 -landscape plains -size 512 -fvMissionCheck "OUTPUT" -fvMissionSection SECTION -fvAI manual -fvOpponents 1 -fvRecords "OUTPUT" -logFile "OUTPUT/player.log"
```

|分组|前置条件和判据|
|---|---|
|grid|固定 38 号种子。检查开局队色波纹、点击详情、驻军页、暂停倒计时、换席、180 秒稳压、240 秒衰减、300 秒熔断和失效后重新点选总部。复查 07b-relays 与 09-relays 两张同视角近景。|
|front|常规出生。键鼠经 Unity 输入系统触发正式控件。覆盖建筑切换、训练、派兵、改派、撤销、巡逻、填筑、升级和退出。另测 1280×720、1920×1080|
|sites|记录开始前置入五级总部、二级机枪遗址、工人和侦察。点选遗址复建和外矿施工，等待工人到岗并完工，核对矿井满生命值。其余后期设施在合法位置走正常建造，再按建筑编号复核鼠标点选|
|strike|开场配置观察机、轰炸能力单位与步兵。先收起、展开远方战况并点击画面，核对主镜头回到己方工人附近。再从玩家界面选敌楼、优先级、取消、区域轰炸。核对任务耗弹和命中|
|rig|进程内构造独立世界，用真实模拟步检查施工量、脱战边界、伤亡转移、障碍、飞行与补给。无逐个真实鼠标动作，读 commands.csv|
|stress|增配 120 单位，提交 80 人混编。观察 900 帧、任务册开关和过渡。hudMs 仅计 FrontOverlay 主线程处理，不含 GPU|

验收取 commands.csv 的 errors、result.txt、player.log 与原始 PNG。单独的 -fvCommandCheck 是旧操作流程对照，不计作新版功能通过。窗口和战场状态为真实程序生成，输入脚本及情境预置不等于真人试玩。录制审计使用 tools/unity/strategy/fvr2.py，正式三方赛另跑 player.ps1 和 audit.ps1。不要把多次运行合到同一输出目录。

## 模拟与治理

[仿真报告](../research/MISSION_FIRE.md)有运行命令。依赖检查、模块测试和固定种子联赛由 tools/governance/verify.ps1 -Full 运行，摘要比对使用 tools/governance/regression.py。对局新增工程任务事件会改变矿石表的全局序号。完成 audit.ps1 后，使用 python -B tools/governance/mission_ledger.py reports/match 验证原始序号与录像相符，并逐条计入新增工程事件对编号的影响，基准哈希保持原值。新增代码若涉及公共签名，由集成负责人检查 public.lock 与 CURRENT.md。发布前在独立工作树构建 Strategy，工具 tools/governance/package.py 生成本机包。解压后再次运行和校验文件清单。
