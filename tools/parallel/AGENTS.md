# 并行工具

先读 [分支和权责](../../docs/engineering/PARALLEL.md)。每个领域只写自己的测试目录及清单授权文件。路径策略和 API 快照由集成负责人维护。修改检查器时运行 scope_test.py、assembly_test.py 和 api/verify.ps1 -Test。验证失败保留实际输出，禁止通过改锁、改政策或覆盖别树数据绕过失败。
