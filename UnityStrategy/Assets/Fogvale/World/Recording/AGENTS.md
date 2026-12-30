# 记录与持久化

由 integration 维护。仅观察模拟已经产生的值。历史 FVR2 有符号字段只在编解码边界转换，禁止用于业务分派。保持 Tick、双精度轨迹及事件关联。严禁让磁盘结果参与下一步决策。

先看 docs/engineering/RECORDS.md。执行 python -B tools/unity/strategy/fvr2_test.py 和完整对局 audit.ps1，核对命令、矿石与最终快照。变更格式必须同步读端、样例兼容性和版本说明。
