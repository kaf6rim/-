# 战斗结算 · World/Combat

开局增益查询 ICombatField.HomeField。直接火力按发射时两端判定，临时生命与设施减伤按受击时刻结算。不要放大对楼和高爆伤害。复测 contracts 的 opening-grid、grid-volley 和 rig 的早晚两次相同进攻。

有任务的部队由调度器决定接近位置，开火前仍由火控检查视野、距离和射界。空点打击限定已核验的高爆任务，更新时跑 mission-fire 以及 rig 和 strike。

本层由 combat 负责，子目录另有指南时按子目录执行。先读根目录 AGENTS.md 与 docs/architecture/DOMAINS.md 的对应契约。

只通过 ICombatField 请求后续处理。全吸收不得触发停工。

从仓库根运行 ./tools/parallel/domain.ps1 -Domain combat，以 -Editor 指定已锁定编辑器。禁止改动其他工作树与共享资产。接口变更交集成负责人更新 API 锁、依赖图和回归。
