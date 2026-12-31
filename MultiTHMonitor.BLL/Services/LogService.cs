using MultiTHMonitor.BLL.Interfaces;
using MultiTHMonitor.Core.Entities;
using MultiTHMonitor.Core.Enums;
using MultiTHMonitor.DAL.Repositories;

namespace MultiTHMonitor.BLL.Services
{
    /// <summary>
    /// 系统日志服务实现：负责日志增删改查，并在写入成功后抛 <see cref="LogAdded"/> 事件。
    /// </summary>
    public class LogService : ILogService
    {
        private readonly IRepository<LogEntity> _logRepository;
        private readonly ICurrentUserService _currentUser;

        // 多个线程（定时器 / 采集 / UI）可能同时写日志，串行化写操作避免共享 DbContext 并发冲突。
        private readonly SemaphoreSlim _writeLock = new(1, 1);

        public LogService(IRepository<LogEntity> logRepository, ICurrentUserService currentUser)
        {
            _logRepository = logRepository;
            _currentUser = currentUser;
        }

        /// <inheritdoc />
        public event EventHandler<LogEntity>? LogAdded;

        /// <inheritdoc />
        public async Task<LogEntity?> GetByIdAsync(long id, CancellationToken cancellationToken = default)
        {
            return await _logRepository.GetByIdAsync(id, cancellationToken).ConfigureAwait(false);
        }

        /// <inheritdoc />
        public Task<IReadOnlyList<LogEntity>> GetRecentAsync(int count = 500, CancellationToken cancellationToken = default)
        {
            var list = _logRepository.Find(
                    orderBy: q => q.OrderByDescending(x => x.CreatedAt).ThenByDescending(x => x.Id))
                .Take(Math.Max(1, count))
                .ToList();

            return Task.FromResult<IReadOnlyList<LogEntity>>(list);
        }

        /// <inheritdoc />
        public Task<IReadOnlyList<LogEntity>> GetBySourceAsync(string source, int count = 500, CancellationToken cancellationToken = default)
        {
            var list = _logRepository.Find(
                    predicate: x => x.Source == source,
                    orderBy: q => q.OrderByDescending(x => x.CreatedAt).ThenByDescending(x => x.Id))
                .Take(Math.Max(1, count))
                .ToList();

            return Task.FromResult<IReadOnlyList<LogEntity>>(list);
        }

        /// <inheritdoc />
        public Task<IReadOnlyList<LogEntity>> GetRecentExcludingSourceAsync(string excludeSource, int count = 500, CancellationToken cancellationToken = default)
        {
            var list = _logRepository.Find(
                    predicate: x => x.Source != excludeSource,
                    orderBy: q => q.OrderByDescending(x => x.CreatedAt).ThenByDescending(x => x.Id))
                .Take(Math.Max(1, count))
                .ToList();

            return Task.FromResult<IReadOnlyList<LogEntity>>(list);
        }

        /// <inheritdoc />
        public async Task<int> ClearExcludingSourceAsync(string excludeSource, CancellationToken cancellationToken = default)
        {
            await _writeLock.WaitAsync(cancellationToken).ConfigureAwait(false);
            try
            {
                // 只取主键：Find 为无跟踪查询，返回的是游离实例；
                // 直接对它 RemoveRange 会与上下文中已跟踪的同主键实例（写入日志时留下的实体）冲突。
                var ids = _logRepository
                    .Find(predicate: x => x.Source != excludeSource)
                    .Select(x => x.Id)
                    .ToList();
                if (ids.Count == 0) return 0;

                foreach (var id in ids)
                {
                    _logRepository.Remove(id);
                }

                await _logRepository.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
                return ids.Count;
            }
            finally
            {
                _writeLock.Release();
            }
        }

