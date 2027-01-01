# 《雾谷战区》地形战略研究 · 游戏与程序化地图

研究分工 A。下列资料可以回答怎样安排地形、资源和观察机会。地图能否公平地支撑一场对局，还要看本项目中双方实际抵达、投产与接敌的记录。各条的“用于雾谷”均为设计推论，原作没有为本项目的距离、损伤或矿价提供数值。

## 五个游戏案例

### 《魔兽争霸 III》中的地形和扩张

**Blizzard Entertainment，2020，[Revisiting the Warcraft III Editor](https://news.blizzard.com/en-us/article/23395649/revisiting-the-warcraft-iii-editor)**。官方教程第 2 节在双人地图中降低地势划出横沟，随后放置两个出生点和各自的近矿、林木，并在编辑器里试跑。末节强调要给单位留出足够的通行空间，检查咽喉位置，防止一方坐拥自然防线而另一方完全暴露。适合判断对战图基本布局。文中没有公布生成器、胜率或视线公式。

**BoX，2025，[The Pathing Structure of Maps](https://warcraft3.info/articles/423)**。制图者通过俯视图对照实际地图。Springtime 在开阔区域依靠营地和相对距离组织冲突，Last Refuge 用狭口引导行军，Dortmund Hills 让高地出生点邻近扩张点，Crushma Canyon 有可改变路线的树桥。适合构造开放地、狭道和高地的对照。地图池包含作者自制图及趣味赛事图，未控制玩家水平，无法推算高地的平均胜率。

**用于雾谷**　比较高地坡道的坡顶、坡脚、背坡三处。分别测工人和装甲车能否上坡、守军能看见哪些路口、堵住坡道后还有几条可走的路。开阔基地同样要测扩张空间与先敌发现的机会。这样可以检出“高地加近矿加单入口”的叠加优势。此处的观察实验是雾谷的设计，未据旧版攻略摘要推定原作的视野规则。

### 《帝国时代 II》中的资源保障与公共资源

**Age of Empires Team，2021，[决定版更新 51737](https://www.ageofempires.com/news/aoeiide-update-51737/)**。开发组在 Random Maps → Arabia 公布脚本变更。各方外围林地、前方开敞度、丘陵与分散矿产一起调整，第三堆黄金向外移，额外资源按玩家生成，出生方位保留扰动。适用于起始资源与后续扩张层次分明的地图。公告说明修改意图，未提供单因素试验，无法证明这些修改单独改善了平衡。

**用于雾谷**　将开局已有的矿井、每方预留的第一座外矿和道路附近的公共矿分开统计。首个外矿比较工人走到合法工位的时间、地基土方和施工人数。公共矿另看对手的接近时间和实际争夺。两边各放一处矿只能说明数量相同。

### 《红色警戒 2》中的桥梁与绕行

**Westwood Studios / Electronic Arts，2000，[英文原版手册，镜像](https://gamepedia.cursecdn.com/cnc_gamepedia_en/b/b5/Red_Alert_2_-_English.pdf#page=17)**。手册的工程兵、爆破角色及强制射击说明列出断桥与修桥操作，另有能过河或忽略陆路障碍的单位。适用于不同机动能力共享一处交通瓶颈的情形。原作的预设桥梁操作无法说明逐块承重、桥下通行或多层隧道的实现。

**用于雾谷**　同一段河流先记自然陆路，造桥后重测捷径，轻伤后看承重，炸断后看已有行军命令能否重规划。以可达性变化、绕行时间和恢复所需工时衡量桥的价值。若一处桥板被移除后所有营地都失去陆路，回查开局主路保留是否失效。

### 《英雄连 2》中的观察与掩蔽

**Feral Interactive，2015 年 Linux 版，[原版移植手册第 8 页 True Sight](https://www.feralinteractive.com/en/manuals/companyofheroes2/latest/linux/)，[版本年份](https://www.feralinteractive.com/en/news/how-to-play-and-win-at-company-of-heroes-2-for-mac-and-linux/)**。手册通过视平线上的障碍、烟雾、障碍清除举例说明视线动态变化。已探索的失视区保留地貌印象，敌军移动与当地变化要重新看到才能获知。适用于动态观察和伏击设计。手册没有给出算法复杂度，也无法直接确定雾谷的遮挡材质。

**用于雾谷**　把目标是否在侦察范围内、两点之间是否有山体、阵营目前知道什么分开记录。挖低山脊时，处于附近的观察者可以刷新视野，已离开的阵营不应同步得知变化。无需增加灌木、烟雾或新火力规则。

### 《Minecraft》中的可编辑空间

**Per Landin，2023，Mojang，[How to survive your first night in Minecraft](https://www.minecraft.net/en-us/article/how-survive-your-first-night-minecraft)**。生存教程比较筑墙、开挖掩体与进入矿道。开放地可以被多面接近，矿道减少接敌方向，放置方块可以阻隔观察和接近。适用于几何能够被玩家重塑的世界。教程的敌对生物、光照和昼夜规则与 RTS 不同，不能直接转用。

**Per Landin，2023，Mojang，[Exploring the Overworld in Minecraft](https://www.minecraft.net/en-us/article/exploring-minecraft)**。探索教程说明不同区域有不同材料和地形，途中需要辨认地形与返程方向，地图随探索逐渐补全。适于解释发现新通道和辨认地标的价值。单人探索经验不能证明多人争矿的合理距离。

**用于雾谷**　把挖隧道前后的行军、净空、洞口视线和山脊上层通行分开测试。保留真实施工与战争迷雾，矿点仍是单一资源的生产坐标。

## 论文与实验依据

### 1. 单看资源距离会奖励错误的出生点布局

Julian Togelius、Mike Preuss、Georgios N. Yannakakis，2010，[Towards Multiobjective Procedural Map Generation，PCG Workshop 原文](https://www.pcgworkshop.com/archive/togelius2010multiobjective.pdf)。作者联合搜索高程、三处基地和两类资源位置，成对比较多个优化目标。实验中某些目标组合能通过把三个基地放在一起轻易得高分。限制基地间距后，资源距离与聚集程度的冲突才显现。适用于布局搜索的约束设计。实验是抽象战略地图，缺少实际军队、施工与交战。

**用于雾谷**　保留营地间距下限和陆路连通条件，先排除没有完整地基或基本交通的候选，再研究不同布局的利弊。将矿点向基地贴近时也要核对对手到该点的距离。

### 2. 通道宽度与公共资源冲突是两项不同的测试

Julian Togelius、Mike Preuss、Nicola Beume、Simon Wessing、Johan Hagelbäck、Georgios N. Yannakakis，2010，[Multiobjective Exploration of the StarCraft Map Space，IEEE CIG 作者原文](https://julian.togelius.com/Togelius2010Multiobjective.pdf)。作者以多目标进化搜索比较基地空间、资源归属、通道宽度和路径重合。实验将部分易优化的基础条件转成约束。只求最窄路径会奖励障碍物上的细小缺口，按整张地图归一化路径重合还会受不可通行区域影响。适用于静态地图的候选筛选。近似帕累托前沿不能保证覆盖所有解，实验没有证明战斗胜负。

**用于雾谷**　每处矿井只分配一次有效价值，按各方到达成本给出争夺情景。相邻的窄路采样点可能是同一个山口，数量不能直接代表独立关口。还要封闭候选路段，观察对到达矿区和敌方的实际影响。

### 3. 山口检测需要检查漏报和多报

Luke Perkins，2010，[Terrain Analysis in Real-Time Strategy Games，AIIDE 原文](https://cdn.aaai.org/ojs/12405/12405-52-15933-1-2-20201228.pdf)。以障碍几何和 Voronoi 图分解区域、检测窄口，在 48 张竞技图上试运行。论文表 1 对其中 6 图与 7 名参与者的多数意见进行比较。按表逐行相加，112 处一致、32 处算法额外标出、4 处漏掉。以人工多数为参照，召回率约 96.6%，精确率约 77.8%。适用于在静态平面中寻找候选瓶颈。人工共识并非唯一真值，表 1 不能代表全部 48 图，更未区分桥上桥下。

**用于雾谷**　分兵种验证通路，区分可过单兵和可过装甲车的宽度。用封路后的替代路径及绕行成本判断控制力。不得将该论文的召回率用作雾谷的准确度。

### 4. 看图时觉得公平，与对局结果需要分开验证

Julian Togelius、Mike Preuss、Nicola Beume、Simon Wessing、Johan Hagelbäck、Georgios N. Yannakakis、Corrado Grappiolo，2013，[Controllable Procedural Map Generation via Multiobjective Evolution，作者全文](https://yannakakis.net/wp-content/uploads/2013/04/GPEM2013.pdf)，[期刊条目](https://doi.org/10.1007/s10710-012-9174-5)。研究比较两种地图表示，并向 147 名参与者随机排序展示相同的 10 张地图。第 9 节表 5 中，资源公平与咽喉感知在地图间有所差异，但其评分和问卷的秩相关检验分别为 p=0.1022 和 p=0.1715，按 0.05 水准均未达显著。适用于审查设计指标与玩家感受之间的关系。调查仅看图片，且地图为一次搜索中的极端样本。

**用于雾谷**　地图结构指标、AI 换边对局和真人体验分别报告。对同一张图交换两套 AI 策略，保留超时、无外矿投产和同一位置连胜。多次重复完全相同的确定性对局只能核对复现性。

## 评审口径

- 基础合法性由真实地基、主道及第一座可施工外矿决定。平均资源差下降不能掩盖单张断图。
- 同时比较最慢方投产、双方回本差和经济节奏。把各方都推迟到同一时刻也能得到零差值。
- 比较一至三名工人，并单列 AI 根据总部距离限制派工人数的情形。比较双方分担与近方独占公共矿两种假设。
- 高地使用相对高差、坡向和真实可见面积。开阔基地比较受敌方向与可施工空间。多人图额外考虑第三方对矿区的到达成本。
- 同时复核可见格、历史记忆、侦察专长、运动中缓存失效与整帧成本。模拟层观察耗时和玩家窗口帧率分别记录。
