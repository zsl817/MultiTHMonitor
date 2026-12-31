using MultiTHMonitor.Core.Helpers;

namespace MultiTHMonitor.Core.Entities;

/// <summary>
/// 菜单实体：系统可授权的菜单项，用于控制界面哪些菜单可见。
/// </summary>
public class MenuEntity : EntityBase
{
    /// <summary>菜单编码（唯一，业务标识，如 "DeviceManage"）。</summary>
    public string MenuCode { get; set; } = string.Empty;

    /// <summary>菜单名称（显示用）。</summary>
    public string Name { get; set; } = string.Empty;

    /// <summary>父菜单主键（0 表示顶级菜单）。</summary>
    public long ParentId { get; set; }

    /// <summary>菜单路径 / 路由（用于跳转或界面定位，可为空）。</summary>
    public string? Url { get; set; }

    /// <summary>图标标识（可为空）。</summary>
    public string? Icon { get; set; }

    /// <summary>排序号（越小越靠前）。</summary>
    public int SortOrder { get; set; }

    /// <summary>是否启用。</summary>
    public bool IsEnabled { get; set; } = true;
}
