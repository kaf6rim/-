# 对局与记录边界

玩家设置和新局记录在 Unity 持久目录下，Windows 相对用户目录为 `AppData/LocalLow/Fogvale/FogvaleStrategy/`，设置名 `RTSView.json`，对局位于 `Matches/`。验证模式写入指定的全新测量目录。包含对手情报和精确轨迹的原始记录仅供离线分析，不回传决策方，不入库。

[旧格式结构](../../tools/unity/recording/FORMAT.md)提供块、坐标、增量与事件基础。[新版读取器](../../tools/unity/strategy/fvr2.py)文件头说明 FVR2 差异。保留世界坐标原精度、0.05 秒模拟步、地形及对象增量和周期性全状态。FVR2 增加阵营身份、公开矿点、独立余额、地基、应急工人和淘汰状态。结果为胜方索引加一，0 未决，−1 同归于尽。每个事件按原序处理，同一 Tick 可由多座采集器逐笔入账。先看尾部完整性，再按阵营对账。中断文件不能当作胜负已定。

~~~powershell
python -B tools/unity/strategy/fvr2.py "match.fvr" --report "audit.json" --metrics "teams.csv" --ledger "ore.csv" --decisions "ai.csv"
~~~

针对工具产生的完整播放器实验目录用 [audit.ps1](../../tools/unity/strategy/audit.ps1)核验帧、结束时刻、胜负、种子、矿点、校验块和文件摘要。对老版 Field 用 [FVR1 解析器](../../tools/unity/recording/fvr.py)。原始文件只读，导出物另存。
