using System.Collections.Concurrent;
using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using MultiTHMonitor.BLL.Interfaces;
using MultiTHMonitor.Core.Configs;
using MultiTHMonitor.Core.Entities;
using MultiTHMonitor.Core.Enums;
using MultiTHMonitor.Core.Models;
using MultiTHMonitor.DAL.Repositories;

namespace MultiTHMonitor.BLL.Services;

/// <summary>
/// 历史趋势服务实现：
/// <para>· 写入：订阅 <see cref="IModbusAcquisitionService.DataReceived"/>，按采样周期抽稀后入内存队列，
/// 由后台定时器批量事务写入 HistorySamples（采集线程不直接碰数据库）；</para>
/// <para>· 查询：按时间跨度自动选择分桶粒度做均值/极值聚合，读取 Logs 中「设备报警」记录解析为报警事件；</para>
/// <para>· 维护：定时清理超出保留期的历史采样；导出原始采样 CSV。</para>
/// </summary>
public sealed class HistoryService : IHistoryService
{
    /// <summary>内存缓冲队列上限（数据库长时间写入失败时保护内存，超出丢弃最旧数据）。</summary>
    private const int MaxQueueRows = 60_000;

    /// <summary>单次刷盘循环每批取出的最大行数。</summary>
    private const int FlushBatchSize = 2000;

    /// <summary>导出原始采样最大行数限制。</summary>
    private const int MaxExportRows = 600_000;

    private const string LogSource = "历史趋势";

    private static readonly Regex AlarmPattern = new(
        @"^(?<station>(?<no>\d+)#站点)(?<metric>温度|湿度)(?<kind>异常|恢复正常)：当前值\s*(?<value>-?\d+(?:\.\d+)?)",
        RegexOptions.Compiled);

    private static readonly Regex LimitPattern = new(
        @"(?<dir>高于高限|低于低限)\s*(?<limit>-?\d+(?:\.\d+)?)",
        RegexOptions.Compiled);

    private readonly IHistoryRepository _repository;
    private readonly IModbusAcquisitionService _acquisition;
    private readonly ILogService _logService;
    private readonly HistoryConfig _config;

    private readonly ConcurrentQueue<HistorySampleEntity> _queue = new();
    private readonly SemaphoreSlim _flushLock = new(1, 1);
    private readonly object _limitLock = new();
    private readonly Dictionary<int, HistoryStationLimit> _limits = new();

    private Timer? _flushTimer;
    private Timer? _cleanupTimer;
    private int _started;
    private int _disposed;
    private long _lastAlignedUnix;
    private DateTime _lastWriteErrorLogAt = DateTime.MinValue;

    public HistoryService(IHistoryRepository repository, IModbusAcquisitionService acquisition, ILogService logService)
    {
        _repository = repository;
        _acquisition = acquisition;
        _logService = logService;
        _config = AppConfiguration.History;
    }

    /// <inheritdoc />
    public int SampleIntervalSeconds => Math.Clamp(_config.SampleIntervalSeconds, 1, 3600);

    /// <inheritdoc />
    public int RetentionDays => Math.Clamp(_config.RetentionDays, 1, 3650);

    /// <summary>批量落盘周期（秒）。</summary>
    public int WriteBatchSeconds => Math.Clamp(_config.WriteBatchSeconds, 1, 60);

    /// <inheritdoc />
    public bool IsRecording => _config.Enabled && Volatile.Read(ref _started) == 1 && Volatile.Read(ref _disposed) == 0;

    /// <inheritdoc />
    public void Start()
    {
        if (!_config.Enabled || Volatile.Read(ref _disposed) == 1)
        {
            return;
        }

        if (Interlocked.Exchange(ref _started, 1) == 1)
        {
            return;
        }

        _acquisition.DataReceived += OnDataReceived;

        int batchSeconds = WriteBatchSeconds;
        _flushTimer = new Timer(_ => _ = SafeFlushAsync(), null,
            TimeSpan.FromSeconds(batchSeconds), TimeSpan.FromSeconds(batchSeconds));

        // 启动 5 秒后先清理一次过期数据，之后每 6 小时清理一次
        _cleanupTimer = new Timer(_ => _ = SafeCleanupAsync(), null,
            TimeSpan.FromSeconds(5), TimeSpan.FromHours(6));

        _ = LogAsync(LogLevel.Normal, $"历史趋势记录已启动（每 {SampleIntervalSeconds} 秒采样，保留 {RetentionDays} 天）");
    }

