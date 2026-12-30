# 第三方依赖与素材来源

本文件登记本地项目中的授权证据和待核实事项。项目方尚未指定整个项目的开源许可证。本次只准备本地版本库，未进行公开发行许可审定。下列条款分别对应特定文件或素材，不能推及整个工程。

活跃工程为 `UnityStrategy/`。查看[素材分区与恢复](docs/art/README.md)、[逐文件清单](docs/art/inventory.csv)和[本地补充文件](docs/art/LOCAL_ONLY.txt)。这里列出的上游链接来自已有声明与来源锁，核查以本机文件和哈希为依据，没有重新向作者确认权利。

## 本轮独立建模

`UnityStrategy/ArtSource` 的 Free 工程、`Art/Workshop` 下的网格和 Enamel 图集，以及 `Resources/Workshop` 下的对应 Prefab 使用本项目脚本在 Blockbench Desktop 5.2.4 和 Unity 中制作。未在本批模型中嵌入外部照片、成品网格或贴图。参考页逐类记录在 `docs/art/REFERENCES.md`，制作及校验方法见[美术入口](docs/art/README.md)。外部照片仅供研究，没有取得打包或转授权许可。软件安装包和调试用户目录不随工程提供。此项记录不改变旧素材包的限制和整个项目的授权状态。

## Unity 与代码

