# 雾谷战区 · 第二层美术规范

本轮冻结 Strategy 规则。沿用世界物件、施工地基、选中代理、视野和刚体动画。17 种单位，10 个建筑槽位各三档外观。Battery 的第一档表现低矮的反装甲炮，后续为重型阵地炮。角色保留单人、双人和三人编制。城市破坏只读已有障碍、道路、村庄和烧灼分布。风险包括误导可通行区域、建筑遮住入口、部件旋转错轴、敌情穿雾、远处涂装混色和重复绘制。

## 造型先行

首轮在 Blockbench 建模、重新打开、看四面并导出。先看顶视负形和侧面重心，再核对连接、活动空间和维护通道。近景保留切角、阶梯折线、实体舱框和真实开口。重叠面、悬空件、没有支撑的设备一律返修。正常镜头为正交半高 38、俯角 51.3°，单件近景按外廓自动取景。两个距离都观察，再判断能否用于对局。

- 战斗机用短梯形翼、双喷口和纵向座舱。货机用高翼四桨、上翘货舱和轮舱。侦察机保留双尾撑间的透空与前伸观察舱。重轰用长后掠翼、不等距吊舱与腹部舱门。
- 车辆先画轴距、载荷和观察位。装甲车低腰斜侧，运兵车留出整舱和后门，防空、护盾与伴随防护分别靠举炮、圆阵列和双侧翼区分。兵种用头部轮廓、携具、持械姿态和小组分工区分。
- 建筑用入口、作业动线和屋顶设备说明功能。结构保留同一套钢骨、混凝土勒脚和分缝板。街区使用同一檐线与窗距，按受损方向保留楼板、楼梯、钢筋、砖石和焦黑边界。
- 颜色按深石墨骨架、中明度灰绿或蓝灰外壳、麻布与暖灰混凝土、少量铜黄和冷玻璃分布。专用色带与识别牌使用同一图集格，只替换该格的阵营色。六方依次采用湖蓝、麦黄、丁香、叶绿、赤陶、象牙白。色块需要暗底衬托，避免整车换色。接缝、铆点、尘土和磨损画进像素图集，标牌单独分配 UV，可动件保留原有分组。
- 实物照片仅作观察。不得将照片、第三方模型网格或纹理拼入本批原作。素材恢复和本地评测限制沿用第三方清单。

## 从设计到可编辑工程

先打开[每类设计参考](REFERENCES.md)和[现行模型清单](workshop.csv)。先做顶视和侧影，再做相连的工作部件，最后分 UV、补像素细节。每件至少检查正面、侧面、顶面、斜视、近景和实际游戏相机。允许使用脚本在编辑器内构建轮廓、截面和重复零件，禁止直接用 Unity 运行时立方体代替交付资产。屋面、车体、旋翼等需要能单独选中。不要把一整件资产压平为不可改的三角网后交接。

本机验证使用 Blockbench Desktop 5.2.4、Node 24.14.0、PowerShell 7 和 Unity 6000.7.1f1。安装位置和本次运行目录记在本机进度页。可移植配置使用 `FOGVALE_BLOCKBENCH` 指向 Blockbench.exe，`FOGVALE_EDITOR` 指向 Unity 的 Editor 目录。先完成[旧素材本机恢复](README.md)。

