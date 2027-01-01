# 美术资源与本地补充包

## 工事与交通

[桥梁、架空坡道和隧道](ENGINEERING.md)使用按实际工程面生成的网格。模型参数在 Unity 表现层维护，Blender 工程保留可编辑的复核场景。

## 河谷聚落与林地

本轮沿用已验收楼体、树木、单位与残骸。街区选址、供电走向、坝址、田垄和地表烧痕按[聚落与生态规范](TOWNS.md)复核。新增环境细节使用现有网格与图集接口。地图级改动要同时验收全图、正常 RTS 景别和炮击前后同机位。

镇心、街区、河岸水厂和五种树的制作与复验见[制作说明](TOWNS.md)、[资产清单](valley.csv)和[当前合并复核](../iterations/VALLEY_MERGE.md)。保留原 Workshop 图集和 69 件资产。Valley 单独导出与绑定，沿用世界碰撞和树木倒伏规则。

**协作基线**　沿用 Blockbench 5.2.4 的可编辑源稿和既有关节。默认重新打开源稿导出，只有明确要从脚本重建时才用 `-Rebuild`。逐项核对现实参考、轮廓、承重与功能部件、像素材质、阵营标识、四面和 Windows 实际远近景。保留四视图、导出模型、Prefab、六方对照和两张地图的证据。禁止用运行时基础方块或换色复制代替正式建模。不要改变占地、视野、数值或 AI。 本轮架构工作保留美术基线 `70a069e`。

新检出工程请**先恢复本机补充包，再打开 Unity 或构建**。仓库保留资源标识、来源记录和校验值，四个二进制文件另存本机。仅凭源码检出无法还原完整游戏。第三方代码、贴图和模型的来源见[第三方清单](../../THIRD_PARTY.md)。

## 指挥与地表

指挥台层次、色板、像素图标、按键时序、雾层和原生路面混合见同目录 `COMMAND.md`。验收要看实时林草、同机位道路与废城、拒绝反馈、混编受理和失视。原型分歧见 `docs/research/COMMAND_TRIAL.md`。

## 当前单位、设施与街区

制作入口在同目录的 `WORKSHOP.md`。逐类造型参考见 `REFERENCES.md`。工具生成的 `workshop.csv` 按编号核对 69 件源稿、导出网格、Prefab 和共享图集。当前轮次的对局、远近景、回放与限制见 `docs/iterations/ART_WORKSHOP.md`。本机软件路径及图册入口保存在本地进度页。

1. 用 Blockbench Desktop 5.2.4 打开 `UnityStrategy/ArtSource/<id>.bbmodel`。先留清晰外轮廓，再完善受力构件、工作面、可动关节及小面积识别区。正侧顶斜四面和实际相机都需复查。
2. `tools/unity/strategy/atelier/blockbench.ps1 -Models <id>` 读取保存的工程，在 Blockbench 重开检查后导出。默认保留手工编辑。切勿用脚本批量覆盖手工源稿。
3. 打开 UnityStrategy，使用 Fogvale 菜单刷新 Blockbench Prefab。将 `Art/Workshop` 的网格和贴图、`Resources/Workshop` 的 Prefab 和相应 .meta 一并保留。通过 `proof.ps1` 在未使用目录构建并实际运行。俯视形状雷同、缺少内部支撑或近景露出穿插都需返工。
4. 新增的街区外观沿用地图已有的村庄、道路、焦土和弹坑。任何表现资产都不能据此改变地图阻挡和通行。旧单位包仍参与初始化。下列恢复步骤继续适用。

## 新检出恢复

关闭 Unity，在仓库根目录执行以下命令。将示例文件名替换为保存在仓库外的本机 ZIP 路径。脚本使用 Python 3.9 及以上的标准库。

```powershell
python tools/governance/local_assets.py restore "本机补充包.zip"
python tools/governance/local_assets.py verify
```

