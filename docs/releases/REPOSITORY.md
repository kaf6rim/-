# 本地仓库审查与排除依据

**当前状态**　已有本地历史和 GitHub origin。新增并行治理脚本、分域指南与本地工作树。`.parallel/`、验收日志、离线补充包及 Windows 产物留在本机。见[现行验收](../iterations/PARALLEL.md)。

**首次整理时的范围**　工作区原根目录、两个 Unity 工程与浏览器原型均没有可接续的本地 Git 历史。新建 main，未设置远程。首个提交保留分程序集之前的可恢复 Alpha，后续按边界、工具与资料分批提交。不导入未经审查的历史对话和个人日志。不附加项目开源许可证。

## 纳入与排除

|位置|处理方式和原因|
|---|---|
|UnityStrategy/Assets|游戏源码、编辑器检查、运行探针、场景、材质、必要资源、.meta 及标识入库。四个待核文件由[本地清单](../art/LOCAL_ONLY.txt)逐项隔离，摘要与元数据保留|
|UnityStrategy/Packages、ProjectSettings|只纳入包声明、锁与项目设置。正式运行不读取旧版工程。恢复还需同版 Unity、包源或本机包缓存|
|tools、docs、根目录|只放行现行脚本、记录解析器及格式、治理工具、分层文档、协作指南、变更与启动脚本。源码表和依赖图能从本机补充材料恢复后重建|
|Unity、code、旧命令、旧 tools、根目录旧指南和原 docs 单页|保留本地，不重复上传旧源码、引擎副本和未复核素材。按[历史入口](../README.md)追溯|
|Library、Temp、Obj、UserSettings、Logs、.vs、.idea|编辑器再生成或属于个人工作环境。只在当前电脑保留|
|Builds、releases、local-archive|运行文件、打包归档、受限输入独立于 Git。不能通过 LFS 绕开授权|
|reports、instruction、images、docs/archive、.answers_preview|有原始对局、未经审查的个人资料、备份、临时截图和输出。保留原路径，本库采用脱敏摘要|
|密钥、证书、.env、个人存档|禁止加入。每次提交前检查暂存区和历史对象，人工审阅命中项|

[忽略规则](../../.gitignore)按[官方 Unity 模板](https://github.com/github/gitignore/blob/main/Unity.gitignore)调整到嵌套工程，采用受控根目录。未使用全盘删除清理。文本默认 LF，CMD 为 CRLF，二进制不转换。归档内模型与本地包恢复标准见[第三方审查](../../THIRD_PARTY.md)。

## 大小与安全

仓库内容由 [review.py](../../tools/governance/review.py) 从 Git 索引与所有可达历史读取。执行后本机 `reports/governance/tracked.csv` 列每个路径、字节与 SHA-256，`review.json` 记录总数、最大对象、命中类别及需要手查的署名文件。这些证据保存在仓库外的忽略目录，避免把清单自己的摘要写进清单。凭据规则覆盖常见令牌、私钥头、账号口令赋值、路径和部分手机号格式，不能排除编码、二进制内嵌或其他未知格式。许可原文中的公开署名保留。历史中不导入本机 Git 用户名和邮箱。

本项目采用 10 MiB 作为入库人工复核阈值。当前没有需要 LFS 的受审文件。GitHub 对超过 50 MiB 的常规 Git 文件提示，超过 100 MiB 时拦截，见[文件限制](https://docs.github.com/en/repositories/working-with-files/managing-large-files/about-large-files-on-github)。LFS 每个新版本都可能增加完整对象存储，拉取会消耗带宽。[官方计费说明](https://docs.github.com/en/billing/concepts/product-billing/git-lfs)列出的 Free、Pro 对应每月带宽和存储各 10 GiB，Team、Enterprise Cloud 为各 250 GiB。账户归属还未知，以接入时实际方案核对。仅在大型且必须版本化的授权源资产出现时评估 LFS。常规构建和记录仍在本地独立归档。
