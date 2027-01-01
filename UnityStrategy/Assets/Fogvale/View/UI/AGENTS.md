# 输入与指挥 · View/UI

GridPanel 只读本方防区。波纹和标头复用 RulesDesk 命中与绘制流程，选址和圈选不截获。修改后加跑 grid 分组并检查正常视野下的衰退和熔断。

正常玩家入口是 MissionDesk、MissionPanels 与 MissionOrders。选区由本方观察投影，标签与射线点选须核对对象编号。无投弹能力应灰显并说明。复测 front、sites、strike 和旧版探针对照。

远方战况只读本方可见信息。复测收起、警报、滚动位置恢复、主镜头跳转和遮挡区点击。收起后保留受击提示，不再渲染小窗。见[合并复核](../../../../../docs/iterations/VALLEY_MERGE.md)。

本层由 ui 负责，子目录另有指南时按子目录执行。先读根目录 AGENTS.md 与 docs/architecture/DOMAINS.md 的对应契约。

调用合法命令，状态跟随会话重绑。禁止回写 HP、库存、路径与地形。

从仓库根运行 ./tools/parallel/domain.ps1 -Domain ui，以 -Editor 指定已锁定编辑器。禁止改动其他工作树与共享资产。接口变更交集成负责人更新 API 锁、依赖图和回归。
