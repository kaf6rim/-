# FVR1 对局记录与独立验算

游戏运行时写下初始战场、每条指令及结果、每步实际发生的变化和结局。离线工具按写入顺序恢复状态，不调用 Unity，不重新运行 AI，也不根据移动终点推测路径。FVR1 是文件格式标记，游戏和数值版本单独保存在文件头。

## 先验证，再用于训练

在项目根目录用 Python 3.10 或以上运行。工具只需标准库。把示例文件名替换为实际路径，输出目录须已存在。导出可能远大于压缩文件，路径请选新的文件。返回码非零时不要使用部分导出。

```powershell
python -B tools/unity/recording/fvr.py match.fvr --report audit.json
python -B tools/unity/recording/fvr.py match.fvr --probes probes.csv --require-pve --report pve.json
python -B tools/unity/recording/fvr.py match.fvr --events events.jsonl --tracks tracks.jsonl
python -B tools/unity/recording/fvr.py match.fvr --deltas all.jsonl
python -B tools/unity/recording/fvr.py broken.fvr --recover --report recovered.json
python -B tools/unity/recording/verify_recovery.py match.fvr
```

| 入口 | 用途和边界 |
| --- | --- |
| `--report` | 输出 JSON，包含环境、起始计数、最后一次完整检查、结局、每类事件计数、双边矿石分项净额、当前余额和未到达的弹药。报告本身无法替代原始对局。 |
| `--probes` | 可选的独立抽样 CSV，首行为 `tick,id,x,y,z,heading,hp`。每个抽样 Tick 必须覆盖全部单位和建筑，含已死亡对象。ID 正为单位，负为建筑。将模拟器额外输出的 G17 双精度坐标、弧度朝向和 HP 与同一步的还原值逐项精确比较。普通对局无需 CSV。 |
| `--require-pve` | 针对验收对局额外要求按标准资源开局、玩家和 AI 双方下令、AI 思考、非整数位置移动、施工及通行、建筑、资源、射击、伤害、真实 HE 爆炸和胜负。普通退出、桥梁试验或没有轰炸机的一局可只跑基础核验。 |
| `--events` | 时间顺序的事件 JSONL。`order` 和 `think` 带下令前的 `observation`。读取同一 Tick 内多次指令必须按 `seq` 排序。 |
| `--tracks` | 每个完整 Tick 的每个存活单位一行，包括静止、载运和驻营状态，另附死亡时的最后一行。列 `at` 是单位本身的原始世界位置。载运期间以 `transport` 指向载具位置。 |
| `--deltas` | 每条物理记录一行，字段 `seq,tick,tag,data`。包含初始地图、视野、在途弹药、决策输入、地形等。初始 `[` 之前 Tick 为 −1。数组按原顺序保存。整数 ID 与种子可能超过 JavaScript 安全整数范围，读取端须支持 64 位整数。 |
| `--recover` | 仅允许缺尾，保留到最后一个已完整提交的 `]`。截断的块头或块体整体丢弃。块序号、CRC 或合法记录错误仍失败。无完整帧时不生成成功报告。未封口报告为 `status=recovered,end=null`，不得标成比赛胜负。 |
| `verify_recovery.py` | 对一场分多块存储的完整记录，在内存中截断含最后一帧的压缩块、另行翻转 CRC 位，验证正常读取会拒绝截断、恢复也会拒绝 CRC 错误、断尾可退回较早完整帧。不会改动源文件。 |

## 逐步取状态

```python
import sys
sys.path.insert(0, "tools/unity/recording")
from fvr import Match

match = Match()
for frame in match.frames("match.fvr"):
    for event in frame.frame_events:
        if event["kind"] == "order":
            obs = event["observation"]
            print(event["seq"], event["tick"], event["phase"], obs["ore"], event["fields"])
    for uid, u in frame.units.items():
        if u["hp"] > 0 and u["speed"] != 0:
            print(frame.tick, uid, u["at"], u["heading"], u["state"])
print(match.end, match.ledger)
```

迭代器复用同一个对象，以控制长局内存。要保留某个时间点请复制所需字段。循环正常耗尽才检查尾部 `Z`。每次 `yield` 均在 `]` 刚提交后。`frame_events` 含上一个提交之后的所有事件，事件自己的 `tick` 与 `phase` 决定准确时序。若退出恰好在两步之间，最后一批指令见事件流及迭代完成后的最终对象。

