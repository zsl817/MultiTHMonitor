using MultiTHMonitor.BLL.Interfaces;
using MultiTHMonitor.Core.Enums;

namespace MultiTHMonitor.BLL.Services
{
    /// <summary>
    /// 设备报警日志服务实现：复用系统日志表 Logs，不单独建表。
    /// 报警 = 「异常」等级日志，恢复 = 「正常」等级日志，来源统一为「设备报警」。
    /// </summary>
    public class AlarmLogService : IAlarmLogService
    {
        private readonly ILogService _logService;

        // 当前处于报警中的测点标记（键：模块号:测点），用于报警期间不重复写日志
        private readonly HashSet<string> _activeKeys = new(StringComparer.OrdinalIgnoreCase);
        private readonly object _sync = new();

        public AlarmLogService(ILogService logService)
        {
            _logService = logService;
        }

        /// <inheritdoc />
        public async Task AlarmAsync(int moduleNo, string stationName, string alarmItem,
            double value, double highLimit, double lowLimit, CancellationToken cancellationToken = default)
        {
            string key = $"{moduleNo}:{alarmItem}";
            lock (_sync)
            {
                // 同一测点持续报警只写一条，避免每秒采集刷屏
                if (!_activeKeys.Add(key)) return;
            }

            double hi = Math.Max(highLimit, lowLimit);
            double lo = Math.Min(highLimit, lowLimit);
            bool overHigh = value >= hi;
            string triggerSource = overHigh ? "高于高限" : "低于低限";
            double limit = overHigh ? hi : lo;
            string unit = alarmItem.Contains("温度") ? "℃" : "%";

            string message = $"{stationName}{alarmItem}异常：当前值 {value:0.0}{unit}，{triggerSource} {limit:0.0}{unit}";
            // 高、低限超限统一用「异常」等级作为状态码
            await _logService.WriteAsync(LogLevel.Exception, message, IAlarmLogService.Source).ConfigureAwait(false);
        }

        /// <inheritdoc />
        public async Task RecoverAsync(int moduleNo, string stationName, string alarmItem,
            double value, CancellationToken cancellationToken = default)
        {
            string key = $"{moduleNo}:{alarmItem}";
            lock (_sync)
            {
                // 之前不在报警中就不写恢复日志
                if (!_activeKeys.Remove(key)) return;
            }

            string unit = alarmItem.Contains("温度") ? "℃" : "%";
            string message = $"{stationName}{alarmItem}恢复正常：当前值 {value:0.0}{unit}";
            await _logService.WriteAsync(LogLevel.Normal, message, IAlarmLogService.Source).ConfigureAwait(false);
        }

        /// <inheritdoc />
        public bool IsActive(int moduleNo, string alarmItem)
        {
            lock (_sync)
            {
                return _activeKeys.Contains($"{moduleNo}:{alarmItem}");
            }
        }
    }
}