    // ===== 记录：订阅采集快照 =====

    /// <summary>实时采集回调（采集后台线程）：更新限值缓存，按采样周期抽稀后入队。</summary>
    private void OnDataReceived(object? sender, AcquisitionSnapshot snapshot)
    {
        try
        {
            if (Volatile.Read(ref _started) == 0 || Volatile.Read(ref _disposed) == 1)
            {
                return;
            }

            UpdateLimits(snapshot);

            long unix = new DateTimeOffset(snapshot.Timestamp).ToUnixTimeSeconds();
            int interval = SampleIntervalSeconds;
            long aligned = unix - (unix % interval);

            // 同一采样区间内只记录一次（采集为 1 秒周期，采样可能是 10 秒）
            if (aligned <= _lastAlignedUnix)
            {
                return;
            }

            _lastAlignedUnix = aligned;

            for (int moduleNo = 1; moduleNo <= 6; moduleNo++)
            {
                if (!snapshot.TryGet($"模块{moduleNo}温度", out var temp)
                    || !snapshot.TryGet($"模块{moduleNo}湿度", out var humi))
                {
                    continue;
                }

                _queue.Enqueue(new HistorySampleEntity
                {
                    SampleTime = aligned,
                    ModuleNo = moduleNo,
                    Temperature = Math.Round(temp.Value, 2),
                    Humidity = Math.Round(humi.Value, 2),
                });
            }

            // 队列超限时丢弃最旧数据，防止数据库异常时内存持续增长
            while (_queue.Count > MaxQueueRows && _queue.TryDequeue(out _))
            {
            }
        }
        catch
        {
            // 记录失败不影响采集主流程
        }
    }

    /// <summary>从快照缓存各站点当前限值与报警启用标志（供热力图参考线与导出状态判断）。</summary>
    private void UpdateLimits(AcquisitionSnapshot snapshot)
    {
        for (int moduleNo = 1; moduleNo <= 6; moduleNo++)
        {
            if (!snapshot.TryGet($"模块{moduleNo}温度高限", out var tempHigh)
                || !snapshot.TryGet($"模块{moduleNo}温度低限", out var tempLow)
                || !snapshot.TryGet($"模块{moduleNo}湿度高限", out var humiHigh)
                || !snapshot.TryGet($"模块{moduleNo}湿度低限", out var humiLow))
            {
                continue;
            }

            bool tempEnabled = !snapshot.TryGet($"模块{moduleNo}温度报警启用", out var tempEnable) || tempEnable.IsBitOn;
            bool humiEnabled = !snapshot.TryGet($"模块{moduleNo}湿度报警启用", out var humiEnable) || humiEnable.IsBitOn;

            var limit = new HistoryStationLimit
            {
                ModuleNo = moduleNo,
                TempHighLimit = tempHigh.Value,
                TempLowLimit = tempLow.Value,
                HumiHighLimit = humiHigh.Value,
                HumiLowLimit = humiLow.Value,
                TempAlarmEnabled = tempEnabled,
                HumiAlarmEnabled = humiEnabled,
            };

            lock (_limitLock)
            {
                _limits[moduleNo] = limit;
            }
        }
    }

    /// <inheritdoc />
    public async Task FlushAsync()
    {
        if (_queue.IsEmpty)
        {
            return;
        }

        await _flushLock.WaitAsync().ConfigureAwait(false);
        try
        {
            while (true)
            {
                var batch = new List<HistorySampleEntity>(512);
                while (batch.Count < FlushBatchSize && _queue.TryDequeue(out var item))
                {
                    batch.Add(item);
                }

                if (batch.Count == 0)
                {
                    break;
                }

                try
                {
                    await _repository.InsertBatchAsync(batch).ConfigureAwait(false);
                }
                catch (Exception ex)
                {
                    await LogWriteErrorAsync(ex).ConfigureAwait(false);

                    // 写入失败：把本批数据放回队列等待下次刷盘重试（队列有上限保护，避免瞬时 DB 异常丢数据）
                    foreach (var row in batch)
                    {
                        _queue.Enqueue(row);
                    }

                    while (_queue.Count > MaxQueueRows && _queue.TryDequeue(out _))
                    {
                    }

                    break;
                }
            }
        }
        finally
        {
            _flushLock.Release();
        }
    }