        /// <inheritdoc />
        public async Task<LogEntity> CreateAsync(LogEntity log, CancellationToken cancellationToken = default)
        {
            if (string.IsNullOrWhiteSpace(log.Message))
            {
                throw new InvalidOperationException("日志内容不能为空。");
            }

            if (log.CreatedAt == default)
            {
                log.CreatedAt = DateTime.Now;
            }

            // 未显式指定操作人时，自动带上当前登录用户信息
            if (log.OperatorId is null && string.IsNullOrWhiteSpace(log.OperatorName))
            {
                log.OperatorId = _currentUser.UserId;
                log.OperatorName = string.IsNullOrWhiteSpace(_currentUser.DisplayName)
                    ? "系统"
                    : _currentUser.DisplayName;
            }

            await _writeLock.WaitAsync(cancellationToken).ConfigureAwait(false);
            try
            {
                try
                {
                    await _logRepository.AddAsync(log, cancellationToken).ConfigureAwait(false);
                    await _logRepository.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
                }
                finally
                {
                    // 单例 DbContext 会持续跟踪已保存实体：日志是高频写入实体，保存后立即分离避免内存持续增长；
                    // 写入失败时也分离，避免失败的 Added 实体滞留上下文导致后续保存反复失败。
                    try
                    {
                        _logRepository.Detach(log);
                    }
                    catch
                    {
                        // 分离失败不影响主流程
                    }
                }
            }
            finally
            {
                _writeLock.Release();
            }

            // 落库成功后通知订阅者（如日志页面实时刷新）
            LogAdded?.Invoke(this, log);
            return log;
        }

        /// <inheritdoc />
        public async Task UpdateAsync(LogEntity log, CancellationToken cancellationToken = default)
        {
            await _writeLock.WaitAsync(cancellationToken).ConfigureAwait(false);
            try
            {
                var existing = await _logRepository.GetByIdAsync(log.Id, cancellationToken).ConfigureAwait(false)
                    ?? throw new InvalidOperationException($"日志（Id={log.Id}）不存在。");

                existing.Level = log.Level;
                existing.Message = log.Message;
                existing.Source = log.Source;
                existing.OperatorId = log.OperatorId;
                existing.OperatorName = log.OperatorName;
                existing.CreatedAt = log.CreatedAt;

                try
                {
                    _logRepository.Update(existing);
                    await _logRepository.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
                }
                finally
                {
                    try
                    {
                        _logRepository.Detach(existing);
                    }
                    catch
                    {
                        // 分离失败不影响主流程
                    }
                }
            }
            finally
            {
                _writeLock.Release();
            }
        }

        /// <inheritdoc />
        public async Task DeleteAsync(long id, CancellationToken cancellationToken = default)
        {
            await _writeLock.WaitAsync(cancellationToken).ConfigureAwait(false);
            try
            {
                var existing = await _logRepository.GetByIdAsync(id, cancellationToken).ConfigureAwait(false)
                    ?? throw new InvalidOperationException($"日志（Id={id}）不存在。");

                _logRepository.Remove(existing);
                await _logRepository.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
            }
            finally
            {
                _writeLock.Release();
            }
        }

        /// <inheritdoc />
        public async Task ClearAsync(CancellationToken cancellationToken = default)
        {
            await _writeLock.WaitAsync(cancellationToken).ConfigureAwait(false);
            try
            {
                // 同 ClearExcludingSourceAsync：按主键删除，避免游离实例与已跟踪实例主键冲突。
                var ids = _logRepository.GetAll().Select(x => x.Id).ToList();
                if (ids.Count > 0)
                {
                    foreach (var id in ids)
                    {
                        _logRepository.Remove(id);
                    }

                    await _logRepository.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
                }
            }
            finally
            {
                _writeLock.Release();
            }
        }

        /// <inheritdoc />
        public Task WriteAsync(LogLevel level, string message, string source = "系统")
        {
            return CreateAsync(new LogEntity
            {
                Level = level,
                Message = message,
                Source = source,
                OperatorId = _currentUser.UserId,
                OperatorName = string.IsNullOrWhiteSpace(_currentUser.DisplayName) ? "系统" : _currentUser.DisplayName,
                CreatedAt = DateTime.Now,
            });
        }

        /// <inheritdoc />
        public Task InfoAsync(string message, string source = "系统") => WriteAsync(LogLevel.Normal, message, source);

        /// <inheritdoc />
        public Task WarningAsync(string message, string source = "系统") => WriteAsync(LogLevel.Warning, message, source);

        /// <inheritdoc />
        public Task ErrorAsync(string message, string source = "系统") => WriteAsync(LogLevel.Error, message, source);

        /// <inheritdoc />
        public Task ExceptionAsync(string message, string source = "系统") => WriteAsync(LogLevel.Exception, message, source);
    }
}
