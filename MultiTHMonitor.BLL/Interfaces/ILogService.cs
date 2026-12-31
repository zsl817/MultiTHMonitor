using MultiTHMonitor.Core.Entities;
using MultiTHMonitor.Core.Enums;

namespace MultiTHMonitor.BLL.Interfaces;

/// <summary>
/// 系统日志服务：提供日志的增删改查，以及日志写入后的实时通知。
/// </summary>
public interface ILogService
{
    /// <summary>
    /// 新日志写入后触发（参数为已落库的日志实体）。
    /// 日志页面订阅该事件即可实现「有新日志立马显示」，无需轮询数据库。
    /// </summary>
    event EventHandler<LogEntity>? LogAdded;

    /// <summary>按 ID 查询日志。</summary>
    Task<LogEntity?> GetByIdAsync(long id, CancellationToken cancellationToken = default);

    /// <summary>查询最近若干条日志（按时间倒序，最新在前）。</summary>
    Task<IReadOnlyList<LogEntity>> GetRecentAsync(int count = 500, CancellationToken cancellationToken = default);

    /// <summary>按来源查询最近若干条日志（如「设备报警」），按时间倒序，最新在前。</summary>
    Task<IReadOnlyList<LogEntity>> GetBySourceAsync(string source, int count = 500, CancellationToken cancellationToken = default);

    /// <summary>查询最近若干条日志，但排除指定来源（例如系统日志排除「设备报警」），按时间倒序。</summary>
    Task<IReadOnlyList<LogEntity>> GetRecentExcludingSourceAsync(string excludeSource, int count = 500, CancellationToken cancellationToken = default);

    /// <summary>清空指定来源以外的日志（例如清空系统日志时保留「设备报警」记录），返回删除条数。</summary>
    Task<int> ClearExcludingSourceAsync(string excludeSource, CancellationToken cancellationToken = default);

    /// <summary>新增日志（落库后会触发 <see cref="LogAdded"/>）。</summary>
    Task<LogEntity> CreateAsync(LogEntity log, CancellationToken cancellationToken = default);

    /// <summary>更新日志内容。</summary>
    Task UpdateAsync(LogEntity log, CancellationToken cancellationToken = default);

    /// <summary>删除指定日志。</summary>
    Task DeleteAsync(long id, CancellationToken cancellationToken = default);

    /// <summary>清空所有日志。</summary>
    Task ClearAsync(CancellationToken cancellationToken = default);

    /// <summary>写入一条日志（通用入口）。</summary>
    Task WriteAsync(LogLevel level, string message, string source = "系统");

    /// <summary>写入「正常」级别日志。</summary>
    Task InfoAsync(string message, string source = "系统");

    /// <summary>写入「警告」级别日志。</summary>
    Task WarningAsync(string message, string source = "系统");

    /// <summary>写入「错误」级别日志。</summary>
    Task ErrorAsync(string message, string source = "系统");

    /// <summary>写入「异常」级别日志（通常附带异常对象信息）。</summary>
    Task ExceptionAsync(string message, string source = "系统");
}