    private async Task SafeFlushAsync()
    {
        try
        {
            await FlushAsync().ConfigureAwait(false);
        }
        catch
        {
            // 定时刷盘异常不影响应用
        }
    }

    /// <summary>写入失败日志限流：同一类错误最多每 5 分钟写一条，避免刷屏。</summary>
    private async Task LogWriteErrorAsync(Exception ex)
    {
        var now = DateTime.Now;
        if (now - _lastWriteErrorLogAt < TimeSpan.FromMinutes(5))
        {
            return;
        }

        _lastWriteErrorLogAt = now;
        await LogAsync(LogLevel.Warning, $"历史数据写入失败：{ex.Message}").ConfigureAwait(false);
    }

    // ===== 查询 =====

    /// <inheritdoc />
    public async Task<HistoryQueryResult> QueryAsync(HistoryQuery query, CancellationToken cancellationToken = default)
    {
        var from = query.From;
        var to = query.To;
        if (to < from)
        {
            (from, to) = (to, from);
        }

        var modules = NormalizeModules(query.ModuleNos);
        var span = to - from;

        int bucketSeconds;
        bool isRaw;
        string bucketText;
        if (span <= TimeSpan.FromHours(2))
        {
            bucketSeconds = SampleIntervalSeconds;
            isRaw = true;
            bucketText = $"原始采样 · {bucketSeconds} 秒";
        }
        else if (span <= TimeSpan.FromHours(24))
        {
            bucketSeconds = 300;
            isRaw = false;
            bucketText = "5 分钟聚合";
        }
        else if (span <= TimeSpan.FromDays(7))
        {
            bucketSeconds = 900;
            isRaw = false;
            bucketText = "15 分钟聚合";
        }
        else
        {
            bucketSeconds = 3600;
            isRaw = false;
            bucketText = "1 小时聚合";
        }

        long fromUnix = new DateTimeOffset(from).ToUnixTimeSeconds();
        long toUnix = new DateTimeOffset(to).ToUnixTimeSeconds() + 1;

        // 聚合行 → 各站点序列
        var rows = await _repository.QueryBucketsAsync(fromUnix, toUnix, bucketSeconds, modules, cancellationToken)
            .ConfigureAwait(false);

        var pointsByModule = rows
            .GroupBy(r => r.ModuleNo)
            .ToDictionary(
                g => g.Key,
                g => (IReadOnlyList<HistoryPoint>)g
                    .OrderBy(r => r.BucketUnix)
                    .Select(r => new HistoryPoint
                    {
                        Time = DateTimeOffset.FromUnixTimeSeconds(r.BucketUnix * bucketSeconds).LocalDateTime,
                        AvgTemp = Math.Round(r.AvgTemp, 2),
                        MinTemp = Math.Round(r.MinTemp, 2),
                        MaxTemp = Math.Round(r.MaxTemp, 2),
                        AvgHumi = Math.Round(r.AvgHumi, 2),
                        MinHumi = Math.Round(r.MinHumi, 2),
                        MaxHumi = Math.Round(r.MaxHumi, 2),
                        Samples = r.Samples,
                    })
                    .ToList());

        var series = modules
            .Select(m => new HistorySeries
            {
                ModuleNo = m,
                StationName = $"{m}#站点",
                Points = pointsByModule.TryGetValue(m, out var points) ? points : Array.Empty<HistoryPoint>(),
            })
            .ToList();

        // 报警事件（Logs 来源=设备报警）
        var logRows = await _repository.QueryAlarmLogsAsync(from, to, cancellationToken).ConfigureAwait(false);
        var alarmEvents = new List<HistoryAlarmEvent>(logRows.Count);
        foreach (var row in logRows)
        {
            var parsed = ParseAlarmEvent(row);
            if (parsed is not null)
            {
                alarmEvents.Add(parsed);
            }
        }

        Dictionary<int, HistoryStationLimit> limits;
        lock (_limitLock)
        {
            limits = new Dictionary<int, HistoryStationLimit>(_limits);
        }

        return new HistoryQueryResult
        {
            From = from,
            To = to,
            BucketSeconds = bucketSeconds,
            BucketText = bucketText,
            IsRaw = isRaw,
            Series = series,
            AlarmEvents = alarmEvents,
            LimitsByModule = limits,
            SampleCount = series.Sum(s => s.Points.Sum(p => p.Samples)),
        };
    }

