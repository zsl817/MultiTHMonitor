namespace MultiTHMonitor.Core.Helpers;

/// <summary>
/// 实体基类：统一提供自增主键，供所有持久化实体继承。
/// </summary>
public abstract class EntityBase : IEntity
{
    /// <summary>自增主键。</summary>
    public long Id { get; set; }
}
