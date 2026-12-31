using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using MultiTHMonitor.Core.Models;
using MultiTHMonitor.ViewModel.ViewModels;

namespace MultiTHMonitor.Wpf.Views.Pages.Config;

/// <summary>
/// 参数设置页面视图。
/// 站点报警参数支持动态设置：点击限值弹出输入弹窗，点击确定后写入 PLC（卡片上不可直接编辑）；
/// 报警启用开关切换即写入 PLC。
/// </summary>
public partial class ConfigView : UserControl
{
    public ConfigView()
    {
        InitializeComponent();
    }

    /// <summary>点击站点卡片上的限值：弹出限值编辑弹窗，输入后点击确定写入 PLC。</summary>
    private void LimitValue_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not Button btn || btn.DataContext is not StationAlarmSetting station)
        {
            return;
        }

        if (DataContext is not ConfigViewModel vm)
        {
            return;
        }

        vm.RequestLimitEdit(station, btn.Tag as string ?? string.Empty);
    }

    /// <summary>报警启用开关点击：把勾选状态写入 PLC，写入结束后按模型值同步显示（失败即恢复原状态）。</summary>
    private async void AlarmEnableCheckBox_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not CheckBox cb || cb.DataContext is not StationAlarmSetting station)
        {
            return;
        }

        if (DataContext is not ConfigViewModel vm)
        {
            return;
        }

        string field = cb.Tag as string ?? string.Empty;
        bool value = cb.IsChecked == true;

        await vm.ToggleAlarmEnableAsync(station, field, value);

        // 写入成功：模型已更新为新状态；失败：模型未变，恢复原状态
        bool actual = field == "TempEnable" ? station.TempAlarmEnabled : station.HumiAlarmEnabled;
        cb.SetCurrentValue(ToggleButton.IsCheckedProperty, actual);
    }
}
