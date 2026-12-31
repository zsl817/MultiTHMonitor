using MultiTHMonitor.Core.Models;

namespace MultiTHMonitor.BLL.Interfaces;

/// <summary>
/// 历史趋势服务：负责采样记录落库、历史数据分桶聚合查询、报警事件解析与 CSV 导出。
/// 以单例注册，应用启动时调用 <see cref="Start"/> 开启记录（与登录会话、页面无关）。
/// </summary>
public interface IHistoryService : IDisposable
{
    /// <summary>采样周期（秒，已应用合法范围限制）。</summary>
    int SampleIntervalSeconds { get; }

    /// <summary>原始采样保留天数（已应用合法范围限制）。</summary>
    int RetentionDays { get; }

    /// <summary>当前是否已开启记录（配置启用且已 Start）。</summary>
    bool IsRecording { get; }

    /// <summary>启动历史记录：订阅实时采集快照、开启批量落盘与过期清理定时器（可重复调用）。</summary>
    void Start();

    /// <summary>查询历史趋势：按时间跨度自动分桶聚合，并附带区间报警事件与当前限值快照。</summary>
    Task<HistoryQueryResult> QueryAsync(HistoryQuery query, CancellationToken cancellationToken = default);

    /// <summary>导出原始采样 CSV（UTF-8 BOM），列：时间,站点,温度(℃),湿度(%RH),状态。</summary>
    Task<byte[]> ExportCsvAsync(HistoryQuery query, CancellationToken cancellationToken = default);

    /// <summary>清理超出保留期的历史采样，返回删除行数。</summary>
    Task<int> CleanupAsync(CancellationToken cancellationToken = default);

    /// <summary>立即把内存缓冲中的待写入采样刷入数据库。</summary>
    Task FlushAsync();
}