- `frame.units`、`posts`、`jobs`、`plans` 分别保存单位、建筑、工单和施工计划。`frame.rows["T"][side]` 为队伍，`rows["Y"][uid]` 为规划路径，`rows["R"][0]["rounds"]` 为在途或仍有曳光的弹药。`frame.entity(ref)` 接受有符号目标引用。
- `frame.columns[z][x-minXZ]` 保存原始列，`frame.piece((x,y,z))` 返回应用最新编辑后的体素。`water` 以三维整数格定位实际水和设计水源，`barriers` 是障碍盒的多重集，`objects` 是环境物，`falling` 是倒树。`passages[x,z]` 是该柱**最近一次**通行检查，初始未改动列没有预制通行表。移动采用实际轨迹，不需重算路线。
- 对 AI 输入应使用 `observation`、同一时序之前该方的 `I` 和 `K`，不能使用整局还原对象里的隐藏敌人、另一方命令或事后的视野。`vision[side].state[frame.index(x,z)]` 为当前帧的该方视野，`surface` 和 `water` 同索引。若要在每次决策开始时取完整信息，可用新的 `match = Match()`，循环 `for tag, data in match.entries("match.fvr")`。当 `tag == "@"` 时，`data` 为决策观察，`match.vision[data["side"]]` 是对应版本的视野。与逐 Tick 读取一样，耗尽迭代器才会验证结尾。
- X、Z 是水平世界坐标，Y 向上。所有 `Place` 保留二进制双精度 XYZ，不量化到格子。`heading` 为从 +Z 朝 +X 的弧度。建筑用 `turns × π / 2`。只有查可见性、体素等离散数据时取 `floor(坐标 + 0.5)`。己方蓝 0、红 1。目标引用为单位正 ID、建筑负 ID、0 无目标。`unit`、`post`、`job`、`ticket`、`order`、`decision`、`shot` 属于不同编号空间。`decision` 按阵营区分，移动批次的 `ticket` 可由多名单位共享。

## 文件与时序

生产端在 `Unity/Assets/Fogvale/World/`。`MatchStream.cs` 封装压缩块，`MatchRecord.cs` 写赛事头、同步状态及事件，`MatchTerrain.cs` 写环境和视野，`ActionJournal.cs` 关联指令、交易、工单和弹药。`fvr.py` 的 `Reader` 是字段级读取定义，`Match` 应用记录并核对结果。

- 首四字节为 ASCII `FVR1`。每块依次写入四个小端 uint32，分别为从 0 递增的块号、解压字节数、压缩字节数和原始数据 CRC32，再写无 zlib 头的 DEFLATE 数据。完整记录不跨块，一步可能跨块。块校验检测写入损坏，不提供来源认证。
- 每条记录以单字节 ASCII 标签开始。整数默认小端 int32，`q` 为 int64，`d` 为 binary64，`f` 为 binary32，布尔和枚举字节各占一字节。文本为 .NET BinaryWriter 的 7 位变长**字节数**后接 UTF-8。`Place` 是 3d，`Grid` 是 3i，`Box` 是 6d，依次为 X、底面 Y、Z、半宽、高、半深。可空坐标先写布尔，再按需写 Place。
- `H` 保存 UTC、游戏/引擎/Balance 标识、原始种子、地貌、尺寸、高程预算、原点、上下限、实际地形种子、布局次数、生成角度、步长、两方身份或策略、运行标签、起始矿石。生成角度与玩家相机方向分开。还原直接使用初始战场，随机生成无需重跑。
- `[` 写 Tick 和模拟秒数，`]` 写相同 Tick、结果、单位/建筑/工单数、两队矿石、世界及水体修订号、湿格数和障碍数。Tick 0 是初始状态。`step` 表示步内，`between` 表示上一步已结束。`~` 标出两步间一次状态采集，可在同一 Tick 多次出现。`=` 标出完整对象及视野检查点，含 Tick 0、每 600 步及终局，地形仍须从初始地图依序应用。`Z` 保存最终 Tick、模拟时长、结束 UTC、结果、原因、两队余额。结果 0 为未决或试验结束，1 蓝胜，2 红胜，3 同时失守。`sealed` 只代表成功封口。
- `T U P Y K J R` 每行均以 int32 ID、int32 行体字节数开头。同一标签和 ID 的完整行覆盖旧值。省略行沿用上一步精确值，死亡对象保留。轨迹取 `U.at`，不能以 `Y` 或 `route.goal` 替代。

