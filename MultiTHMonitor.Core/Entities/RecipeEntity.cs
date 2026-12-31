using MultiTHMonitor.Core.Helpers;

namespace MultiTHMonitor.Core.Entities;

/// <summary>
/// 配方主表实体：一条配方包含名称、说明、是否启用，以及各站点的报警参数子表记录（<see cref="Items"/>）。
/// 同一时刻最多只有一条配方处于启用状态（IsEnabled = true）。
/// </summary>
public class RecipeEntity : EntityBase
{
    /// <summary>配方名称（唯一）。</summary>
    public string Name { get; set; } = string.Empty;

    /// <summary>配方说明 / 备注。</summary>
    public string Description { get; set; } = string.Empty;

    /// <summary>是否已启用（启用时会把各站点参数写入 PLC 寄存器）。</summary>
    public bool IsEnabled { get; set; }

    /// <summary>创建时间。</summary>
    public DateTime CreatedAt { get; set; }

    /// <summary>最后修改时间。</summary>
    public DateTime UpdatedAt { get; set; }

    /// <summary>站点参数子表记录。</summary>
    public List<RecipeItemEntity> Items { get; set; } = new();
}
