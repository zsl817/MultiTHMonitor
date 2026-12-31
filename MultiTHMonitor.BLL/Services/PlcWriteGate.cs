namespace MultiTHMonitor.BLL.Services;

/// <summary>
/// PLC 写操作串行闸门：底层 Modbus 传输层只保证「单帧」不被插队，
/// 而配方启用需要连续写 30+ 个寄存器，若与参数设置页的单点写入并发交错，
/// 会出现配方写了一半被手工限值覆盖的情况。应用层所有写 PLC 的操作统一经此闸门串行执行。
/// </summary>
public static class PlcWriteGate
{
    /// <summary>全局写闸门（进程内单 PLC 连接）。</summary>
    public static SemaphoreSlim Gate { get; } = new(1, 1);
}