    /// <summary>把一条设备报警日志解析为结构化事件；格式不符时保留原始文本兜底展示。</summary>
    private static HistoryAlarmEvent? ParseAlarmEvent(HistoryAlarmLogRow row)
    {
        bool isAlarm = row.Level == (int)LogLevel.Exception;
        var match = AlarmPattern.Match(row.Message);
        if (!match.Success)
        {
            if (string.IsNullOrWhiteSpace(row.Message))
            {
                return null;
            }

            return new HistoryAlarmEvent
            {
                LogId = row.Id,
                Time = row.CreatedAt,
                IsAlarm = isAlarm,
                RawMessage = row.Message,
            };
        }

        int moduleNo = int.TryParse(match.Groups["no"].Value, out var no) ? no : 0;
        string metricLabel = match.Groups["metric"].Value;
        string metric = metricLabel == "温度" ? "temp" : "humi";
        double? value = double.TryParse(match.Groups["value"].Value, NumberStyles.Float, CultureInfo.InvariantCulture, out var v)
            ? v
            : null;

        double? limit = null;
        string? direction = null;
        if (isAlarm)
        {
            var limitMatch = LimitPattern.Match(row.Message);
            if (limitMatch.Success)
            {
                direction = limitMatch.Groups["dir"].Value;
                if (double.TryParse(limitMatch.Groups["limit"].Value, NumberStyles.Float, CultureInfo.InvariantCulture, out var lv))
                {
                    limit = lv;
                }
            }
        }

        return new HistoryAlarmEvent
        {
            LogId = row.Id,
            Time = row.CreatedAt,
            IsAlarm = isAlarm,
            ModuleNo = moduleNo,
            StationName = match.Groups["station"].Value,
            Metric = metric,
            MetricLabel = metricLabel,
            Value = value,
            Limit = limit,
            Direction = direction,
            RawMessage = row.Message,
        };
    }

    // ===== 导出 =====

    /// <inheritdoc />
    public async Task<byte[]> ExportCsvAsync(HistoryQuery query, CancellationToken cancellationToken = default)
    {
        var from = query.From;
        var to = query.To;
        if (to < from)
        {
            (from, to) = (to, from);
        }

        var modules = NormalizeModules(query.ModuleNos);
        long fromUnix = new DateTimeOffset(from).ToUnixTimeSeconds();
        long toUnix = new DateTimeOffset(to).ToUnixTimeSeconds() + 1;

        var rows = await _repository.QueryRawAsync(fromUnix, toUnix, modules, cancellationToken).ConfigureAwait(false);
        if (rows.Count > MaxExportRows)
        {
            throw new InvalidOperationException("导出数据量过大（超过 60 万行），请缩小时间范围或减少站点。");
        }

        Dictionary<int, HistoryStationLimit> limits;
        lock (_limitLock)
        {
            limits = new Dictionary<int, HistoryStationLimit>(_limits);
        }

        var sb = new StringBuilder(rows.Count * 48 + 64);
        sb.AppendLine("时间,站点,温度(℃),湿度(%RH),状态");

        foreach (var row in rows)
        {
            string time = DateTimeOffset.FromUnixTimeSeconds(row.SampleTime).LocalDateTime
                .ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture);
            string status = EvaluateStatus(limits, row.ModuleNo, row.Temperature, row.Humidity);

            sb.Append(time).Append(',')
                .Append(row.ModuleNo).Append("#站点,")
                .Append(row.Temperature.ToString("0.0", CultureInfo.InvariantCulture)).Append(',')
                .Append(row.Humidity.ToString("0.0", CultureInfo.InvariantCulture)).Append(',')
                .Append(status)
                .AppendLine();
        }

