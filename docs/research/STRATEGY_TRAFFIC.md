# 地形、行军和接敌的现行边界

这次要验证的是同一支部队在地形改变后能否到达原目标。桥梁外观、线路标记和 AI 已受理的命令都无法单独证明可达。以下为实验前对 UnityStrategy 对战入口的审查。

## 交通与地形

1. [战区勘察](../../UnityStrategy/Assets/Fogvale/World/Generation/Survey.cs)在营地之间按路段验证工程兵、侦察车、装甲车、坦克和工程车的扫掠空间。[环境](../../UnityStrategy/Assets/Fogvale/World/Environment/ValleyCrossings.cs)再尝试增设桥和坡道，必须让原本欠缺的工程兵或侦察车通行条件得到改善。勘察线不会直接变成行军命令。恰好存在一条路不能证明存在第二条独立通道。
2. [工程计划](../../UnityStrategy/Assets/Fogvale/World/Construction/Engineering.cs)按实际高度、材料和水位生成逐格操作。[工单](../../UnityStrategy/Assets/Fogvale/World/Construction/Construction.cs)检查人员、费用和占地，人员到岗才真正开挖或铺设。地表挖掘遇到岩石或人工层停止。隧道检查洞口和四米净空，坡道与桥面保留斜率及厚度。人工道路不加速。
3. [通行查询](../../UnityStrategy/Assets/Fogvale/World/Navigation/Passage.cs)根据单位体型、台阶、车轴、支撑、净空和脚下水深判断能否通过。[寻路](../../UnityStrategy/Assets/Fogvale/World/Navigation/Route.cs)从直达开始，长程失败转三米步距再试一米。搜索保留高度，考虑涉水和落差，带启发权重和展开预算。空路径既可能表示隔绝，也可能是终点不合法或搜索预算用尽。返回路径也未保证全局最短。
4. [运动](../../UnityStrategy/Assets/Fogvale/World/Movement/Movement.cs)在版本变化后逐段检验受影响的路径。下一段失效即重新规划，失去脚下支撑先处理下落。普通受阻者在地形再次变化且经过 1.5 秒等待后可重试。重型车只在实际接触符合条件的松土时提交碾压。已开通捷径不一定让仍然有效的旧路线主动改道。
5. [AI 指挥](../../UnityStrategy/Assets/Fogvale/World/AI/CommandOperations.cs)使用己方观察和同一移动入口。它可在阻塞、失去行动能力或进展超时后退避并重派。Reroutes 还包含其他任务失败和重新分路，不能拿这个计数当作断桥成功绕行次数。[工程策略](../../UnityStrategy/Assets/Fogvale/World/AI/CommandEconomy.cs)只在局部已看清的地形尝试短桥、坡道或填筑，最多三项，不会主动设计长隧道。地形工程与矿井地基分别计账。

## 视距、射程和区域

基线在 [兵种表](../../UnityStrategy/Assets/Fogvale/World/Rules/TrialRules.cs)中给出基础视距，普通步兵 28，普通地面车辆 33 至 48，普通飞机 52 至 61，侦察车 76，侦察机 115 米。对有武器的单位按主副武器最大水平射程比较。[火控](../../UnityStrategy/Assets/Fogvale/World/Combat/FireControl.cs)复核可见、目标类型、射程和射界。失视后不能靠旧目标持续射击。

[任务调度](../../UnityStrategy/Assets/Fogvale/World/MissionAssault.cs)在有效观察内向目标接近，受限防区对目标和落点进行裁剪。交互会话的空闲防守以待命点为锚，基线使用基础视距，有意排除工程、轰炸和运输角色。AI 有自己的分配策略，基线非侦察任务的局部接敌范围为武器射程加四米。两种角色的行为统计需分开。调整投射半径后应重新检查这些筛选条件，特别是高低差很大时。

## 实验约定

- 对局保持正式开局、每方独立指挥器、每步先决策再推进 0.05 秒。双向交换策略，记录首次有效敌情、AI 读取敌情、首次开火、总部首次受损、采矿收入、外矿开工与投产、项目及胜负，超时保留。首见和首发分别统计，允许防御建筑比 AI 更早自动开火。无机器人获得地图全局状态。
- 独立受控场景允许测试工具布置地形和命中点。比较施工前后的支撑、直通、绕行、观察与实际位移。断桥后要同时记录旧路失效、规划次数、到达时间和绕行偏移，确认从哪一层发起改道。
- [世界契约](../engineering/CONTRACTS.md)和[任务接敌记录](MISSION_FIRE.md)提供历史对照，不能代替本轮结果。原始对局留在本机。
