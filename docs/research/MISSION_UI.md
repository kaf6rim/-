# A / B / G 组  ·  作战席原型与评审记录

## 阶段一　旧版复现

根目录 reports/missions/before/06-move.png 显示五人受令、五个终点、暂停下令，缺少相连路径。Movement.Order 调 Plan 先清空旧路径，在下一个模拟步 Schedule 完成前没有路段。SquadOrders.FieldOrdersHud 的末项分支仅画终点并退出，导致等待、重规划及飞行时缺线。地形修订会使运动层重验、清空、重算。旧循环截断在 48，也会丢失终点。

另一个偏移来源是 GUI 矩阵。HUD 先按视口获得逻辑坐标并乘缩放 S，旧 [RotateAroundPivot](https://github.com/Unity-Technologies/UnityCsReference/blob/master/Modules/IMGUI/GUIUtility.cs#L517-L525) 暂时复位矩阵后计算旋转支点再左乘 S，导致实际支点和线起点相差 (S−1)×起点。仅当 1 倍或旋转量为零时偶然对齐。重绘应使用 S×平移到起点×旋转，线条从局部原点出发。真实路径连接单位当前位置与已知折点，待规划用虚线，断路提示另色。重新绘制时只使用最新任务成员和本方观察。

## 阶段二　操作和视觉研究

项目内 docs/research/COMMAND_C、D、E、F 有案例手册、MIL-STD-1472F 和原始研究索引。沿红警 PC 版动作和取消互斥、部落冲突设施操作关联、植物大战僵尸选工具后再落地的交互思路设计本项目适用方案。详细成本和实时状态安排在控件旁，士兵不承担作战发令入口。常用入口固定，细节分组，信息、命令、结果各有单独反馈。机械触点在按下时播放，模拟接令单独回执，异常与其他任务成功互不覆盖。按压不等待动画。既有实心军绿和沙色读数、雷达刻度配合类别图形与编号。不同于战术地图的世界格数，显示区用 16 逻辑像素常规外距，按最小逻辑高度 900 设计，优先检查 720p 中文字形。此原型无真人可用性测量。

## 状态流程图

~~~mermaid
flowchart TD
    idle[战场] -->|己方建筑| facility[设施卷宗]
    facility --> upgrades[实际属性与升级 / 生产 / 驻兵 / 重建]
    idle -->|己方单位| detail[人员信息和所属任务]
    idle -->|空地| ground[地块操作]
    ground --> build[修建]
    build --> points[地形两端或选区 / 建筑选址 / 遗址]
    points --> quote[预览价格与净工时]
    quote --> validate[提交模拟核验]
    ground --> deploy[派兵]
    idle -->|可见敌楼| enemy[目标卡]
    enemy --> attack[进攻]
    enemy --> bomb[轰炸]
    ground --> bomb
    bomb -->|无能力| disabled[灰色且可解释]
    bomb -->|可用| payload[兵种数量 / 强度 / 用弹]
    payload --> area[圈选范围]
    deploy --> group[多兵种和数量]
    group --> area
    attack --> assault[投入数量 / 建筑优先级]
    assault --> validate
    area --> mode[部署方式或轰炸覆盖]
    mode --> validate
    validate -->|未受理| draft[保留草案及原因]
    validate -->|已受理| book[任务册]
    idle -->|任务计数| book
    book --> follow[定位 / 进度 / 失败]
    follow --> change[改派或取消]
    change --> validate
~~~

## 低保真原型

~~~text
╔ 指挥席 ┃ 00:02:21  矿石 980 / 1280 +170   人口 6 / 26   任务 02   暂停 1 2 4 8   设置 ╗
                         [ #03  受理 4 / 5    余 1 人检查通路 ]
                                                   ┌ 03  区域派兵  ─── × ┐
         战场拾取                                    │ 兵种  可用  已派   本次 │
         响应标记          ┌ 地块   X−21   Z+58 ┐   │ 步兵    8    2   − 4 + │
                          │ 修建   派兵   轰炸  │   │ 侦察兵  2    0   − 1 + │
                          └───────────────────┘   │ 拖出区域  均匀 / 集中 │
┌ 战术地图 512 m    展开 ┐                          │ 区域 16×14 m  预计5人 │
│     △                │                          │ [确认派兵]    [返回] │
│         +○○           │                          └──────────────────────┘
└──────────────────────┘
~~~

示意中的地块卡与派兵卡为前后两步，实机一次只显示一个。Esc 优先关闭模态，再退回选点和操作面板。对照模式禁令，目标脱离观察即撤下动态数据。保留现有经济配方、施工扣除和军用能力。现行 TrialRules.Buildings 共十项，穿甲射击的对地阵地炮可展示反装甲用途，无独立反坦克炮设施数据。

## 阶段三　已实现，等待集成实测

- 本地分支 local/mission-ui-agent，冻结基线 7d9a11f。只改 View/UI 下十二个路径，包含三个新增脚本和对应 .meta。根目录工作树由集成负责人取回，不更改旧版或其他分支。
- MissionDesk 处理键鼠、对象识别、地图与任务草案状态、区域显示。MissionPanels 绘制建筑和施工入口。MissionOrders 读取本方可用量、任务册、攻击顺序、具体载弹对象和覆盖投影。RulesDesk 复用已有告警和回执，FieldHud 统一命中，TacticalMap 的右键在任务版本进入派兵。HudCanvas 负责缩放矩阵、机械按压和点阵数字。SquadOrders 重绘真实路径和虚线，ProjectControls 根据现有工程重算新的合法工序。
- 无直接改 HP、扣矿、移动或指派。普通窗口与 -fvMissionCheck 使用新指挥，-fvCommandCheck、-fvFieldCheck、-fvRulesWindow 用于旧探针兼容对照。切换阵营或重开时清除草案、旧选择和报价。保留地形工程 1–5，6 道路。按 T 查看任务，P 工程，M 采集，B 指挥基地，F2 仅限双方手动，Esc 退出当前层。正常空闲右键敌楼进入进攻，右键地图进入派兵，等待选点时先取消。设置和大图先消费输入，F5 静态图禁止命令。
- 无轰炸能力时按最新答复在两条路径保留灰显入口并说明。使用 Troop.BombWeapon 判断，按实际可用弹量、单位编号及射击点数据绘制。界面以主类型与实际穿甲用途展示阵地炮。施工的修改以二次确认后撤旧并重新核价进行，受击中断沿用原规则。非工程改派保留旧任务直到新任务实际获准。

## 独立检查

- 冻结前旧分支名称未被接受，原签名检查 1613 项通过。冻结后 python -B tools/parallel/scope.py --base HEAD 返回 PASS 7d9a11f2e96f (12 changed paths)，git diff --check 通过。旧 domain.ps1 的 ui 与实际分支 mission-ui 名称不同，未将其标为通过。
- 使用 Unity 发行包的第三方 DLL、编辑器自带 Roslyn、同树冻结的 World 与 Presentation 和新 UI 的独立签名编译通过。临时编译夹具仅在 reports/UIcompile-140546-209 中补齐缺失的 MissionDirector 和战斗组签名，无外部行为实现。日志保留原 Renderer.allowOcclusionWhenDynamic 过时警告。此结果不代表集成可编译，最终以真实 Unity 构建为准。
- 同目录 route-matrix.py 和 route-matrix.csv 用 5 种分辨率、4 组角度对照旧式和新式变换。720p 和 1080p 第一组非水平方向，旧起止均偏约 91.78 像素。新逻辑最大算术残差小于 3 × 10⁻¹³。该组为浮点数学对照，未纳入实机误差。
- 旧包 before-1280/07-retreat.png 为 5 人在暂停时撤回，方框已经出现且还没有路径段。截图反映初始状态，另需验证行进中的路径和重新规划。
