using CommunityToolkit.Mvvm.ComponentModel;

namespace MultiTHMonitor.ViewModel.Main;

/// <summary>
/// 导航菜单项：用于公共导航栏的数据绑定。
/// </summary>
public partial class NavMenuItem : ObservableObject
{
    /// <summary>菜单唯一键（用于页面切换路由）。</summary>
    public string Key { get; set; } = string.Empty;

    /// <summary>菜单显示标题。</summary>
    public string Title { get; set; } = string.Empty;

    /// <summary>是否选中（当前激活菜单）。</summary>
    [ObservableProperty]
    private bool _isSelected;
}
