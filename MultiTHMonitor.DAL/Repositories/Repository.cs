using System.Linq.Expressions;
using Microsoft.EntityFrameworkCore;
using MultiTHMonitor.Core.Helpers;
using MultiTHMonitor.Core.Entities;

namespace MultiTHMonitor.DAL.Repositories;

/// <summary>
/// EF Core 上下文访问闸门：DAL 以单例注册唯一的 <see cref="MonitorDbContext"/>，
/// 而 EF Core 的 DbContext 并非线程安全（采集后台线程写日志、历史落盘、UI 查询/保存可能同时发生）。
/// 所有经 <see cref="Repository{T}"/> 发出的 EF 操作统一在此闸门上串行化，
/// 避免「A second operation was started on this context instance」等并发异常。
/// </summary>
internal static class DbAccessGate
{
    /// <summary>全局异步互斥闸门（进程内单库，所有仓储实例共享）。</summary>
    public static readonly SemaphoreSlim Sync = new(1, 1);
}

/// <summary>
/// 泛型仓储实现：基于 EF Core 提供统一的数据访问。
/// <para>线程安全：所有方法通过 <see cref="DbAccessGate"/> 串行访问共享的 DbContext。</para>
/// </summary>
/// <typeparam name="T">实体类型，须实现 <see cref="IEntity"/>。</typeparam>
public class Repository<T> : IRepository<T> where T : class, IEntity
{
    protected readonly MonitorDbContext Context;
    protected readonly DbSet<T> DbSet;

    public Repository(MonitorDbContext context)
    {
        Context = context ?? throw new ArgumentNullException(nameof(context));
        DbSet = context.Set<T>();
    }

    public virtual T? GetById(long id)
    {
        DbAccessGate.Sync.Wait();
        try
        {
            return DbSet.Find(id);
        }
        finally
        {
            DbAccessGate.Sync.Release();
        }
    }

