# 桥梁、架空坡道与隧道洞门

画面按本方最后观察到的工程面生成。游戏内可编辑的参数化模型在 `UnityStrategy/Assets/Fogvale/View/Presentation/IndustrialWorks.cs`，使用既有建筑的金属、军绿、警示黄、青色信标和木石配色。网格由 `ChunkView.cs` 在区块装载和地形变化时更新，每个有工程装饰的区块共用一份网格和建筑涂装材质。`SurfaceMesh.cs` 保留实际桥面和斜面，原有木杆吊索已交给新网格管理。模拟、碰撞、工程费用和军事数值没有改动。

|[桥梁](engineering/bridge.png)|[架空坡道](engineering/ramp.png)|[洞门](engineering/bore.png)|
|---|---|---|
|![桥梁](engineering/bridge.png)|![架空坡道](engineering/ramp.png)|![隧道](engineering/bore.png)|

以上是从游戏几何导出的 Blender 检查图。检查坡道时从低侧观察底弦、斜撑和支墩之间的空隙。游戏内的涂装、雾和灯光跟随战场环境。

## 造型与观察

- 桥面按真实坡度布置伸缩缝、边缘标线、三角桁架、分段灯和钢梁。既有吊桥另外保留原勘测索线，桥塔、吊杆和绳段随对应桥面消失。现场新建桥梁采用模块桁架。
- 坡道按实际厚度和方向生成斜撑、底弦、防滑横条与低矮导向护肩。只有真实支墩所在格才出现护箍和角钢，未向下填充实体。多层坡只在最上方的完整表面显示标线。
- 洞门横梁位于实际顶面以上，立柱位于洞口两侧。水平开挖可能保留天然地板，施工记录没有专用空洞标识。仅采用已观察到的连续覆土通道、工程净高、相邻车道和开放端面来识别。斜向洞按实际隧道地板和顶面判断。不访问施工任务或隐藏地形。
- 无覆土、只穿一层岩壁、局部未完工以及被破坏到不再形成连续净空的通道可能没有洞门。人工凿出与工程隧道几何完全相同的洞也可能显示洞门，无法仅凭空洞几何区分施工来源。洞门没有单独的血量或挡路判定。

## 验证范围

[工程装饰代码](../../UnityStrategy/Assets/Fogvale/View/Presentation/IndustrialWorks.cs)在区块变化时生成顶点。地形的承重和穿越由[世界模型](../architecture/WORLD_MODEL.md)决定。Unity 场景引用、表现域和公共接口均已检查，见[集成验收](../iterations/INTEGRATION.md)。

`geometry.txt` 使用真实 Engineering.Plan 和地形修改、观察拷贝逻辑，测量实际装饰四边形和顶点。测试将 Unity 网格上传替换为读取顶点，并将零度欧拉旋转改为等价的单位四元数。四个 32×32 区块预热 30 次后取 100 次数据，耗时仅指生成顶点，排除 GPU 上传、实时渲染、其他系统和整帧开销。

| 样本 | 新增装饰四边形 | 检查内容 |
|---|---:|---|
| 21×5 格吊桥 | 2055 | 加入原吊索标记，横跨区块 |
| 断桥 | 1964 | 中间一排移除，无跨缺口吊索 |
| 失视、原貌、再次观察 | 2055、2055、1964 | 未观察时保持初始模型，再观察才更新 |
| 19×2 格战地桥 | 1204 | 反向沿 Z 轴施工 |
| 21×5 格单层石坡 | 1932 | 低端到高端保留架空段 |
| 21×12 格三层钢坡 | 4170 | 反向沿 Z 轴，多层结构 |
| 水平洞和斜洞 | 各 768 | 两端洞门，内部台阶没有多余门框 |
| 空图、整桥拆除、闭合通道、低矮开挖、单薄岩壁、露天挖方、球形弹坑 | 各 0 | 无残留或误生成装饰 |

## Blender 复核

[可编辑场景](../../UnityStrategy/ArtSource/Engineering/Engineering.blend)保存了吊桥、断桥、战地桥、架空坡道和洞门五个机位，使用 Blender 5.1.2 重新打开并核对过面数。工事装饰和工程面分网格保存。土岸、洞壁、灯光与相机仅用于布景。模型从游戏代码单向导出，修改场景不会反写游戏。

在项目根目录设置 FOGVALE_EDITOR，指向包含 Unity.exe 的目录。使用未占用的输出目录。第一行依赖 Unity 的 .NET SDK，检查实际顶点、断桥与记忆关系，失败会报错。第二行可选，需要装有 bpy 5.1.2 的独立 Python 环境，生成可编辑场景和五张图。只选定稿作为规范图。

~~~powershell
python -B tools/unity/strategy/atelier/engineering/export.py reports/engineering/check-01
python -B tools/unity/strategy/atelier/engineering/render.py reports/engineering/check-01
~~~

[几何检查代码](../../tools/unity/strategy/atelier/engineering/Probe.cs)使用测试世界，替换上传网格的步骤。修改生成代码后还应在正常相机检查区块接缝、破坏、重新侦察和高低差。