        // 带 UTF-8 BOM，保证 Excel 直接打开中文表头不乱码
        byte[] body = new UTF8Encoding(false).GetBytes(sb.ToString());
        byte[] preamble = Encoding.UTF8.GetPreamble();
        var content = new byte[preamble.Length + body.Length];
        Buffer.BlockCopy(preamble, 0, content, 0, preamble.Length);
        Buffer.BlockCopy(body, 0, content, preamble.Length, body.Length);
        return content;
    }

    /// <summary>按当前限值快照判断一条采样是否超限（未连接/无快照时返回 —）。</summary>
    private static string EvaluateStatus(Dictionary<int, HistoryStationLimit> limits, int moduleNo, double temp, double humi)
    {
        if (!limits.TryGetValue(moduleNo, out var limit))
        {
            return "—";
        }

        if (!limit.TempAlarmEnabled && !limit.HumiAlarmEnabled)
        {
            return "正常";
        }

        bool tempAlarm = limit.TempAlarmEnabled && (temp >= limit.TempHighLimit || temp <= limit.TempLowLimit);
        bool humiAlarm = limit.HumiAlarmEnabled && (humi >= limit.HumiHighLimit || humi <= limit.HumiLowLimit);
        return tempAlarm || humiAlarm ? "超限" : "正常";
    }

    // ===== 清理 =====

    /// <inheritdoc />
    public async Task<int> CleanupAsync(CancellationToken cancellationToken = default)
    {
        long cutoff = DateTimeOffset.UtcNow.ToUnixTimeSeconds() - (long)RetentionDays * 86400L;
        int deleted = await _repository.DeleteBeforeAsync(cutoff, cancellationToken).ConfigureAwait(false);
        if (deleted > 0)
        {
            await LogAsync(LogLevel.Normal, $"清理过期历史采样数据 {deleted} 条（保留 {RetentionDays} 天）").ConfigureAwait(false);
        }

        return deleted;
    }

    private async Task SafeCleanupAsync()
    {
        try
        {
            await CleanupAsync().ConfigureAwait(false);
        }
        catch
        {
            // 清理异常不影响应用
        }
    }

    // ===== 辅助 =====

    /// <summary>站点集合归一化：过滤 1~6 并去重；为空时默认全部 6 个站点。</summary>
    private static List<int> NormalizeModules(IReadOnlyList<int>? moduleNos)
    {
        var list = moduleNos?
            .Where(m => m >= 1 && m <= 6)
            .Distinct()
            .OrderBy(m => m)
            .ToList();

        if (list is null || list.Count == 0)
        {
            return new List<int> { 1, 2, 3, 4, 5, 6 };
        }

        return list;
    }

    private async Task LogAsync(LogLevel level, string message)
    {
        try
        {
            await _logService.WriteAsync(level, message, LogSource).ConfigureAwait(false);
        }
        catch
        {
            // 日志写入失败不影响主流程
        }
    }

    /// <inheritdoc />
    public void Dispose()
    {
        if (Interlocked.Exchange(ref _disposed, 1) == 1)
        {
            return;
        }

        if (Volatile.Read(ref _started) == 1)
        {
            _acquisition.DataReceived -= OnDataReceived;

            try
            {
                _flushTimer?.Change(Timeout.Infinite, Timeout.Infinite);
                _flushTimer?.Dispose();
            }
            catch
            {
            }

            try
            {
                _cleanupTimer?.Change(Timeout.Infinite, Timeout.Infinite);
                _cleanupTimer?.Dispose();
            }
            catch
            {
            }

            // 退出前把缓冲数据刷盘，避免最后几秒采样丢失
            try
            {
                FlushAsync().GetAwaiter().GetResult();
            }
            catch
            {
            }
        }
    }
}
