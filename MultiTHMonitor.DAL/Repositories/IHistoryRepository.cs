using MultiTHMonitor.Core.Entities;
using MultiTHMonitor.Core.Models;

namespace MultiTHMonitor.DAL.Repositories;

/// <summary>
/// 历史趋势数据仓储：使用原生 SQL 面向 HistorySamples 表，
/// 提供批量写入、分桶聚合查询、原始数据导出查询、报警日志查询与过期清理。
/// 每次操作使用独立连接，避免与单例 EF 上下文跨线程共享。
/// </summary>
public interface IHistoryRepository
{
    /// <summary>批量写入历史采样行（内部按事务分批）。</summary>
    Task<int> InsertBatchAsync(IReadOnlyList<HistorySampleEntity> rows, CancellationToken cancellationToken = default);

    /// <summary>
    /// 分桶聚合查询：按 <paramref name="bucketSeconds"/> 对采样时间做整数分桶，
    /// 每桶返回温湿度的平均值、最小值、最大值与样本数。
    /// </summary>
    Task<IReadOnlyList<HistoryBucketRow>> QueryBucketsAsync(
        long fromUnix, long toUnix, int bucketSeconds, IReadOnlyList<int> moduleNos,
        CancellationToken cancellationToken = default);

    /// <summary>原始采样查询（用于 CSV 导出），按时间升序、站点升序返回。</summary>
    Task<IReadOnlyList<HistoryRawRow>> QueryRawAsync(
        long fromUnix, long toUnix, IReadOnlyList<int> moduleNos,
        CancellationToken cancellationToken = default);

    /// <summary>查询区间内来源为「设备报警」的日志（按时间升序）。</summary>
    Task<IReadOnlyList<HistoryAlarmLogRow>> QueryAlarmLogsAsync(
        DateTime fromLocal, DateTime toLocal,
        CancellationToken cancellationToken = default);

    /// <summary>删除 SampleTime 小于指定值的过期采样行，返回删除行数。</summary>
    Task<int> DeleteBeforeAsync(long cutoffUnix, CancellationToken cancellationToken = default);
}
