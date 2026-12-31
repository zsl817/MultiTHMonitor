using MultiTHMonitor.Core.Enums;

namespace MultiTHMonitor.BLL.Interfaces;

/// <summary>
/// 设备报警日志服务：不单独建表，直接复用现有系统日志表 Logs，
/// 用日志等级（<see cref="LogLevel"/>）作为状态码区分设备状态：
/// 设备报警（温度/湿度高于高限或低于低限）统一写 <see cref="LogLevel.Exception"/>（异常），
/// 报警解除写 <see cref="LogLevel.Normal"/>（正常）；来源固定为「设备报警」。
/// </summary>
public interface IAlarmLogService
{
    /// <summary>设备报警来源标识（写入 Logs.Source）。</summary>
    const string Source = "设备报警";

    /// <summary>
    /// 记录设备报警：高限超限、低限超限状态码统一为「异常」（<see cref="LogLevel.Exception"/>）。
    /// 同一模块同一测点持续报警期间只写一条，不重复刷屏。
    /// </summary>
    Task AlarmAsync(int moduleNo, string stationName, string alarmItem,
        double value, double highLimit, double lowLimit, CancellationToken cancellationToken = default);

    /// <summary>记录设备报警恢复：状态码「正常」（<see cref="LogLevel.Normal"/>）。</summary>
    Task RecoverAsync(int moduleNo, string stationName, string alarmItem,
        double value, CancellationToken cancellationToken = default);

    /// <summary>查询指定测点当前是否处于报警状态（内存标记，仅用于去重与避免重复写恢复日志）。</summary>
    bool IsActive(int moduleNo, string alarmItem);
}