    public virtual async Task<T?> GetByIdAsync(long id, CancellationToken cancellationToken = default)
    {
        await DbAccessGate.Sync.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            return await DbSet.FindAsync(new object[] { id }, cancellationToken).ConfigureAwait(false);
        }
        finally
        {
            DbAccessGate.Sync.Release();
        }
    }

    public virtual IReadOnlyList<T> GetAll()
    {
        DbAccessGate.Sync.Wait();
        try
        {
            return DbSet.AsNoTracking().ToList();
        }
        finally
        {
            DbAccessGate.Sync.Release();
        }
    }

    public virtual async Task<IReadOnlyList<T>> GetAllAsync(CancellationToken cancellationToken = default)
    {
        await DbAccessGate.Sync.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            return await DbSet.AsNoTracking().ToListAsync(cancellationToken).ConfigureAwait(false);
        }
        finally
        {
            DbAccessGate.Sync.Release();
        }
    }

    public virtual IReadOnlyList<T> Find(
        Expression<Func<T, bool>>? predicate = null,
        Func<IQueryable<T>, IOrderedQueryable<T>>? orderBy = null)
    {
        DbAccessGate.Sync.Wait();
        try
        {
            var query = DbSet.AsNoTracking().AsQueryable();
            if (predicate is not null)
            {
                query = query.Where(predicate);
            }

            return orderBy is not null ? orderBy(query).ToList() : query.ToList();
        }
        finally
        {
            DbAccessGate.Sync.Release();
        }
    }

    public virtual async Task<IReadOnlyList<T>> FindAsync(
        Expression<Func<T, bool>>? predicate = null,
        Func<IQueryable<T>, IOrderedQueryable<T>>? orderBy = null,
        CancellationToken cancellationToken = default)
    {
        await DbAccessGate.Sync.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            var query = DbSet.AsNoTracking().AsQueryable();
            if (predicate is not null)
            {
                query = query.Where(predicate);
            }

            if (orderBy is not null)
            {
                query = orderBy(query);
            }

            return await query.ToListAsync(cancellationToken).ConfigureAwait(false);
        }
        finally
        {
            DbAccessGate.Sync.Release();
        }
    }

    public virtual bool Any(Expression<Func<T, bool>> predicate)
    {
        DbAccessGate.Sync.Wait();
        try
        {
            return DbSet.AsNoTracking().Any(predicate);
        }
        finally
        {
            DbAccessGate.Sync.Release();
        }
    }

    public virtual long Count(Expression<Func<T, bool>>? predicate = null)
    {
        DbAccessGate.Sync.Wait();
        try
        {
            return predicate is null
                ? DbSet.AsNoTracking().LongCount()
                : DbSet.AsNoTracking().LongCount(predicate);
        }
        finally
        {
            DbAccessGate.Sync.Release();
        }
    }

    public virtual PagedResult<T> GetPaged(
        int pageIndex,
        int pageSize,
        Expression<Func<T, bool>>? predicate = null,
        Func<IQueryable<T>, IOrderedQueryable<T>>? orderBy = null)
    {
        pageIndex = Math.Max(pageIndex, 1);
        pageSize = Math.Max(pageSize, 1);

        DbAccessGate.Sync.Wait();
        try
        {
            var query = DbSet.AsNoTracking().AsQueryable();
            if (predicate is not null)
            {
                query = query.Where(predicate);
            }

            var totalCount = query.LongCount();

            if (orderBy is not null)
            {
                query = orderBy(query);
            }

            var items = query
                .Skip((pageIndex - 1) * pageSize)
                .Take(pageSize)
                .ToList();

            return new PagedResult<T>(items, totalCount, pageIndex, pageSize);
        }
        finally
        {
            DbAccessGate.Sync.Release();
        }
    }

    public virtual void Add(T entity)
    {
        DbAccessGate.Sync.Wait();
        try
        {
            DbSet.Add(entity);
        }
        finally
        {
            DbAccessGate.Sync.Release();
        }
    }

    public virtual async Task AddAsync(T entity, CancellationToken cancellationToken = default)
    {
        await DbAccessGate.Sync.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            await DbSet.AddAsync(entity, cancellationToken).ConfigureAwait(false);
        }
        finally
        {
            DbAccessGate.Sync.Release();
        }
    }

    public virtual void AddRange(IEnumerable<T> entities)
    {
        DbAccessGate.Sync.Wait();
        try
        {
            DbSet.AddRange(entities);
        }
        finally
        {
            DbAccessGate.Sync.Release();
        }
    }

    public virtual void Update(T entity)
    {
        DbAccessGate.Sync.Wait();
        try
        {
            DbSet.Update(entity);
        }
        finally
        {
            DbAccessGate.Sync.Release();
        }
    }

    public virtual void Remove(T entity)
    {
        DbAccessGate.Sync.Wait();
        try
        {
            DbSet.Remove(entity);
        }
        finally
        {
            DbAccessGate.Sync.Release();
        }
    }

    public virtual void Remove(long id)
    {
        DbAccessGate.Sync.Wait();
        try
        {
            var entity = DbSet.Find(id);
            if (entity is not null)
            {
                DbSet.Remove(entity);
            }
        }
        finally
        {
            DbAccessGate.Sync.Release();
        }
    }

    public virtual void RemoveRange(IEnumerable<T> entities)
    {
        DbAccessGate.Sync.Wait();
        try
        {
            DbSet.RemoveRange(entities);
        }
        finally
        {
            DbAccessGate.Sync.Release();
        }
    }

    public virtual void Detach(T entity)
    {
        DbAccessGate.Sync.Wait();
        try
        {
            Context.Entry(entity).State = EntityState.Detached;
        }
        finally
        {
            DbAccessGate.Sync.Release();
        }
    }

    public virtual int SaveChanges()
    {
        DbAccessGate.Sync.Wait();
        try
        {
            return Context.SaveChanges();
        }
        finally
        {
            DbAccessGate.Sync.Release();
        }
    }

    public virtual async Task<int> SaveChangesAsync(CancellationToken cancellationToken = default)
    {
        await DbAccessGate.Sync.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            return await Context.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        }
        finally
        {
            DbAccessGate.Sync.Release();
        }
    }
}