| 内容 | 来源、版本及本地证据 | 当前使用与边界 |
|---|---|---|
| Unity | [项目编辑器版本](UnityStrategy/ProjectSettings/ProjectVersion.txt) 为 6000.7.1f1。[直接依赖](UnityStrategy/Packages/manifest.json)和[完整依赖锁](UnityStrategy/Packages/packages-lock.json)保留在仓库 | SDK、编辑器、许可证凭据、安装目录、包缓存和播放器构建产物不随源码提交。首次还原需要相应 Unity 安装、Windows 构建支持和依赖包来源或已有缓存。 |
| Unity Package Manager | Burst 2.0.0、Collections 6.7.0、Input System 6.7.0、Universal RP 17.7.0，以及 Particle System、IMGUI、Image Conversion、Screen Capture 模块 1.0.0 | 锁文件中 23 项为 builtin，2 项来自 Unity 注册表，分别为 Mono.Cecil 1.11.6 与 Searcher 4.9.5。未发现 file、Git 或本机绝对路径包引用。各包条款以安装版本自己的许可证为准，未将包源复制到仓库。 |
| Luanti 地形 | [上游修订](https://github.com/luanti-org/luanti/tree/b9f2853b39cef24b8c10b419a831c2819728486d)，[来源及校验值](UnityStrategy/Assets/StreamingAssets/Notices/macro-source-lock.json)，[移植代码及署名](UnityStrategy/Assets/Fogvale/World/Generation/LuantiTerrain.cs)，[LGPL 2.1 正文](docs/art/licenses/luanti-terrain-COPYING.LESSER) | C# 移植源文件标注 LGPL-2.1-or-later。涉及 Carpathian、Valleys、V7 地形的部分算法。保留署名、修订、移植说明、可读源码及许可。公开分发播放器前单独复核实际链接方式、修改源与替换机制。 |
| Luanti 噪声与 deepslate | [Noise.cs](UnityStrategy/Assets/Fogvale/World/Terrain/Noise.cs) 标注 Luanti 噪声 [BSD-2-Clause](UnityStrategy/Assets/StreamingAssets/Notices/luanti-noise-LICENSE.txt) 和 deepslate 0.24.0 [MIT](UnityStrategy/Assets/StreamingAssets/Notices/deepslate-LICENSE.txt) | 布局使用位置随机数流。来源锁登记 deepslate 修订 `d118942f87b8128333392ff88805b07c49579b8e`。 |
| 地表混合算法 | [Morten S. Mikkelsen 的 hextiling.h](https://github.com/mmikk/hextile-demo/blob/43c3ed7e18e1e4539fa9323f72d5e2a65147ebb3/hextile-demo/hextiling.h)，[MIT 正文](UnityStrategy/Assets/StreamingAssets/Units/HEX-LICENSE.txt) | [FieldSoil.hlsl](UnityStrategy/Assets/Fogvale/Art/FieldSoil.hlsl) 移植三角网格与亮度权重，保留 2022 mmikk 署名。 |

## 素材

| 分组 | 来源与证据 | 本地处理 |
|---|---|---|
| ATLAS | [VoxeLibre 修订及媒体条款](https://github.com/VoxeLibre/VoxeLibre/blob/4492ce6ff8d856daa4567abe2ea689f4e7a39842/LEGAL.md)，Pixel Perfection 作者 Hugh “XSSheep” Rutland，适配与补充由 MysticTempest 和 VoxeLibre 贡献者提供。[地表清单](UnityStrategy/Assets/StreamingAssets/Notices/manifest.json)、[工程材料声明](UnityStrategy/Assets/StreamingAssets/Notices/Engineering.txt) | 原记录为 [CC BY-SA 4.0](https://creativecommons.org/licenses/by-sa/4.0/)。地表和世界图集含着色、拼接及防渗边。木材、圆石和铁纹理与地表层打包为 TerrainTiles。保留素材的署名、许可链和改动说明。 |
| MEADOW | [Minetest Game 固定修订](https://github.com/luanti-org/minetest_game/tree/2617ea9081882955f16a98bb0298fab656e351eb)，[逐类作者及变更](UnityStrategy/Assets/StreamingAssets/Meadow/NOTICE.txt)，[默认材质许可](UnityStrategy/Assets/StreamingAssets/Meadow/default-license.txt)，[花卉许可](UnityStrategy/Assets/StreamingAssets/Meadow/flowers-license.txt) | 21 张 PNG 原样保留。烟雾图由 Ferk 提供，记录为 CC0 1.0。其余按随包声明为 [CC BY-SA 3.0](https://creativecommons.org/licenses/by-sa/3.0/)。运行时有重采样、调色、裁剪和透明度处理。 |
| SCOUT | John B. Marine / JohnM25 的 [Voxel Vehicle Starter Pack](https://opengameart.org/content/voxel-vehicle-starter-pack)，[随包说明](UnityStrategy/Assets/StreamingAssets/Units/NOTICE.txt) | 车辆调色板原样复制，运行时着色。上游登记 [CC BY 3.0](https://creativecommons.org/licenses/by/3.0/)。转换的车辆网格与其他模型混装在本地补充包中。 |
| SOIL 与 PAINT | [Poly Haven](https://polyhaven.com/license) 的 grass_ground、dirt、rock_ground、rock_ground_02、gravel_ground_01，[ShareTextures 迷彩 1](https://www.sharetextures.com/textures/fabric/camouflage-1) 和 [迷彩 2](https://www.sharetextures.com/textures/fabric/camouflage-2)，[ambientCG Painted Metal 006](https://ambientcg.com/view?id=PaintedMetal006) | 本地 `code/assets/art17/SOURCES.md`、`inputs.json` 和随包 Units 声明登记 CC0。地表提取 5 层 32×32 亮度数据，涂装为缩放、分色和表面处理结果。原始素材输入索引在本机历史原型保存。 |
| LOCAL | [22i 人物媒体说明](UnityStrategy/Assets/StreamingAssets/Units/model-license.txt)、[GPLv3 正文](UnityStrategy/Assets/StreamingAssets/Units/GPL-3.txt)、[作者列出的 Blender 来源](https://github.com/22i/minecraft-voxel-blender-models)、[转换说明](UnityStrategy/Assets/StreamingAssets/Units/NOTICE.txt) | 模型登记 GPLv3，混合包还含 CC BY-SA 4.0 村庄结构、CC BY-SA 3.0 树木和 CC BY 3.0 车辆。B3D、GLB、混合网格和角色贴图保留在本机。详见[隔离原因](docs/art/README.md)。 |
| PROJECT 与 GENERATED | 项目场景、材质设置、渲染配置及历史导出。FieldIcons 来自原型 HUD 矢量图标，Summit 来自既有固定场景数据，导出逻辑为本机 `tools/unity/rts-assets.mjs` | 包含 Unity 项目配置和序列化引用。新建筑、遗迹等由程序构造。保留已有资源依赖，不将这些文件统一声明为自有或可自由分发。 |

## 历史原型与来源边界

原型 `code/` 和此前的 `Unity/` 工程留在原机，不纳入当前源码库。原型的 `package.json` 标注 private，`package-lock.json` 记录 Three.js 0.182.0、deepslate 0.24.0、assimpjs 0.0.10、esbuild 0.25.12、pngjs 7.0.0 为 MIT，Playwright 1.66.0 为 Apache-2.0。素材库另列 Assimp 为 BSD-3-Clause。这是历史工具链登记，正常打开已恢复的 Unity 工程无需在原型执行 npm 安装。

原型的 `CREDITS.txt`、`assets/library/NOTICE.txt`、`assets/library/manifest.json`、`assets/library/sources/` 和 `assets/art17/` 保留本地溯源。历史 CombinedAssault Humvee 的 `code/assets/humvee.glb`、`humvee.png` 与 `CombinedAssault-ASSETS.md` 独立存放，未从仓库整体许可证推断模型分发权。旧生成图集仅保留历史来源记录。现役模型引用、许可清单和比对结果均未显示这两组旧素材被用作当前 Unity 输入。

部分上游说明使用原型目录相对路径。这里保留原文，并标明原型资料实际留存位置。任何公开源码、外发补充包或发布含素材播放器的决定，都需要分别核对依赖、素材、衍生件和分发形式。本清单没有授予新的使用权。