- 运行脚本位于 `tools/unity/strategy/atelier/`。启动器 `blockbench.ps1` 只新建临时用户目录和本机回环调试端口。`drive.mjs` 用 Node 的 WebSocket 只连接该目录返回的桌面窗口，检查安装路径和初始化状态，将脚本送到编辑器。这个连接方式依赖桌面版 Electron。升级软件后先用一件小模型复查，关闭自动化会话后端口应退出。只对可信工程使用。无须安装 MCP 服务或常驻第三方插件。
- 编辑器里的建模使用 [Blockbench JavaScript API](https://www.blockbench.net/wiki/docs/plugin/)。`studio.js` 建立共享纹理、截面放样、斜梁、切角、分面和 UV。`air.js`、`vehicle.js`、`crew.js`、`post.js`、`ruins.js` 各自安排功能结构。创建时使用 `newProject('free')`、`Group`、`Mesh`、`MeshFace`、`Texture`，由 `Codecs.project.compile` 保存带嵌入位图的 Free 工程。
- 日常编辑直接在 Blockbench 打开 `UnityStrategy/ArtSource/<id>.bbmodel`，保留内嵌 Enamel.png 和关节名。允许编辑网格、移动支点、调整 UV。新立方体必须先转成网格并归入正确的刚体组。保存后使用默认导出。不同的贴图、嵌套组、组外网格或非网格元素会中止导出，先在源稿内修复。**默认导出不覆盖源稿**。
- `-Rebuild` 只用于明确从脚本重新生成选定的源稿。会将原件备份为本次输出目录下的 `*.before.bbmodel` 并覆盖该源稿。手工修改未同步至脚本时请保持默认导出。添加新编号还要更新 `catalog.mjs`。共享图集变化应单独迁移全部工程并复审，不能靠单件改图绕过一致性检查。
- `export.js` 在软件中重新载入保存的工程，用 `Preview` 的实际渲染器和 `Canvas.withoutGizmos` 输出 1600 × 400 四视图，依次为正、侧、顶、斜。再读取打开后的网格位置、法线、UV、三角索引和支点。四视图与输出报告在 `reports/atelier/blockbench-<时间>/`。不要分发临时浏览器配置。

从项目根运行，先按模型名只导一件。需要全部重导时用 `-Models all`。这是读取 69 份已存工程的命令。

```powershell
./tools/unity/strategy/atelier/blockbench.ps1 -Models fighter
./tools/unity/strategy/atelier/blockbench.ps1 -Models 'tank,dozer'
./tools/unity/strategy/atelier/blockbench.ps1 -Models all
```

## 层级、坐标与动画

保留现有键名和动画层级。一个工程对应一个根对象。根下为平级刚体 Group，组内为可命名、逐面编辑的 Mesh。除去实际转动和位移的关节，固定结构留在 `body`。同组的网格只在导出时合并。建筑、城市和地面小件的原点为地面中心，固定组原点为零。机头与车头沿 +Z，Y 向上，8 个建模单位对应游戏 1 米。导入器翻转 X 和法线 X 并保留三角索引，将手性转换集中在一处。

|角色|保留的命名与动画|检查重点|
|---|---|---|
|航空|主体下分机身、翼面、座舱、尾翼、设备等 Mesh。运输机四个、侦察机两个 `propeller*` 组|桨轴穿过发动机中心，旋转平面不碰机翼。喷气机没有桨组|
|轮式与履带|主体、`turret`、`wheelL*` / `wheelR*`、`tread`、`blade` 按用途组合|炮塔与炮身同转，正 Z 轴侧的车轮有转向。履带图案滚动，推铲按已有工作状态起落|
|人员|每人单独编号，从 0 起。躯干、背包归 `body`，其余为 `headcontrolN`、`armN`、`legleftN`、`legrightN`|手持设备随手臂组，脚落点沿用旧地面采样，单人、双人、三人分别检查。无新增骨骼动画依赖|
|建筑|原枚举名加外观档 1、2、3。组内区分围护、屋面、操作位与设备|1–2 级、3–4 级及其后沿用 `TrialRules.Stage`。地基另从模拟的真实地形构造。设施没有新的射击或生产逻辑|
|环境|原障碍映射到 `city_*`、`ruin_*`，低矮附属件为 `street_*`|变化由种子、街道方向和受损侧决定。窗洞、断口与暴露楼层属于美术。不能由观察到的洞口推断可进屋|

## 材质和识别

共享贴图在 `Assets/Fogvale/Art/Workshop/Enamel.png`。256 × 256 像素，8 × 8 格，每格 32 × 32。常规面每米约 16 像素，面内缩边，单次采样区域按 5–30 像素限制。点采样、无压缩、开启多级纹理，着色器约束采样边界。钢板边沿与铆点、迷彩和灰尘进入纹理，进气口、轮缘、楼梯、支撑需要实际体积。金属轮廓用明暗切面和窄高光，织物减反差，墙面用砂粒及砖缝，烧蚀处压低明度。

唯一色板为 `View/Presentation/Livery.cs`，按阵营编号读取。湖蓝 `#5EBFD7`、麦黄 `#EEBC4F`、丁香 `#BC93DB`、叶绿 `#93C16F`、赤陶 `#D87259`、象牙 `#ECE9D3`。当前共六席。扩展时先增加色板，避免按现有取模逻辑重复。第一格 team 通过材质属性块 `_Mark` 替换。飞机用翼端和尾带、坦克和车辆用顶板和侧牌、步兵用盔顶和臂章、建筑用旗帜和屋顶色带。保留各自的基础涂装。生命条和地图调用相同色板，选中态保留白色。

## Unity 正式接入

导出落在 `UnityStrategy/Assets/Fogvale/Art/Workshop/<id>.fvmesh`。小端格式依次为四字节 FV02、单字节刚体数，每组为单字节 ASCII 名长、组名、三个 float 支点、uint32 顶点数。每三个顶点组成三角形，每顶点八个 float 对应组内坐标、法线与 UV。工程保留原始多边形，导出文件专供 Unity。

打开 UnityStrategy 等待导入，在菜单 `Fogvale / Refresh Blockbench prefabs` 刷新。也可用下节的构建入口自动刷新。导入器 `Editor/Workshop.cs` 建立网格子资产，绑定 `Fogvale/Workshop` 和 Enamel.mat，保存到 `Assets/Fogvale/Resources/Workshop/<id>.prefab`。保留所有 .meta 与 GUID，勿手改自动生成的 Prefab。构建检查覆盖源网格、材质、枢轴、人员和桨组、占地及碰撞器。缺少正式模型时报错。

- 对局入口由 `BattleView` 选择 Prefab，`ArmyView` 把关节接到旧动画。建设和升级由 `GarrisonView`、`FortGallery` 使用同一外观，地基、战术选取代理和效果仍由原模块负责。
- `Scenery` 按既有地块和朝向匹配立面。保留旧聚落分布。旧路、焦痕、弹坑来自模拟，`StreetPlan` 生成路口与断路缘的表现。`FieldStyle` 和 `FieldSoil.hlsl` 仅绘制旧铺装，不向地图登记道路。路旁低矮碎片避开保护区、水面和高差，在可见施工区退让。新模型不挂 Collider。静态遗迹按已探索范围显示，记忆区降亮，新增单位仍须通过原可见性判断。
- `units.bin` 等四项受限输入仍按[第三方清单](../../THIRD_PARTY.md)管理。原植被等继续依赖旧包。Blockbench 只参与制作，播放器运行时无须安装。照片不随工程或 Demo 提供。未授权公开分发。

## 验收与复现

每次使用新的输出名。下列例子中的 `ArtNext` 为未用构建名，图册命令的第一个位置参数替换为本次 Blockbench 输出目录名。导入刷新后重建清单。校验模式不会更改清单。

```powershell
./tools/unity/strategy/atelier/proof.ps1 -Pass ArtNext
./tools/unity/strategy/atelier/proof.ps1 -Pass ArtNext -RunOnly -Seed 7
node tools/unity/strategy/atelier/catalog.mjs
node tools/unity/strategy/atelier/catalog.mjs --check
./tools/unity/strategy/player.ps1 -Build ArtNext -Output reports/atelier/ArtNext-play -Land plains -Seed 38 -Opponents 2 -Limit 2850 -Autoplay
./tools/unity/strategy/audit.ps1 reports/atelier/ArtNext-play
node tools/unity/strategy/atelier/gallery.mjs blockbench-YYYYMMDD-HHMMSS-fff ArtNext ArtNext
./tools/governance/verify.ps1
```

先逐项看四视图，再在 Windows 客户端用标准画质检查原尺寸 1800 × 1080 的半高 38 对照、按外廓取景的近照以及两张地图。近照单独使用 29° 俯角。检查主体比例、支承和开口、纹理接缝、活动余量、顶面轮廓和标识。把四机并排与六方色板同屏。在正常视距检查兵种、车种和设施的可区分程度。在聚落分别检查街道、坍塌方向、植被、战损与空地之间的过渡。发现问题退回对应源稿或表现层并重新导出。轮廓雷同、部件漂浮、近景仅靠贴图暗示结构、阵营盖住底色或街区均匀撒料均不得验收。

`Testing/ArtProof.cs` 只响应 `-fvArtProof` 参数。单件图用隔离层。四机飞越是场景内摆拍，街区使用静态地形对照。另用实际客户端自动对战核对运行和 FVR2，不能将脚本回放当作真人体验。单件图册不能单独证明每种动画都在实战触发。当前批次与已知限制见[验收记录](../iterations/ART_WORKSHOP.md)。
