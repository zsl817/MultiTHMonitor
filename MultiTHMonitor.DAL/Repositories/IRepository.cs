using System.Linq.Expressions;
using MultiTHMonitor.Core.Helpers;
using MultiTHMonitor.Core.Entities;

namespace MultiTHMonitor.DAL.Repositories;

/// <summary>
/// 泛型仓储接口：定义统一的 CRUD 与查询能力。
/// </summary>
/// <typeparam name="T">实体类型，须实现 <see cref="IEntity"/>。</typeparam>
public interface IRepository<T> where T : class, IEntity
{
    /// <summary>按主键查询单个实体，不存在返回 null。</summary>
    T? GetById(long id);

    /// <summary>按主键异步查询单个实体，不存在返回 null。</summary>
    Task<T?> GetByIdAsync(long id, CancellationToken cancellationToken = default);

    /// <summary>查询全部实体。</summary>
    IReadOnlyList<T> GetAll();

    /// <summary>异步查询全部实体。</summary>
    Task<IReadOnlyList<T>> GetAllAsync(CancellationToken cancellationToken = default);

    /// <summary>按条件查询（可指定排序）。</summary>
    IReadOnlyList<T> Find(
        Expression<Func<T, bool>>? predicate = null,
        Func<IQueryable<T>, IOrderedQueryable<T>>? orderBy = null);

    /// <summary>按条件异步查询。</summary>
    Task<IReadOnlyList<T>> FindAsync(
        Expression<Func<T, bool>>? predicate = null,
        Func<IQueryable<T>, IOrderedQueryable<T>>? orderBy = null,
        CancellationToken cancellationToken = default);

    /// <summary>判断是否存在满足条件的实体。</summary>
    bool Any(Expression<Func<T, bool>> predicate);

    /// <summary>统计满足条件的实体数量。</summary>
    long Count(Expression<Func<T, bool>>? predicate = null);

    /// <summary>分页查询。</summary>
    PagedResult<T> GetPaged(
        int pageIndex,
        int pageSize,
        Expression<Func<T, bool>>? predicate = null,
        Func<IQueryable<T>, IOrderedQueryable<T>>? orderBy = null);

    /// <summary>新增单个实体。</summary>
    void Add(T entity);

    /// <summary>异步新增单个实体。</summary>
    Task AddAsync(T entity, CancellationToken cancellationToken = default);

    /// <summary>批量新增。</summary>
    void AddRange(IEnumerable<T> entities);

    /// <summary>更新单个实体。</summary>
    void Update(T entity);

    /// <summary>删除单个实体。</summary>
    void Remove(T entity);

    /// <summary>按主键删除。</summary>
    void Remove(long id);

    /// <summary>批量删除。</summary>
    void RemoveRange(IEnumerable<T> entities);

    /// <summary>把实体从变更跟踪器分离（长生命周期单例上下文防止已保存实体长期累积占用内存）。</summary>
    void Detach(T entity);

    /// <summary>提交所有未保存的更改，返回受影响行数。</summary>
    int SaveChanges();

    /// <summary>异步提交所有未保存的更改。</summary>
    Task<int> SaveChangesAsync(CancellationToken cancellationToken = default);
}