| 标签 | 恢复的内容 |
| --- | --- |
| `T` | 双方整矿与小数累计、训练进度、收入、库容、人口上限和占用、矿点与训练队列。 |
| `U` | 单位阵营与类型、世界坐标、朝向和姿态、动力状态、生命和弹药、职责、移动批次、掩蔽、载具、目标、降落、冷却、路径状态、原因与乘员。 |
| `P` | 设施阵营、种类、等级、HP、强度、造价、建造和建立标志、占地盒、转向、出入口、连接点、施工与充能。`at` 由盒底中心直接取得。 |
| `Y K R` | 分别为路径段和开路格、该方记住的建筑状态、整组仍存在的弹药及其发射者/目标、位置、剩余与总飞行时间、伤害、半径及空袭属性。 |
| `Q J` | `Q` 每个工程一次，保存种类、料、等级、规模、跨度、耗矿与总工量、各步格子及前后体素、分步耗矿和工量。`J` 写进度、已消耗材料、完成步数、下一步工作量和中断原因。 |

## 地形、视野与行为

| 标签 | 还原规则 |
| --- | --- |
| `M L X` | `M` 按 Z 行、X 递增给出原始地表高度、设计水位（两项 int16）、表皮、覆盖、林密、湿度、道路（五项 uint8）。`L` 为物件模型、位置、转向、缩放、小物件与树足。`X` 写初始编辑。 |
| `D W G` | `D` 写格子、改变前后 Piece、弹号和指令。原地表以下挖空必须保留显式空气。`W` 给出格子、层级、流向、水源、下落、底面与顶面偏移、设计源和弹号，顶底差大于 0.01 为湿格。`G` 给出改动柱的水面与各高度上步兵、车辆、坦克可否站立。 |
| `B A F` | `B` 增减障碍盒并附指令和弹号，`A` 给出倒树根、倾倒方向、进度和高度。`F` 为实际表现反馈及其位置、材料与缩放。 |
| `I` | 阵营、视野修订号、是否全量，然后循环索引 i、状态字节、记忆高度 f、是否有水，i 为 −1 时结束。全量先清空。`i=(z-minXZ)×size+x-minXZ`。状态 0 未探索，1 探索过，2 可见。 |
| `@` | 紧邻 `think` 或 `order` 之前的观察，含该方视野修订号、经济与人口、可观察对象的有符号引用、位置、HP、朝向和类型。敌方限定当前可见的有效对象。 |
| `E` | 事件名、阵营、字段数和各字段名/类型/值。类型 `n i l d f b p s` 依次为空、int32、int64、双精度、单精度、布尔、Place、字符串。 |

Piece 保留材料、形状、延伸轴、自然标记、低端、高端、厚度、强度、工程种类、构件角色与 HP。立方体的中心顶面为行号加一，板和坡道的中心顶面是两端真实高度的平均。材料 255 为空气。其余枚举以同一工程的 `VoxelWorld.cs`、`Structure.cs`、`Army.cs`、`Construction.cs`、`Garrison.cs`、`TrialRules.cs` 和 `Feedback.cs` 为准。

事件关联以实际发生顺序为准。`doctrine → think → sighted / intent → decided` 可查策略参数、可见目标、计划与思考结果。`order → outcome` 关联双方真实下令和成败，失败指令仍保留。`route / blocked / motionEnd` 给出移动任务和实际终止位置。`construction / request / requestCell / span / project / operation` 给出建筑、工程位置、进度、耗矿和中断。`ore.delta` 为有符号变化，`balance` 是本笔后余额。`shot → shield / explosion / damage / terrainHit → impact` 用弹号关联实际命中、溅射、扣血和地形变化。AP 会跟踪飞行目标，子弹即时命中后曳光仍可能存在。`survival / cargo` 记录运输事故使用的种子、实际抽样及每名乘员结果。

## 验证边界

离线工具核验块序与校验码、帧连续性、完整检查点、对象身份和计数、双边逐笔余额、决策视野和指令配对、攻击与伤害、爆心、工程计划、改动前体素和改动后通行记录、结局与总部状态。抽样 CSV 是独立对照，未抽样帧依靠记录内一致性检查。桥梁验证由同目录 `bridge.ps1` 生成独立受控过河场景，再通过解析器对照断桥前后通行与真实绕行。

这些数据恢复的是模拟器已记录的战场结果和决策上下文。引擎内存、异步寻路的工作队列、粒子动画和输入设备原始按键不在格式中。文件不提供可直接续玩的进程快照。分析程序应保留原始 FVR，按完整写入顺序读取，不要从中间的对象检查点跳过此前地形增量。
