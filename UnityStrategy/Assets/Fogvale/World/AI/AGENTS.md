# 指挥决策 · World/AI

本层由 ai 负责，子目录另有指南时按子目录执行。先读根目录 AGENTS.md 与 docs/architecture/DOMAINS.md 的对应契约。

只能读 FactionView 并通过 FactionOrders 提交请求。不可访问隐藏对象与玩家状态。

从仓库根运行 ./tools/parallel/domain.ps1 -Domain ai，以 -Editor 指定已锁定编辑器。禁止改动其他工作树与共享资产。接口变更交集成负责人更新 API 锁、依赖图和回归。
