namespace MultiTHMonitor.Core.Helpers;

/// <summary>
/// 数据分页结果：供查询列表使用。
/// </summary>
/// <typeparam name="T">元素类型。</typeparam>
public class PagedResult<T>
{
    /// <summary>当前页数据。</summary>
    public IReadOnlyList<T> Items { get; }

    /// <summary>总记录数。</summary>
    public long TotalCount { get; }

    /// <summary>当前页码（从 1 开始）。</summary>
    public int PageIndex { get; }

    /// <summary>每页条数。</summary>
    public int PageSize { get; }

    /// <summary>总页数。</summary>
    public int PageCount => PageSize <= 0
        ? 0
        : (int)Math.Ceiling(TotalCount / (double)PageSize);

    public PagedResult(IReadOnlyList<T> items, long totalCount, int pageIndex, int pageSize)
    {
        Items = items;
        TotalCount = totalCount;
        PageIndex = pageIndex;
        PageSize = pageSize;
    }
}
