# Windows 指挥界面 · 输入、呈现和复验

玩家表达意图，界面保存当前选择和还没提交的草稿。模拟检查是否合法，决定谁能行动、何时扣款、目标是否可见及最终结果。画面读取可见结果，彻底失去观察后停止更新该目标。攻击标记、通知、生态分布都不参与模拟或 AI 的决策。

## 信息架构

~~~mermaid
flowchart TD
    A[战场实况] --> T[上沿 · 席位 时间 矿流 人口 待训]
    T --> U[暂停与倍率]
    T --> S[观察角和下局设置]
    T --> G[新战区 · 明示结束当前局]
    A --> M[左下 · 小地图]
    M --> E[展开 · 刻度 坐标 席位 导航 调度]
    A --> C[底部 · 选择与指挥]
    C --> D[作战 · 集火 攻击移动 停止 撤退 阵型]
    C --> Q[按装备出现 · 装卸与补给]
    C --> P[工程 · 挖 填 坡 桥 洞]
    P --> J[右侧 · 参数 预览 派工 追踪 撤单]
    C --> B[设防 · 强度 五种工事]
    C --> X[采集 · 选择矿点]
    A --> R[右侧 · 基地 B]
    R --> I[定位 升级 重建]
    R --> K[当前可训 全部兵种 队尾撤销]
    A --> W[上中 · 回执与持续问题]
~~~

## 集火流程

~~~mermaid
flowchart LR
    S[点选或框选] --> U[读人数 状态 装备]
    U --> A[点集火]
    A --> T[点可见敌方]
    U --> D[直接右击敌方]
    D --> V{提交前复核}
    T --> V
    V -->|明确集火但目标无效| N[保留待命 给重选提示]
    N --> T
    A -->|Esc 或右键| C[取消 保留选区]
    V -->|可见敌方| R[逐个调用已有攻击命令]
    R --> F[接令数 / 总数]
    F --> H{仍在观察中}
    H -->|是| M[角标与目标生命]
    H -->|否| L[移除追踪 显示脱离观察]
~~~

|意图|操作与抽象|模拟接管的部分|
|---|---|---|
|定位、选择、编组|本地选择。左键、Shift、Ctrl、Ctrl+A、Ctrl+数字、数字、C、Home、F|不创建编制或改变属性。工程开启时 1–5 只选工具|
|行军与作战|结果导向。右击地面移动，V 后右击攻击移动。右击敌方或显式集火。Z 停止，R 撤回|路径、目标资格、武器适用性、工人占用、撤退与到达|
|运输和空中支援|结果导向。载具与乘员一起选择后 L，U 卸载。轰炸机沿用既有指令和加速补弹|容量、装载距离、可用落点、弹药与补给。无新增区域轰炸或守区玩法|
|基地建设|过程与结果混合。玩家选建筑、强度与地点，采集器 M。点地提交。已有设施按站点升级、重建、撤销|权威地基、矿石、土方、工位和受击中断。起价不含额外填筑，净工时不含路程|
|训练与出营|结果导向。点兵种即入队，撤销队尾，出营释放可用驻兵|库存、建筑、人口、队列、计时及出口|
|地形施工|过程导向。P 进入，1 挖 2 填 3 坡 4 桥 5 洞。挖填拖框或两角，其他选双端。按原工具显示宽、厚、层、用料、强度与派工。Enter 提交、N 轮换、X 取消|预览不扣款，实际创建时再次比对。人员到岗后逐格结算|
|查看军情|小图或大图左键定位。正常右键于图内按下并原位释放调兵，拖出取消。集火、工程或放置选点优先取消。展开图走时，设置暂停|仅允许使用本方既知地形和目标。F5 两个静态态势禁止发令|
|拒绝与故障|瞬时拒绝给出下一步。持续问题按本方逐帧汇总。已失败工单逐项标为已读，阻塞、待清场、训练暂停与记录失败取当前事实|界面已读不修改工单。生成新图清对象引用，切席只读当前方。Esc 先关模态，再退模式，最后清选区|

## 边界与复验

- 主入口 View/FogvaleGame 组合已有会话和界面，给 HUD 绑定短机械声。由 Unity 自带音频模块合成，无外部音源。UI 树的 RulesDesk 处理输入和受理，CommandPanel 负责按意图分组，HudCanvas 管理同一逻辑坐标下的按压、字形和像素图标。ProjectControls 保有草稿，TacticalMap 单独捕获地图起始按键，FieldHud 统一命中并阻止点击穿透。PlayerSettings 以 Settings.cs 结尾，由集成树接管。新增文件不改变既有公共接口。
- 表现树只从已有地形和布景取样。FieldStyle 绑定原始图，FieldSoil、Voxel、Flow 和 ValleyMist 以同一世界坐标绘制。地图的实时和记忆门控仍在原观察链。新增细节不参与碰撞。完整参数与例外见[美术规范](../art/COMMAND.md)。
- 运行 Testing/CommandProbe 只使用独立输出目录。窗口必须能绘制 HUD。Unity 测试设备通过 WindowInput 进入正常输入策略，自动安排相遇时双方各自下令。只在接敌结果段按真实时间推进，其余可分段快进。不要把加速工单墙钟当作等待成本。
- 从仓库根运行下列示例。每次使用全新目录，复拍脚本只用于验证。分辨率为外部参数，视角沿用玩家设置。首次检出先按[恢复指南](README.md)补齐本地输入。命令假定已用 ProjectSetup.Build 的 -fvBuildField -fvArtBuild CommandFinal 生成独立播放器。

~~~powershell
$game = Resolve-Path UnityStrategy/Builds/CommandFinal/FogvaleStrategy.exe
$evidence = (New-Item -ItemType Directory reports/recheck-hud).FullName
& $game -force-d3d11 -screen-fullscreen 0 -screen-width 1440 -screen-height 900 -fvQuality standard -seed 38 -landscape plains -size 512 -fvOpponents 1 -fvAI manual -fvCommandCheck $evidence -fvRevision final -fvRecords $evidence -logFile "$evidence/player.log"
~~~

将命令中的 -fvCommandCheck 和 -fvRevision 两组参数改为 `-fvArtProof $evidence -fvAtlas 1` 获取地貌图册。home 和 live 为实际视野，其他地标在静态对照拍摄。不要把 F5 图当作实时植被验收。地图选择最陡点时可能落在边坡或水下，须同时查看正常基地和山谷。

CSV 每行独立计数，left 与 right 为不含拖动的点击，drags 单列，keyChords 按组合计。panelChanges 统计设置、地图、基地收起、设防和工程状态变化，不含同一面板内过滤。expectedRejection 是有意错误，errors 是断言失败，knownBaselineFailure 是基线已知问题。wallMs 为自动化动作段全部帧和读取耗时，gameSeconds 为模拟经过时间。截图编码放在动作段之后。误点率、发现耗时、心理负担与长期偏好需要真人。
