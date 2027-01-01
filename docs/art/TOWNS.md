# 雾谷战区 · 河谷聚落与树形

## 场景如何长出来

读图先看受损最重的广场与主街，再看水厂、炮位、侧街，最后检视地块后侧怎样退回草坡。森林看树冠的空隙和负重枝。远景也要分得开树种。使用原有军用车辆残骸、旧街建筑、路缘、碎石、焦土与新资产组合。

地图生成负责落位和占地。正式战略地图在营地、桥线、矿区与旧弹坑之后评分选镇心。平缓台地、水岸、已有道路和桥头加分，避开出生区、密林与边界。以可达镇心为起点，沿实地高差连接街路。临路一端集中厂房、锻造和仓储，另一端安排排屋、商廊，最外围留给小屋、谷仓与田块。非战略演示保留旧布置。沿用 Valley 与 Workshop 的现有模型及材质。

- 避开已占地块、工程、预留通道和水面。砖石勒脚能跨一个高度差，坦克残骸须同层落地。高差过大、没有入口或通路穿过自身时跳过。低洼水域与峭壁保留天然断口。没有为盖楼削平整片山坡。
- 沿水线反向勘测岸地。检查泵房前方 4 至 13 格内有水、背后有连续干地，合适时从背面向内陆延伸到 21 格外的镇心。普通镇区也会检查附近水岸。桥头和隧道口按干燥、逐格可通的条件接路。只有狭窄天然山脊两侧都有平缓出口，工程试算、工人与车辆通行检查全部通过，才布置隧道。
- 广场只在与中心同高的地块铺开，十字路口留出过路空间。临街住宅与商铺逐渐过渡到棚屋、残墙、院坪、林缘。按同一方向估算受损侧，压低楼层，露出内构，让断梁、焦痕和瓦砾延及外墙。旧炮台、烧毁坦克与水塔按种子和地形选址。
- 体量较大的楼、井池、炮台与车辆复用世界的 Barrier。道路只写原有表面图，不提供移动加速。玩家、AI、射线与施工沿用同一套判定。新落位会改变局部阻挡、树根分布和实际绕行，同种子不能与旧版逐步对局等同比较。不要在画面层另外生成实体障碍。
- 画面层 Scenery 在初始化时按原生林密度、水岸、高度、坐标及种子选择树冠和方向。沿用原有树根、倒伏转轴、清除阶段与各方记忆。StreetPlan 布置低矮碎料、破院坪等细节。外围保留旧路面和草地材质，内街使用破损铺装。

## 公用设施和耕作带

临街配电端优先靠近水厂与工业负荷。两座格构塔和一座变电站须整组成立，站场有工人可通行的维护支路。三跨每跨三根带垂度的导线，瓷串和导线用同一个接点。路灯距实际道路最多 5 米，相互间距至少 11 米。旧溢流坝只选两岸稳固、两向有水、一侧有较宽水面的 5 至 11 米收窄段。坝、取水口、电网均为环境设施，不改变水位、经济和通行能力。按镇合批，工程覆盖时按本方所见更新。

先沿镇心连通的路网向郊外找可达地，再筛选田块。中心距水源按网格步数最多 58 米，避开工事、道路、深林、岩地和积水。沿每一行记录连续同高的可耕土，逐行校验整个矩形。**田内、田埂和接路田口的地面高差必须为零**。优先靠谷仓成组排列，大地块放不下时尝试天然小台地，最小 5×9 米。没有合适位置就保留原地形。

### 废弃农田

近景要能辨认早年耕作留下的行向。每块地的垄沟、翻耕带、田埂分别出面，垄脊在表面起伏 5.5 厘米，仅作美术细节。田坎和弹坑暴露的剖面有深色表土、中层泥土和浅色底土，不得露出草皮边。保留农田边界和四周一格的真实轮廓，远景简化也不能把台阶带回田里。

废弃程度按种子和绝对地格坐标分布。沿麦垄留少量成穗麦和折断的秆，夹杂缺苗、野草、零散野花。麦与草可以同格，翻耕地也有草丛侵入。近景丛数和远景地色共用同一分布，切镜头与区块重载不重新抽样。枯穗和杂草沿用现有持续烧毁规则。

实机复核须有正常指挥视角、低角度田坎与炮击前后同机位。地表深浅不能替代几何检查，网格测试另验天然边缘、炮坑侧壁和远近景。

## 地被与持续破坏

草甸由多尺度连续噪声、坡度、湿度与林冠调节高度和密度。浅岸长芦苇，超过 1.05 米的水下不生成地被。蕨类偏林下，灌木偏林缘和坡地，野花出现在开阔草甸。复用原有 0–20 层，追加麦穗、芦苇、灌丛和焦茬各两层。近景共用交叉面批次，远景由地表材质保留田块行向、裸土与烧痕。

现有爆炸在挖坑前按三维距离记录热量，同格累积至 255。低于 90 逐渐稀疏，90 至 179 残留焦茬，达到 180 清除地被。爆心、破坏边缘与完好地面应能区分。对局内持续，切镜头、卸载区块不会重置。每方只保存自己看到的结果，F5 原貌比较不展示对局烧痕。低矮植被、耕地和焦茬不注册碰撞体。

## 源稿与模型

本机为 Blockbench Desktop 5.2.4，沿用 [桌面脚本和验收流程](WORKSHOP.md)。工具目录为 tools/unity/strategy/atelier。此组与旧的 69 件 Workshop 分开，原模型不迁移。新目录内共 41 个 Free 工程，文件名都以 valley_ 开头。

