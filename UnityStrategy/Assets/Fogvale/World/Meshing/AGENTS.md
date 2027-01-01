# 画面 · World/Meshing

本层由 presentation 负责，子目录另有指南时按子目录执行。先读根目录 AGENTS.md 与 docs/architecture/DOMAINS.md 的对应契约。

只读观察结果。显示层不提交模拟写入。保留材质、块状几何、Prefab 与资源 GUID。

耕地按独立顶面与土层侧壁出网格。合面不能越过耕地边界，远景简化不能改田块标高。天然落差与相邻方块被挖掉后都要检查侧面的专用标识。挖掉原表土后不得把耕层贴到坑底。网格标识只用于显示，不能写入 Block 或索引原材质图集。

从仓库根运行 ./tools/parallel/domain.ps1 -Domain presentation，以 -Editor 指定已锁定编辑器。禁止改动其他工作树与共享资产。接口变更交集成负责人更新 API 锁、依赖图和回归。
