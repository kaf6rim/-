# 集成与契约 · Testing

新窗口入口为 -fvMissionCheck，分组见 docs/engineering/MISSIONS.md。用输入事件点击实控件，预置场景必须注明。不得以旧版 -fvCommandCheck 代替新界面验收。

本层由 integration 负责，子目录另有指南时按子目录执行。先读根目录 AGENTS.md 与 docs/architecture/DOMAINS.md 的对应契约。

世界与客户端的根装配、公共标识、事件、规则、探针、共享资产及程序集声明由集成负责人串行处理。只改授权职责。

从仓库根运行 ./tools/governance/verify.ps1，以 -Editor 指定已锁定编辑器。禁止改动其他工作树与共享资产。接口变更交集成负责人更新 API 锁、依赖图和回归。
