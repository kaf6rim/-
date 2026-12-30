# 研究笔记 · 从世界规律推导行为

这是设计研究。只有写入[决策记录](../decisions/README.md)且有代码和测试支持的部分才算落地。

## 统一规律如何产生多种结果

任天堂开发者在 [GDC 2017 讲座资料](https://www.gdcvault.com/play/1024562/Change-and-Constant-Breaking-Conventions)中介绍重新审视既有设计约定的过程。[现场报道](https://www.thumbsticks.com/gdc-17-breath-of-the-wild-science-lies/)区分碰撞、运动和对象状态，解释了怎样用一致而经过游戏化简化的规则支持玩家试验。这里依据讲座目录和讲述工程细节的二手报道，未把结论当作可复用的引擎实现。

- **Simulation-first 与 Systemic Game Design**。先在无窗口环境给一段可破坏桥面施加伤害，观察真实支撑是否改变。再检查任何依赖该支撑的单位。把响应绑定到特定任务脚本会遗漏增援、撤退和中途改道。
- **Multiplicative Gameplay 与 Emergent Gameplay**。在一处破坏共享通路，运输、射界、工人抵达和援军路线可能同时受影响。可组合性是设计选择，玩家最终会怎样利用断桥仍需要对局证明。已经用契约验证的部分是桥面耐久、失去支撑和坦克下落。
- **Unified World Model**。同一个坐标既有世界真值，也有按阵营保存的旧观察和临时显示副本。统一的是每个事实的责任方及更新规则。不能用当前真值替换未获知的观察，也不需要新增中央世界管理器。

## 对象、数据与界面

[Domain Model](https://martinfowler.com/eaaCatalog/domainModel.html)将数据和行为组织为相互协作的领域对象。[Separated Presentation](https://martinfowler.com/eaaDev/SeparatedPresentation.html)解释了为何要单独处理显示逻辑。工程报价由模拟读取场地与可用人员，界面预览，提交时重验。界面不能自行扣矿，AI 也应使用同一入口。

[Component](https://raw.githubusercontent.com/munificent/game-programming-patterns/master/book/component.markdown)和 [Type Object](https://raw.githubusercontent.com/munificent/game-programming-patterns/master/book/type-object.markdown)分别说明按能力组合及将类型差异移入数据的权衡。当前已有移动、武器、视距、工程效率等数据。新增对象先在既有数据中组合，只有出现新的独立规律才扩展模拟。可序列化编辑器、全量 ECS 和逐方块刚体均未获现有需求支持。

## 对本工程的筛选方法

1. 找共同原因。工地、桥梁、填筑和爆炸分别会怎样改变支撑、占用和导航。
2. 找单一写入口及其失败方式。预览和下单之间发生占地变化时，提交方必须收到拒绝。
3. 找可验证的交互。保持相同种子与命令，逐笔比较矿石、AI 决策和单位结果。表现与装配变更不得产生额外命令。
4. 只收紧已有需求支持的接口。程序集能禁止引擎反向依赖，不能解决同程序集内的授权错误。保留[实际依赖](../architecture/CURRENT.md)与[目标图](../architecture/DOMAINS.md)之间的差异。
