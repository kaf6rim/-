# 制度与配置 · Fogvale.Rules

**运行职责和输入输出**　根据设施键、强度或武器与装甲取出参数。缺键和未知枚举报错，生成表核对变化。

**状态归属**　规则源表与资格公式由规则维护者审核，余额和等级归实际对局。

**入口**　TrialRules.Buildings、Strength、DamageFactor、UnitSpec。跨域调用遵守[线程、事件与错误约定](../DOMAINS.md)。

**直接依赖**　Contracts。这里只列项目内程序集，完整边见[编译图](../CURRENT.md)。

**文件归属**　`integration` 负责 [World/Rules](../../../UnityStrategy/Assets/Fogvale/World/Rules/) 下本程序集的实现。子程序集独立归属。新增和修改仅限[所有权清单](../../../tools/parallel/owners.json)允许的实现与本域测试。未分配文件归集成负责人，禁止越权编辑其他工作树、公共签名、场景、资源配置或程序集定义。

**验证**　`./tools/parallel/smoke.ps1 -Case rules`。在工作树根执行，见[环境与集成](../../engineering/PARALLEL.md)。

**已知边界**　等级仍是有序档位，配置数组不能作为运行中可变状态。禁止直接改生成表。

[领域索引](README.md) · [本层指南](../../../UnityStrategy/Assets/Fogvale/World/Rules/AGENTS.md)
