# 版本、渠道及存放位置

|版本|状态|源码与运行入口|已知边界|
|---|---|---|---|
|Three.js 历史原型|Prototype|本机 code/、启动河谷战区.cmd|浏览器独立运行，历史来源未审完，不入新仓库|
|Unity 历史专项|历史测试|本机 Unity/Builds 下 ArtLab、Camps、Garrison、RTS、Rules、Stability、Windows|分别保留。早期源码未逐版提交，不能承诺精确还原各版|
|Balance-1.2|原正式数值基线|本机 Unity/Builds/Balance 与启动雾谷人机对战.cmd|双阵营。该状态只表示原项目数值基准|
|Field|同数值的视觉及记录交付|本机 Unity/Builds/Field、启动雾谷战区对局记录.cmd|FVR1，原记录路径和新项目分开|
|Strategy-1.0|Alpha，本机可玩|新 Git 基线 7d85295，原 UnityStrategy/Builds/Strategy 和启动雾谷多方争夺.cmd|新建设定、六方对局与 FVR2。时长、僵局和防空有边界|
|Strategy-1.0 工程重整|同一 Alpha|程序集变更 e291514。独立 Windows 包在本机 releases/ 下。包内 manifest.json 记录实际检出提交、引擎、文件哈希和入口|无玩法调整。四个补充文件与公开分发条件待核实|
|Strategy-1.0 多 Agent 解耦|同一 Alpha，仅限本地|美术基线 70a069e，构建代码 fe8c8f1，完整包 `releases/Fogvale-Parallel-fe8c8f1-Win64.zip`|[构建、实机与当前限制](../iterations/PARALLEL.md)，四项离线输入继续隔离|

版本保留方案为 **Prototype → Alpha → Beta → Release Candidate → Stable Release**。后三级均未宣告。进入 Beta 前应有核心规则与对局稳定证据。候选包需固定版本、干净检出、授权确认、升级与回退验证，正式发行还需明确批准。已有 origin。本轮仅在本地验收，未推送或创建发布。

### 边界和追溯

源码、工具与文档随 Git 保存。研发素材原件、旧版本、历史日志留本机。每次构建使用独立检出和新输出名。保持 Unity 数据目录、Mono、引擎 DLL、许可与 EXE 在一起，排除调试备份树。README 说明启动方法。Windows 包仅用于本机，在完成授权审查及用户指定渠道前不得公开上传。旧版本没有 Git 记录的部分保留实物，不补造提交。

[恢复构建](../engineering/README.md) · [入库审查](REPOSITORY.md) · [当前限制](../iterations/STRATEGY.md) · [变更](../../CHANGELOG.md)
