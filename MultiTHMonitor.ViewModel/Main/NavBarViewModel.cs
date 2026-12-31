using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using MultiTHMonitor.Core.Entities;
using MultiTHMonitor.ViewModel.Base;

namespace MultiTHMonitor.ViewModel.Main;

/// <summary>
/// 公共导航栏视图模型：管理菜单项与选中状态，触发导航切换。
/// 菜单由数据库动态加载（通过 <see cref="LoadMenus"/> 注入）。
/// </summary>
public partial class NavBarViewModel : ViewModelBase
{
    /// <summary>导航菜单集合。</summary>
    public ObservableCollection<NavMenuItem> MenuItems { get; } = new();

    /// <summary>当前选中菜单项。</summary>
    [ObservableProperty]
    private NavMenuItem? _selectedItem;

    /// <summary>导航切换事件（携带目标菜单 Key）。</summary>
    public event EventHandler<string>? Navigated;

    /// <summary>
    /// 从数据库菜单列表构建导航项，并默认选中第一个。
    /// </summary>
    /// <param name="menus">数据库中的菜单（已按 SortOrder 排序）。</param>
    public void LoadMenus(IEnumerable<MenuEntity> menus)
    {
        MenuItems.Clear();
        foreach (var menu in menus.Where(m => m.IsEnabled))
        {
            MenuItems.Add(new NavMenuItem { Key = menu.MenuCode, Title = menu.Name });
        }

        // 默认选中第一个
        if (MenuItems.Count > 0)
        {
            SelectMenu(MenuItems[0].Key);
        }
    }

    /// <summary>根据 Key 选中菜单并触发导航。</summary>
    public void SelectMenu(string key)
    {
        foreach (var item in MenuItems)
        {
            item.IsSelected = item.Key == key;
        }

        SelectedItem = MenuItems.FirstOrDefault(m => m.Key == key);
    }

    /// <summary>菜单点击命令（由导航栏控件绑定）。</summary>
    [RelayCommand]
    private void Navigate(NavMenuItem? item)
    {
        if (item is null)
        {
            return;
        }

        SelectMenu(item.Key);
        Navigated?.Invoke(this, item.Key);
    }
}
