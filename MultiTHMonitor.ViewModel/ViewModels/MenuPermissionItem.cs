using CommunityToolkit.Mvvm.ComponentModel;

namespace MultiTHMonitor.ViewModel.ViewModels;

/// <summary>
/// 用户管理页的菜单权限项：一个菜单对应一个可勾选的权限卡片。
/// </summary>
public partial class MenuPermissionItem : ObservableObject
{
    public MenuPermissionItem(
        long menuId,
        string menuCode,
        string name,
        string description,
        string glyph,
        bool isGranted)
    {
        MenuId = menuId;
        MenuCode = menuCode;
        Name = name;
        Description = description;
        Glyph = glyph;
        _isGranted = isGranted;
    }

    /// <summary>菜单主键。</summary>
    public long MenuId { get; }

    /// <summary>菜单编码（与导航栏 Key 对应，如 Monitor）。</summary>
    public string MenuCode { get; }

    /// <summary>菜单名称。</summary>
    public string Name { get; }

    /// <summary>菜单功能说明。</summary>
    public string Description { get; }

    /// <summary>菜单图标字符。</summary>
    public string Glyph { get; }

    /// <summary>是否授予该用户此菜单。</summary>
    [ObservableProperty]
    private bool _isGranted;
}
