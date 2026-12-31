# 雾谷战区 · 任务式指挥验收

前 48 行对应原验收序号。其后分列审计、研究、组织、操作、状态、战斗、工程、视觉、性能、回归与交付。原第 37 项按玩家澄清，以所有菜单灰显且点击说明为通过条件。数值按 UnityStrategy，Balance-1.2 单独对照。

证据根目录为 reports/missions，docs 前缀从项目根读取。F 为前线窗口，S 为设施，X 为进攻轰炸，R 为独立模拟场景。commands.csv 点号后为 task 列的检查名。窗口由脚本经 Unity 输入系统操作。模拟夹具在同一 Windows Player 中运行，不等于人工鼠标操作。原始输入、观察与执行结果可在对应目录核对。

|编号|原始需求|组|代码模块|状态|核验方法|结果|日志或图证|
|---|---|---|---|---|---|---|---|
|1|己方建筑信息|B|MissionDesk / Panels / Orders|验证通过|Unity 输入系统点击和断言|翻看开局六类建筑，逐个比对所选对象编号|Release/front-1440-900/commands.csv · 01-site-Command|
|2|建筑等级和生命|B|MissionDesk / Panels / Orders|验证通过|Unity 输入系统点击和断言|核对等级及生命，后期设施另见 S|Release/front-1440-900/commands.csv · 01-site-Quarters|
|3|建筑升级完工|B|MissionDesk / Panels / Orders|验证通过|Unity 输入系统点击和断言|总部从一级升到二级且任务完成|Release/front-1440-900/commands.csv · 03-upgrade|
|4|重建被毁建筑|B|MissionDesk / Panels / Orders|验证通过|Unity 输入系统点击和断言|点击原机枪遗址并重建|Release/sites-1440-900/commands.csv · 04-rebuild|
|5|重建保留等级|B|MissionDesk / Panels / Orders|验证通过|Unity Player 实际模拟步和断言|复建后仍为二级，生命602/602|Release/rig-1440-900/commands.csv · restore|
|6|地面三项菜单|B|MissionDesk / Panels / Orders|验证通过|Unity 输入系统点击和断言|点击空地，修建、派兵、轰炸同时在场|Release/front-1440-900/commands.csv · 06-ground|
|7|按能力决定轰炸入口可用性|B|MissionDesk / Panels / Orders|验证通过|Unity 输入系统点击和断言|空地灰显并解释，能投弹时见 X 39-target|Release/front-1440-900/commands.csv · 37-no-bomber|
|8|展开工程|B|MissionDesk / Panels / Orders|验证通过|Unity 输入系统点击和断言|六种地形工具逐个打开，新矿井可选|Release/front-1440-900/commands.csv · 08-tools|
|9|建造新矿井|E|MissionWorks / Construction|验证通过|Unity 输入系统点击和断言|外矿实际投产，全队产量350/分|Release/sites-1440-900/commands.csv · 09-mine|
|10|桥梁隧道坡道施工|E|MissionWorks / Construction|验证通过|Unity Player 实际模拟步和断言|桥18、隧道24、坡道18道工序完工|Release/rig-1440-900/commands.csv · works-Bridge、works-Tunnel、works-Ramp|
|11|多兵种及各自数量|C|MissionDirector / Deployment / Assault|验证通过|Unity 输入系统点击和断言|两名步兵和一名侦察兵组成同一任务|Release/front-1440-900/commands.csv · 11-combined|
|12|均匀区域部署|C|MissionDirector / Deployment / Assault|验证通过|Unity Player 实际模拟步和断言|五人混编，步兵最大离心距离10米|Release/rig-1440-900/commands.csv · 12.Uniform|
|13|集中区域部署|C|MissionDirector / Deployment / Assault|验证通过|Unity Player 实际模拟步和断言|改派后步兵最大离心距离1米|Release/rig-1440-900/commands.csv · 13.Concentrated|
|14|自动调整不合法地形|C|MissionDirector / Deployment / Assault|验证通过|Unity Player 实际模拟步和断言|绕开建筑占地，落点在框内且到达|Release/rig-1440-900/commands.csv · 14.Relocate|
|15|拒绝不可部署并显示数量|C|MissionDirector / Deployment / Assault|验证通过|Unity Player 实际模拟步和断言|封闭地块0/4，单格另测只接收1/4|Release/rig-1440-900/commands.csv · 15.NoPositions|
|16|侦察兵连续巡逻|C|MissionDirector / Deployment / Assault|验证通过|Unity Player 实际模拟步和断言|60秒内7次下令、4个航点|Release/rig-1440-900/commands.csv · 16.scout|
|17|侦察车连续巡逻|C|MissionDirector / Deployment / Assault|验证通过|Unity Player 实际模拟步和断言|60秒内10次下令、4个航点|Release/rig-1440-900/commands.csv · 17.car|
|18|侦察机连续巡逻|C|MissionDirector / Deployment / Assault|验证通过|Unity Player 实际模拟步和断言|60秒内14次下令、4个航点|Release/rig-1440-900/commands.csv · 18.spotter|
|19|持续更新视野|C|MissionDirector / Deployment / Assault|验证通过|Unity Player 实际模拟步和断言|观察版本增加150，新增探索43319格|Release/rig-1440-900/commands.csv · 19.Recon|
|20|不泄露战争迷雾外动态|C|MissionDirector / Deployment / Assault|验证通过|Unity 输入系统点击和断言|真实点击不可见基地无进攻入口，模拟另测20.Unseen、28.LastSeen|Release/front-1440-900/commands.csv · 20-fog|
|21|点击敌方基地进攻|C|MissionDirector / Deployment / Assault|验证通过|Unity 输入系统点击和断言|点击已侦察敌方基地并出现进攻按钮|Release/strike-1440-900/commands.csv · 21-enemy|
|22|选择进攻兵种和兵力|C|MissionDirector / Deployment / Assault|验证通过|Unity 输入系统点击和断言|选两名步兵并确认目标编号|Release/strike-1440-900/commands.csv · 22-attack|
|23|改建筑优先级|C|MissionDirector / Deployment / Assault|验证通过|Unity Player 实际模拟步和断言|变更优先序，原草案修改不污染已发任务，窗口见X|Release/rig-1440-900/commands.csv · 23.Priority|
|24|默认可感知目标优先|C|MissionDirector / Deployment / Assault|验证通过|Unity Player 实际模拟步和断言|默认发现邻近目标并锁定|Release/rig-1440-900/commands.csv · 24.Default|
|25|受伤和局部失利不退|C|MissionDirector / Deployment / Assault|验证通过|Unity Player 实际模拟步和断言|低生命不退，一辆损失后余队继续交战|Release/rig-1440-900/commands.csv · 25.HoldOrder|
|26|摧毁后转移|C|MissionDirector / Deployment / Assault|验证通过|Unity Player 实际模拟步和断言|采集器被毁，自动改攻仓库|Release/rig-1440-900/commands.csv · 26.Retarget|
|27|主动取消|C|MissionDirector / Deployment / Assault|验证通过|Unity 输入系统点击和断言|取消释放全员，进攻取消见 X cancel-offensive|Release/front-1440-900/commands.csv · 27-cancel|
|28|不可达和目标消失|C|MissionDirector / Deployment / Assault|验证通过|Unity Player 实际模拟步和断言|封闭地形释放人员，失视复查和火力耗尽见28.LastSeen与28.Firepower|Release/rig-1440-900/commands.csv · 28.Unreachable|
|29|视野大于武器射程|D|MissionAssault / FireControl|验证通过|Unity Player 实际模拟步和断言|17种单位中12种有武器，0个视距违规|Release/rig-1440-900/commands.csv · all-weapon-sight|
|30|自动接近|D|MissionAssault / FireControl|验证通过|Unity Player 实际模拟步和断言|步兵在24米发现，移动5.92米接近|Release/rig-1440-900/commands.csv · 30.Close|
|31|射程内开火|D|MissionAssault / FireControl|验证通过|Unity Player 实际模拟步和断言|进入19米射程后目标从95降至85|Release/rig-1440-900/commands.csv · 31.Fire|
|32|地形遮挡|D|MissionAssault / FireControl|验证通过|Unity Player 实际模拟步和断言|山脊遮挡使目标不可见，射界另测ridge-occlusion|Release/rig-1440-900/commands.csv · 32.Cover|
|33|高低差|D|MissionAssault / FireControl|验证通过|Unity Player 实际模拟步和断言|坡面高差仍能接敌，高位射界见elevated-line-of-fire|Release/rig-1440-900/commands.csv · 33.Height|
|34|移动目标追踪|D|MissionAssault / FireControl|验证通过|Unity Player 实际模拟步和断言|移动目标在2.50秒受到伤害|Release/rig-1440-900/commands.csv · 34.Track|
|35|不无故停滞|D|MissionAssault / FireControl|验证通过|Unity Player 实际模拟步和断言|局部深河绕行后3.25秒内命中，完整断路显示等待|Release/rig-1440-900/commands.csv · 35.River|
|36|有轰炸能力可操作|F|MissionBombing / FireControl|验证通过|Unity 输入系统点击和断言|有能力时可选实际编号并确认投弹|Release/strike-1440-900/commands.csv · 39-target|
|37|无能力所有菜单灰显并解释（用户修订原隐藏）|F|MissionBombing / FireControl|验证通过|Unity 输入系统点击和断言|敌方和空地均灰显，可点击说明，另见 F 37-no-bomber|Release/sites-1440-900/commands.csv · 37-enemy-disabled、F 37-no-bomber|
|38|不同轰炸单位兼容|F|MissionBombing / FireControl|验证通过|Unity Player 实际模拟步和断言|仅副武器具备能力的测试配置投弹3次|Release/rig-1440-900/commands.csv · alternative-secondary-HE|
|39|轰炸区域圈选|F|MissionBombing / FireControl|验证通过|Unity 输入系统点击和断言|实际拖框，范围非零，选分散和2枚|Release/strike-1440-900/commands.csv · 39-target|
|40|强度和弹药消耗|F|MissionBombing / FireControl|验证通过|Unity 输入系统点击和断言|扣2枚，总部生命3800降至3677，三档另测R|Release/strike-1440-900/commands.csv · 40-payload、R bomb-intensity-1/2/3|
|41|默认精简界面|G|FieldHud / HudCanvas|验证通过|Unity 输入系统点击和断言|无常驻大型训练、工程和建造面板|Release/front-1440-900/commands.csv · 41-minimal|
|42|按建筑切换专属面板|G|FieldHud / HudCanvas|验证通过|Unity 输入系统点击和断言|前景总部和后景炮台重叠仍选中#18，十类设施见F与S|Release/sites-1440-900/commands.csv · site-Flak、F 01-site-*|
|43|地图操作|G|FieldHud / HudCanvas|验证通过|Unity 输入系统点击和断言|地图上下文三项，右键另测shortcut|Release/front-1440-900/commands.csv · 06-ground|
|44|统一任务面板|G|FieldHud / HudCanvas|验证通过|Unity 输入系统点击和断言|任务册改派保留三人，原任务终止|Release/front-1440-900/commands.csv · 13-amend|
|45|按钮反馈|G|FieldHud / HudCanvas|验证通过|Unity 输入系统点击和断言|机械键与拒绝事件触发、短时反馈可见|Release/front-1440-900/commands.csv · 45-controls|
|46|错误提醒|G|FieldHud / HudCanvas|验证通过|Unity 输入系统点击和断言|缺少选区即时提示且未派兵|Release/front-1440-900/commands.csv · 46-invalid|
|47|修复异常连线|G|FieldHud / HudCanvas|验证通过|Unity 输入系统点击和断言|行进中任务有真实目的地，三分辨率截图及矩阵对照|Release/front-1440-900/commands.csv · 47-routing、07b-moving.png、route-matrix.csv|
|48|模式切换与取消|G|FieldHud / HudCanvas|验证通过|Unity 输入系统点击和断言|工具回修建菜单，快捷键直达模式可退出，另见48-exit|Release/front-1440-900/commands.csv · 48-back|
|审计1|旧常驻面板|A|CommandProbe / SquadOrders|验证通过|旧窗口、记录与源码对照|常驻面板与默认战况|before/01-home.png|
|审计2|建筑|A|CommandProbe / SquadOrders|验证通过|旧窗口、记录与源码对照|兵种与基地入口|before/02c-roster.png|
|审计3|单位与路径|A|CommandProbe / SquadOrders|验证通过|旧窗口、记录与源码对照|暂停时路径为空，末段提前退出，旋转支点随缩放偏移|before/06-move.png|
|审计4|训练储备|A|CommandProbe / SquadOrders|验证通过|旧窗口、记录与源码对照|训练扣款与队尾|before/03-training.png|
|审计5|工程|A|CommandProbe / SquadOrders|验证通过|旧窗口、记录与源码对照|区域填筑、工程切换|before/commands.csv|
|审计6|轰炸|A|CommandProbe / SquadOrders|验证通过|旧窗口、记录与源码对照|直接攻击与投弹能力区别|before/commands.csv|
|审计7|任务取消|A|CommandProbe / SquadOrders|验证通过|旧窗口、记录与源码对照|旧撤回与中止，不具备统一军事任务册|before/commands.csv|
|审计8|键鼠|A|CommandProbe / SquadOrders|验证通过|旧窗口、记录与源码对照|快捷键、框选、地图、右键与输入遮挡|before/commands.csv|
|审计9|AI依赖|A|CommandProbe / SquadOrders|验证通过|旧窗口、记录与源码对照|玩家命令经会话提交，AI复用世界与观察，另见架构说明|before/commands.csv|
|原型1|RTS案例|H|交互原型及反方评审|验证通过|对照研究、流程与复核记录|RTS与三款参考作品的交互对照|docs/research/MISSION_UI.md|
|原型2|部署与巡逻|H|交互原型及反方评审|验证通过|对照研究、流程与复核记录|分散落点、巡逻与解卡|docs/research/MISSION_CORE.md|
|原型3|自动接敌|H|交互原型及反方评审|验证通过|对照研究、流程与复核记录|接近和射界分工|docs/research/MISSION_FIRE.md|
|原型4|任务状态|H|交互原型及反方评审|验证通过|对照研究、流程与复核记录|单位互斥、先核验再改派|docs/research/MISSION_CORE.md|
|原型5|军用网格字形|H|交互原型及反方评审|验证通过|对照研究、流程与复核记录|沙色读数、边距与像素符号|docs/research/MISSION_UI.md|
|原型6|PC鼠标|H|交互原型及反方评审|验证通过|对照研究、流程与复核记录|鼠标焦点、右键和撤销|docs/research/MISSION_UI.md|
|原型7|操作手感和反馈|H|交互原型及反方评审|验证通过|对照研究、流程与复核记录|反馈与操作互斥|docs/research/MISSION_UI.md|
|原型8|反审九问|H|交互原型及反方评审|验证通过|对照研究、流程与复核记录|九项质疑与复核记录|docs/research/MISSION_REVIEW.md|
|原型9|流程图和原型|H|交互原型及反方评审|验证通过|对照研究、流程与复核记录|可交互原型与流程图|docs/research/MISSION_PROTOTYPE.html|
|并行1|独立工作树和基线|I|集成、回归和交付|验证通过|工作树、授权与测试日志|三个独立开发树和一个集成树|sources.md|
|并行2|先冻结公共接口|I|集成、回归和交付|验证通过|工作树、授权与测试日志|共同起点7d9a11f，签名和共享配置由集成维护|sources.md|
|并行3|单一写入者|I|集成、回归和交付|验证通过|工作树、授权与测试日志|角色所有权与合并来源|sources.md|
|并行4|分组测试记录|I|集成、回归和交付|验证通过|工作树、授权与测试日志|工作组记录和独立测试索引|sources.md|
|并行5|集成复核|I|集成、回归和交付|验证通过|工作树、授权与测试日志|统一编译、接口、隔离、场景和回归|governance.txt|
|上下文1|取消逐兵微操保留查看|B|MissionDesk / Panels / Orders|验证通过|鼠键输入与显示字段|单兵查看，无移动和集火入口|Release/front-1440-900/01b-unit.png|
|上下文2|固定时间库存矿速人口状态速度地图设置|B|MissionDesk / Panels / Orders|验证通过|鼠键输入与显示字段|顶栏与战术图|Release/front-1440-900/01-battlefield.png|
|上下文3|兵营驻军|B|MissionDesk / Panels / Orders|验证通过|鼠键输入与显示字段|容量、待命、驻营与已派|Release/front-1440-900/02-Quarters.png|
|上下文4|兵工厂解锁生产|B|MissionDesk / Panels / Orders|验证通过|鼠键输入与显示字段|按解锁级别排队，3人耗109矿|Release/front-1440-900/02-Arsenal.png|
|上下文5|指挥基地升级|B|MissionDesk / Panels / Orders|验证通过|鼠键输入与显示字段|等级与升级报价|Release/front-1440-900/13-upgrade.png|
|上下文6|矿井产量|B|MissionDesk / Panels / Orders|验证通过|鼠键输入与显示字段|采集器产量|Release/front-1440-900/02-Extractor.png|
|上下文7|仓容|B|MissionDesk / Panels / Orders|验证通过|鼠键输入与显示字段|储量和容量|Release/front-1440-900/02-Depot.png|
|上下文8|机枪射速伤害|B|MissionDesk / Panels / Orders|验证通过|鼠键输入与显示字段|火力与射速|Release/front-1440-900/02-MachineGun.png|
|上下文9|反坦克与阵地炮AP属性|B|MissionDesk / Panels / Orders|验证通过|鼠键输入与显示字段|现役穿甲阵地炮兼任反坦克，无独立反坦克建筑|Release/sites-1440-900/34-Battery.png|
|上下文10|高射炮|B|MissionDesk / Panels / Orders|验证通过|鼠键输入与显示字段|对空火力与射速|Release/sites-1440-900/34-Flak.png|
|上下文11|保护罩抗伤|B|MissionDesk / Panels / Orders|验证通过|鼠键输入与显示字段|抗伤余量|Release/sites-1440-900/34-Shield.png|
|上下文12|观察哨视野|B|MissionDesk / Panels / Orders|验证通过|鼠键输入与显示字段|视距|Release/sites-1440-900/34-Watch.png|
|上下文13|切换对象|B|MissionDesk / Panels / Orders|验证通过|鼠键输入与显示字段|逐栋切换，窗口逐项断言编号|Release/front-1440-900/02-Command.png|
|上下文14|建筑进攻和轰炸|B|MissionDesk / Panels / Orders|验证通过|鼠键输入与显示字段|敌楼双入口|Release/strike-1440-900/20-enemy.png|
|上下文15|未知不可选|B|MissionDesk / Panels / Orders|验证通过|鼠键输入与显示字段|点击未知目标无敌楼卡片|Release/front-1440-900/01c-fog.png|
|任务1|唯一ID与阵营|C|MissionDirector / Deployment / Assault|验证通过|事件、成员绑定与模拟步断言|按阵营发号，跨阵营撤单被拒|Release/front-1440-900/events.jsonl|
|任务2|成员互斥|C|MissionDirector / Deployment / Assault|验证通过|事件、成员绑定与模拟步断言|重复派遣拒绝，工人另由工单独占|Release/rig-1440-900/commands.csv · 11.Exclusive|
|任务3|类型和目标|C|MissionDirector / Deployment / Assault|验证通过|事件、成员绑定与模拟步断言|编号、类型与敌楼|Release/strike-1440-900/commands.csv · 22-attack|
|任务4|区域参数|C|MissionDirector / Deployment / Assault|验证通过|事件、成员绑定与模拟步断言|框选尺寸和部署参数|Release/front-1440-900/06-area.png|
|任务5|创建时间|C|MissionDirector / Deployment / Assault|验证通过|事件、成员绑定与模拟步断言|任务创建时间可查|Release/front-1440-900/08-ledger.png|
|任务6|创建配置检查等待执行|C|MissionDirector / Deployment / Assault|验证通过|事件、成员绑定与模拟步断言|missionCreated、配置、校验、等待、执行中|Release/front-1440-900/events.jsonl|
|任务7|成功失败中断取消|C|MissionDirector / Deployment / Assault|验证通过|事件、成员绑定与模拟步断言|中断、失败、完成、取消分别见施工、断路、完工和撤单记录|Release/rig-1440-900/commands.csv · works-interrupt|
|任务8|失败原因和结果|C|MissionDirector / Deployment / Assault|验证通过|事件、成员绑定与模拟步断言|受阻或失去对建筑武器时有原因|Release/rig-1440-900/commands.csv · 28.Firepower|
|任务9|修改与重新部署|C|MissionDirector / Deployment / Assault|验证通过|事件、成员绑定与模拟步断言|通过新方案后释放旧分队|Release/front-1440-900/commands.csv · 13-amend|
|任务10|编成可用已派储备预估|C|MissionDirector / Deployment / Assault|验证通过|事件、成员绑定与模拟步断言|分列可用、已派、驻营和预计投入|Release/front-1440-900/06-area.png|
|任务11|边界内接敌|C|MissionDirector / Deployment / Assault|验证通过|事件、成员绑定与模拟步断言|边界8米，追击最远8米，随后回防|Release/rig-1440-900/commands.csv · 35.Boundary|
|任务12|合法路径与剩余名额|C|MissionDirector / Deployment / Assault|验证通过|事件、成员绑定与模拟步断言|单格实收1/4，断路另测|Release/rig-1440-900/commands.csv · 15.Partial|
|任务13|巡逻区域显示|C|MissionDirector / Deployment / Assault|验证通过|事件、成员绑定与模拟步断言|绘制选区和任务状态|Release/front-1440-900/09-patrol.png|
|任务14|防死锁重试|C|MissionDirector / Deployment / Assault|验证通过|事件、成员绑定与模拟步断言|失视复查，永久断路提示改派|Release/rig-1440-900/commands.csv · 28.LastSeen|
|火力1|枚举所有武器|D|MissionAssault / FireControl|验证通过|仿真与日志|17种单位中12种武装|fire-r2/engage.csv|
|火力2|发现到射程耗时|D|MissionAssault / FireControl|验证通过|仿真与日志|发现、接近、入射程和首次开火|fire-r2/engage.csv|
|火力3|水体和断路|D|MissionAssault / FireControl|验证通过|仿真与日志|深河绕行及贯穿障碍|fire-r2/engage.csv|
|火力4|不同视野对照|D|MissionAssault / FireControl|验证通过|仿真与日志|比较原视野、低上限和增强视野|fire-r2/engage.csv|
|火力5|无武器不变|D|MissionAssault / FireControl|验证通过|仿真与日志|五个非武装类型不强加武器|fire-r2/scenarios.txt|
|火力6|不改军事数值|D|MissionAssault / FireControl|验证通过|仿真与日志|视野与伤害保留，另比对规则表与联赛|fire-r2/sources.csv|
|工程1|挖掘|E|MissionWorks / Construction|验证通过|报价、施工与结算|挖掘1道完工|Release/rig-1440-900/commands.csv · works-Dig|
|工程2|填筑体积与成本|E|MissionWorks / Construction|验证通过|报价、施工与结算|填筑2立方米，4矿|Release/front-1440-900/11-quote.png|
|工程3|铺路无加速|E|MissionWorks / Construction|验证通过|报价、施工与结算|18道表层作业，未增加移动加速|Release/rig-1440-900/commands.csv · works-Road|
|工程4|桥走向强度时间成本|E|MissionWorks / Construction|验证通过|报价、施工与结算|18道36矿，参数见工程面板|Release/rig-1440-900/commands.csv · works-Bridge|
|工程5|隧道端点与净空|E|MissionWorks / Construction|验证通过|报价、施工与结算|入口与出口间完成24道工序|Release/rig-1440-900/commands.csv · works-Tunnel|
|工程6|坡道|E|MissionWorks / Construction|验证通过|报价、施工与结算|坡道18道完工|Release/rig-1440-900/commands.csv · works-Ramp|
|工程7|重建等级费用工时|E|MissionWorks / Construction|验证通过|报价、施工与结算|按原址显示等级、费用和工时|Release/sites-1440-900/30-ruin.png|
|工程8|视野安全资源检查|E|MissionWorks / Construction|验证通过|报价、施工与结算|先侦察和报价，合规开工，另有施工模块测试|Release/rig-1440-900/commands.csv · new-mine|
|工程9|受击中断不退款|E|MissionWorks / Construction|验证通过|报价、施工与结算|爆炸中断保留2矿损失|Release/rig-1440-900/commands.csv · works-interrupt|
|工程10|统一任务册|E|MissionWorks / Construction|验证通过|报价、施工与结算|统一任务册查看工程结果|Release/front-1440-900/12-completion.png|
|区域投弹1|选择具体单位|F|MissionBombing / FireControl|验证通过|投弹事件与库存|选择本方具体编号|Release/strike-1440-900/23-cover.png|
|区域投弹2|强度与弹数|F|MissionBombing / FireControl|验证通过|投弹事件与库存|分散、均衡、集中各发3枚|Release/rig-1440-900/commands.csv · bomb-intensity-3|
|区域投弹3|预测覆盖和资源|F|MissionBombing / FireControl|验证通过|投弹事件与库存|预计范围、用弹和矿耗|Release/strike-1440-900/23-cover.png|
|区域投弹4|确认后自主执行|F|MissionBombing / FireControl|验证通过|投弹事件与库存|无需逐机驾驶|Release/strike-1440-900/commands.csv · 40-payload|
|区域投弹5|视野二次校验|F|MissionBombing / FireControl|验证通过|投弹事件与库存|不可见中心拒单，复飞试验见仿真报告|Release/rig-1440-900/commands.csv · bomb-visibility|
|区域投弹6|实际伤害与补给|F|MissionBombing / FireControl|验证通过|投弹事件与库存|3次发射，自动补1枚，受击目标生命归零|Release/rig-1440-900/commands.csv · bomb-intensity-1|
|视觉1|实心军绿沙色直角|G|FieldHud / HudCanvas|验证通过|实机截图、输入回执或帧表|实心军绿面板、沙色读数|Release/front-1440-900/01-battlefield.png|
|视觉2|像素字和图标|G|FieldHud / HudCanvas|验证通过|实机截图、输入回执或帧表|点阵时钟和图标，中文系统字体|Release/front-1440-900/02-Command.png|
|视觉3|雷达刻度坐标编号|G|FieldHud / HudCanvas|验证通过|实机截图、输入回执或帧表|雷达刻度、地图坐标与编号|Release/front-1440-900/06-area.png|
|视觉4|留白与层次|G|FieldHud / HudCanvas|验证通过|实机截图、输入回执或帧表|解锁与生产按区分组|Release/front-1440-900/02-Arsenal.png|
|视觉5|禁止玻璃渐变大黑卡|G|FieldHud / HudCanvas|验证通过|实机截图、输入回执或帧表|直角实底、战场留白|Release/front-1440-900/03-map.png|
|视觉6|按压机械声|G|FieldHud / HudCanvas|验证通过|实机截图、输入回执或帧表|按压与拒绝回调计数，未做人工听评|Release/front-1440-900/commands.csv · 45-controls|
|视觉7|展开过渡|G|FieldHud / HudCanvas|验证通过|实机截图、输入回执或帧表|面板过渡实测见帧记录transition|Release/front-1440-900/08-ledger.png|
|视觉8|命令确认|G|FieldHud / HudCanvas|验证通过|实机截图、输入回执或帧表|操作确认与受理数|Release/front-1440-900/07-routes.png|
|视觉9|圈选预览|G|FieldHud / HudCanvas|验证通过|实机截图、输入回执或帧表|预计覆盖投影|Release/strike-1440-900/23-cover.png|
|视觉10|错误渐隐和持续故障|G|FieldHud / HudCanvas|验证通过|实机截图、输入回执或帧表|缺少区域被拒，渐隐和确认异常见补测1至3|Release/front-1440-900/05-missing-region.png|
|视觉11|多分辨率|G|FieldHud / HudCanvas|验证通过|实机截图、输入回执或帧表|720p、900p、1080p各32项窗口断言|Release/front-1440-900/commands.csv · 41-minimal|
|性能1|自动接敌耗时|I|集成、回归和交付|验证通过|同机实测|有无接敌对照|fire-r2/metrics.csv|
|性能2|调度频率|I|集成、回归和交付|验证通过|同机实测|300步内重评43次，投弹逐步核验|fire-r2/metrics.csv|
|性能3|多单位部署|I|集成、回归和交付|验证通过|同机实测|单次80人混编受理|Release-window/stress-1440-900/commands.csv|
|性能4|巡逻寻路|I|集成、回归和交付|验证通过|同机实测|12辆侦察车持续巡逻|fire-r2/metrics.csv|
|性能5|投弹计算|I|集成、回归和交付|验证通过|同机实测|6架具备能力的飞机|fire-r2/metrics.csv|
|性能6|界面动画|I|集成、回归和交付|验证通过|同机实测|分列过渡和稳态耗时|Release-window/stress-1440-900/task-frames.csv|
|性能7|状态开销|I|集成、回归和交付|验证通过|同机实测|状态更新包含在模拟耗时内|Release-window/stress-1440-900/task-frames.csv|
|性能8|大部队帧耗|I|集成、回归和交付|验证通过|同机实测|900帧分位数及最慢帧|Release-window/stress-1440-900/task-frames.csv|
|性能9|Balance-1.2对照|I|集成、回归和交付|验证通过|同机实测|两档对照，规则不同单独解释|balance/large/frames.csv|
|回归1|矿石账本|I|集成、回归和交付|验证通过|自动对局与规则测试|全部24211笔收支与基准逐笔相符，新增42条事件解释全局序号偏移|Release/ledger-diff.txt|
|回归2|升级|I|集成、回归和交付|验证通过|自动对局与规则测试|总部升级、取消升级|Release/rig-1440-900/commands.csv|
|回归3|训练|I|集成、回归和交付|验证通过|自动对局与规则测试|三名训练交付|Release/front-1440-900/commands.csv|
|回归4|人口|I|集成、回归和交付|验证通过|自动对局与规则测试|队列占用人口5增至8，另测经济模块|Release/front-1440-900/commands.csv|
|回归5|施工|I|集成、回归和交付|验证通过|自动对局与规则测试|六项工序和受击中断|Release/rig-1440-900/commands.csv|
|回归6|视野|I|集成、回归和交付|验证通过|自动对局与规则测试|失视、重新观察与边界|Release/rig-1440-900/commands.csv|
|回归7|AI|I|集成、回归和交付|验证通过|自动对局与规则测试|三方1360.75秒与1296次决策|match-r2/checks.json|
|回归8|胜负|I|集成、回归和交付|验证通过|自动对局与规则测试|第二席获胜，联赛覆盖2至6方|match-r2/result.txt|
|回归9|旧包原配置保留|I|集成、回归和交付|验证通过|自动对局与规则测试|独立运行旧版，旧工程与启动器保留|balance/small/host.txt|
|交接1|Win64完整目录|I|集成、回归和交付|验证通过|检查文件、清单和启动记录|解压及校验260个文件|Release/hashcheck.txt|
|交接2|一键启动|I|集成、回归和交付|验证通过|检查文件、清单和启动记录|实际从CMD启动|Release/launcher-1440-900/result.txt|
|交接3|实拍图和任务演示|I|集成、回归和交付|验证通过|检查文件、清单和启动记录|逐步图册与原始截图|index.html|
|交接4|仿真报告|I|集成、回归和交付|验证通过|检查文件、清单和启动记录|自动接敌实验与原数据|fire-r2/engage.csv|
|交接5|性能报告|I|集成、回归和交付|验证通过|检查文件、清单和启动记录|性能报告与分位数|Release-window/summary.json|
|交接6|追踪表|I|集成、回归和交付|验证通过|检查文件、清单和启动记录|每项独立状态、方法和证据|acceptance.csv|
|交接7|修改清单|I|集成、回归和交付|验证通过|检查文件、清单和启动记录|按职责列路径和提交|sources.md|
|交接8|已知问题|I|集成、回归和交付|验证通过|检查文件、清单和启动记录|已知限制与反例|handoff.md|
|交接9|全局指南与进度模块索引|I|集成、回归和交付|验证通过|检查文件、清单和启动记录|根指南、进度和模块索引|sources.md|
|交接10|交互设计与任务文档|I|集成、回归和交付|验证通过|检查文件、清单和启动记录|交互说明与任务系统说明|sources.md|
|交接11|模块指南|I|集成、回归和交付|验证通过|检查文件、清单和启动记录|世界、界面、火控、施工、观察与测试指南|sources.md|
|补测1|普通错误限时消退|G|RulesDesk / MissionOrders|验证通过|同版逻辑加测窗口输入|超过4.5秒恢复，可继续派兵|AuditDetails/details-1440-900/commands.csv · fade|
|补测2|重要错误持续可见|G|RulesDesk / MissionOrders|验证通过|同版逻辑加测窗口输入|基地占地0/1，等待5秒后告警仍可查|AuditDetails/details-1440-900/commands.csv · sticky|
|补测3|主动处理异常|G|RulesDesk / MissionOrders|验证通过|同版逻辑加测窗口输入|查看后标记已读，清除提醒|AuditDetails/details-1440-900/commands.csv · review|
|补测4|桥梁起终点与走向|E|ProjectControls / MissionWorks|验证通过|同版逻辑加测窗口输入|报价24道工序、48矿，见05-Bridge-axis与06-Bridge-quote|AuditDetails/details-1440-900/commands.csv · quote-Bridge|
|补测5|强度变更重算|E|ProjectControls / MissionWorks|验证通过|同版逻辑加测窗口输入|保留选线，改为加固后报价96矿|AuditDetails/details-1440-900/commands.csv · grade|
|补测6|隧道入口和出口|E|ProjectControls / MissionWorks|验证通过|同版逻辑加测窗口输入|合法预览40道、112矿|AuditDetails/details-1440-900/commands.csv · quote-Tunnel|
|补测7|坡道方向与工时|E|ProjectControls / MissionWorks|验证通过|同版逻辑加测窗口输入|50道、194矿，显示净工时|AuditDetails/details-1440-900/commands.csv · quote-Ramp|
|补测8|道路两端与报价|E|ProjectControls / MissionWorks|验证通过|同版逻辑加测窗口输入|24道、96矿|AuditDetails/details-1440-900/commands.csv · quote-Road|
|补测9|在建任务修改与重算|E|ProjectControls / MissionWorks|验证通过|同版逻辑加测窗口输入|二次确认撤旧，重算8矿|AuditDetails/details-1440-900/commands.csv · revise|
