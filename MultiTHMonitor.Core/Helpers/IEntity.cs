namespace MultiTHMonitor.Core.Helpers;

/// <summary>
/// 所有持久化实体的统一契约：具备唯一主键，用于泛型仓储约束。
/// </summary>
public interface IEntity
{
    /// <summary>主键。</summary>
    long Id { get; set; }
}