[恢复工具](../../tools/governance/local_assets.py)依据[隔离路径](LOCAL_ONLY.txt)和[长度与 SHA-256](required.json)检查包内条目、文件内容及工作区已有副本，只补齐缺失文件。预期输出为 `Verified 4 local-only inputs`。校验失败时保留现场，检查包与检出版本是否匹配，不要自行更新清单或用占位模型顶替。四个文件对应的 `.meta` 随库保存，避免资源标识丢失。没有匹配补充包时暂停运行和出包。

## 资源分区

| 所在位置 | 用途与证据 | 保管方式 |
|---|---|---|
| `UnityStrategy/Assets/Fogvale/Art`、`Resources`、`Scenes` 等 | [场景设置](../../UnityStrategy/Assets/Fogvale/Editor/ProjectSetup.cs)使用地表、木材、铁和圆石纹理构造地表层，材质和场景保留 Unity 序列化引用 | 随项目及配套 `.meta` 保存。 |
| `UnityStrategy/Assets/StreamingAssets` | [地表表现](../../UnityStrategy/Assets/Fogvale/View/UI/FieldStyle.cs)读取土壤亮度数据，[植被表现](../../UnityStrategy/Assets/Fogvale/View/Presentation/Meadow.cs)装配植物贴图，[军队表现](../../UnityStrategy/Assets/Fogvale/View/Presentation/ArmyView.cs)读取网格和配套贴图 | 除下列四项外随库保存，含声明原文和许可。运行时文件缺失可能在构建完成后才于游戏初始化暴露。 |
| `UnityStrategy/Packages` | UPM 清单和锁文件与此前 Unity 工程逐字节一致 | 随库保存清单和锁文件。编辑器安装、缓存及本机授权不入库。 |
| `Unity/`、`code/` | 早期工程和原型，含上游模型、贴图及转换相关资料 | 仅本机保留。历史导出依赖原型，不能充当新检出的恢复手段。 |

## 单独保管的四项

四项均在 `UnityStrategy/Assets/StreamingAssets/Units/`。以下为本机证据与复核理由，未推定任何缺少记录的分发权利。

| 文件 | 使用位置 | 隔离原因 |
|---|---|---|
| `villager.b3d`、`villager.glb` | 角色模型和转换中间件。当前军队表现直接读取下述网格包 | [人物媒体说明](../../UnityStrategy/Assets/StreamingAssets/Units/model-license.txt)登记 22i 模型为 GPLv3，历史素材库登记 GPL-3.0-only。工程内未附对应 Blender 工程。公开分发前须核对来源版本、修改记录和可编辑来源。 |
| `units.bin` | 军队表现初始化时直接打开 | [网格说明](../../UnityStrategy/Assets/StreamingAssets/Units/NOTICE.txt)涉及人物以及其他许可的植被、房屋和车辆。转换链依赖本机原型，尚未核实混合包的完整来源交付方式。 |
| `personnel.engineer.png` | 网格包引用的角色贴图，运行时按名称读取 | 与历史素材库的 `textures/mobs_mc_villager_toolsmith.png` 内容一致。原型清单标记为 CC BY-SA 4.0，人物媒体说明列举了若干村民纹理但未单列该文件，需核实这张贴图的作者与具体条款。 |

## 改造前的比对基线

[逐文件清单](inventory.csv)登记改造前的基线的路径、分组、字节数、SHA-256 及与旧 Unity 同路径文件是否相同。统计对象是活跃工程 Assets 中排除 `.cs`、`.shader`、`.hlsl`、`.asmdef`、`.asmref`、`AGENTS.md`、`.meta` 后的 68 个文件，含声明、配置及四项本地文件。67 个与旧工程对应文件一致。唯一差异是场景 `World.unity` 中游戏组件的程序集名称从 `Assembly-CSharp` 更新为 `Fogvale.Client`。检查两份 Assets 中的文件和子目录未发现缺少配套 `.meta` 的情况。内容一致仅说明两份工程复用了相同文件。

[Luanti 地形 LGPL 正文](licenses/luanti-terrain-COPYING.LESSER)与原型所附文件及[运行时声明](../../UnityStrategy/Assets/StreamingAssets/Notices/luanti-terrain-COPYING.LESSER.txt)逐字节一致。后续换素材时应同时维护来源、改动说明和清单，单独核对本机补充包的版本与许可边界。
