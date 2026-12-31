# 地形与生成 · World/Environment

本层由 terrain 负责，子目录另有指南时按子目录执行。先读根目录 AGENTS.md 与 docs/architecture/DOMAINS.md 的对应契约。

河谷街区复核见 [合并记录](../../../../../docs/iterations/VALLEY_MERGE.md)。战略地图在种树前布置聚落，真实占地只登记一次。改动后用全套回归的 valley 项核对地基、泵站、道路、矿道和树根九格干燥。

地形修改必须走 VoxelWorld 通知链。出生点和桥线必须在真实通行面上复核。

从仓库根运行 ./tools/parallel/domain.ps1 -Domain terrain，以 -Editor 指定已锁定编辑器。禁止改动其他工作树与共享资产。接口变更交集成负责人更新 API 锁、依赖图和回归。
