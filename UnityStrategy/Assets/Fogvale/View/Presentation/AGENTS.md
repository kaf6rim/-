# 画面 · View/Presentation

本层由 presentation 负责，子目录另有指南时按子目录执行。先读根目录 AGENTS.md 与 docs/architecture/DOMAINS.md 的对应契约。

[河谷模型规范](../../../../../docs/art/TOWNS.md)中每个树形必须有配对远景。保留 body 根部、倒伏转轴、阵营记忆和引擎外的世界碰撞。复查主镜头、远方战况栏与二者重叠时的取景。

只读观察结果。显示层不提交模拟写入。保留材质、块状几何、Prefab 与资源 GUID。

从仓库根运行 ./tools/parallel/domain.ps1 -Domain presentation，以 -Editor 指定已锁定编辑器。禁止改动其他工作树与共享资产。接口变更交集成负责人更新 API 锁、依赖图和回归。