|内容|模型及结构|
|---|---|
|住宅|tenement 与 breach 共享开间，分别露出阳台、断板、分户墙、楼梯。cottage 保留砖烟囱、单侧山墙与残瓦。|
|街市与厂区|arcade 的退进店面和骑楼，mill 的双排高侧窗、断架和传动轴，barn 的板门和残顶。|
|供水与公共空间|pump 的砖砌机房、取水管、阀轮与烟囱。tower 的交叉支撑、立管、水箱和检修梯。fountain 的破损干池。|
|外围|battery 的半开炮坑、承架与残炮，yard 的碎地坪与倒伏木栅。坦克、弹坑、烧毁汽车等沿用既有美术。|
|树林|oak 低分叉宽冠，birch 细白树干与疏垂枝，pine 偏冠长干，spruce 下垂轮生枝和尖梢，willow 在近水处保留长短不同的垂枝。每种 0、1、2 三形，后缀 L 是对应远景。|

树的两级网格共用枝条骨架与叶簇中心，通过不同采样间距生成外露叶面。刚体根固定为 body，网格按部件命名，可以在 Blockbench 中分别编辑。保留物件根部和 Unity 换轴约定。Valley 专用 256 像素嵌入图集沿用工业表面格，单独重绘叶色、白桦皮等格，点采样、Mipmap、无压缩。不要替换 Workshop 的同名贴图。

1. 直接编辑 UnityStrategy/ArtSource/Valley 下的工程。桌面自动化通过本机回环连接单独的 Blockbench 会话。启动器沿用 FOGVALE_BLOCKBENCH。只处理可信文件。
2. 默认打开保存的源稿复核、导出。传入 valley 处理整组，也可单独指定 valley_tower 或英文逗号分隔的同组名称。只有明确要按 valley.js 和 valleyTown.js 重建所选源稿时才加 -Rebuild。先备份手工编辑。
3. 由原 FV02 导入器导入 Art/Valley。Unity 菜单 Fogvale → Refresh Valley scenery 或批处理 Fogvale.Editor.ValleyStudio.Sync 更新 Resources/Valley。外廓、材质、根节点、引用或碰撞检查失败时停止处理，回源稿修正。保留既有 GUID。
4. 校对 [清单](valley.csv)。修改后先生成再检查。源稿、网格、贴图、Prefab 必须一起交接。

```powershell
./tools/unity/strategy/atelier/blockbench.ps1 -Models valley
node tools/unity/strategy/atelier/valleyCatalog.mjs
node tools/unity/strategy/atelier/valleyCatalog.mjs --check
node tools/unity/strategy/atelier/catalog.mjs --check
```

## 资料及边界

- 树冠、林地与独立树的形态差异参考 Woodland Trust [识别指南](https://www.woodlandtrust.org.uk/trees-woods-and-wildlife/british-trees/how-to-identify-trees)、[橡树](https://www.woodlandtrust.org.uk/trees-woods-and-wildlife/british-trees/a-z-of-british-trees/english-oak)、[银桦](https://www.woodlandtrust.org.uk/trees-woods-and-wildlife/british-trees/a-z-of-british-trees/silver-birch)、[白柳](https://www.woodlandtrust.org.uk/trees-woods-and-wildlife/british-trees/a-z-of-british-trees/white-willow)、[云杉](https://www.woodlandtrust.org.uk/trees-woods-and-wildlife/british-trees/a-z-of-british-trees/norway-spruce)及[风坡松树照片](https://woodsforthetrees.org/2023/06/19/life-history-of-a-scots-pine-tree/)。形态经过游戏尺度简化，物种选择是美术设计。
- 水厂、储水设施和炮位参考 Historic England 的 [Langford 泵房](https://historicengland.org.uk/education/schools-resources/educational-images/langford-pumping-station-hatfield-road-langford-essex-aa069241)、[公共供水设施图册](https://historicengland.org.uk/content/docs/education/explorer/teachers-kit-utilities-gas-electricity-water-pdf#page=29)与[炮台遗迹](https://historicengland.org.uk/research/results/reports/6355/HighDownTestSiteIsleofWight#page=47)。其他旧城的破损结构沿用[既有设计参考](REFERENCES.md)。
- 资料仅用于观察比例、结构和生境。没有把第三方照片、模型、游戏素材或纹理导入这批作品。分发仍受项目第三方清单与本机补充包限制。

## 验收

[山谷城镇 Windows 实测](../iterations/SETTLEMENTS.md)包含入口复查、同种子复现、五类地被、麦田重载、阵营隔离和新旧独立版帧耗时。

当前接入情况见[合并复核](../iterations/VALLEY_MERGE.md)。正式构建前的 Validate saved world 会同时检查原 Workshop 与 Valley。检查器逐件只读核对单个 body、网格与材质引用、外廓、贴图和额外碰撞体。失败时先检查对应文件与 GUID，禁止在验收中自动执行 Sync。完整回归的 valley 项使用同次 contracts 输出，并检查所有树根及相邻八格。湖岸规则更新后以当前种子实测为准。

在独立工作树先跑 terrain、Environment、contracts 和 presentation。使用新编译的 contracts 输出目录作为 valleyCheck.ps1 的 -Assemblies，另设 -Editor 和未占用的 -Output。检查同种子复现、地基、泵口朝向、坦克主路、工人矿道。再做独立全套回归和 Windows 运行。每次保留 Blockbench 正侧顶斜四面，不可用远景替代。对比同种子实际镜头，F5 已探索图另配实时图。要看缺水、坡地、低密度、边缘和桥头反例。相机或战雾遮挡时另取可见角度，不能修改正式视野机制。
