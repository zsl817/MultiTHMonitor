using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using MultiTHMonitor.ViewModel.Dialogs;

namespace MultiTHMonitor.Wpf.Dialogs;

/// <summary>
/// 报警限值编辑弹窗视图。
/// 打开后自动聚焦输入框并全选当前值；回车 = 确定（校验后写入 PLC），Esc = 取消。
/// </summary>
public partial class LimitEditDialog : UserControl
{
    public LimitEditDialog()
    {
        InitializeComponent();
        Loaded += OnLoaded;
    }

    /// <summary>弹窗加载完成：聚焦输入框并全选，方便直接输入新值。</summary>
    private void OnLoaded(object sender, RoutedEventArgs e)
    {
        ValueTextBox.Focus();
        ValueTextBox.SelectAll();
    }

    /// <summary>输入框获得焦点时全选文本。</summary>
    private void ValueTextBox_GotKeyboardFocus(object sender, KeyboardFocusChangedEventArgs e)
    {
        if (sender is TextBox tb)
        {
            tb.SelectAll();
        }
    }

    /// <summary>输入框按键：回车确定，Esc 取消。</summary>
    private void ValueTextBox_PreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (DataContext is not LimitEditDialogViewModel vm)
        {
            return;
        }

        if (e.Key == Key.Enter)
        {
            e.Handled = true;
            if (vm.ConfirmCommand.CanExecute(null))
            {
                vm.ConfirmCommand.Execute(null);
            }
        }
        else if (e.Key == Key.Escape)
        {
            e.Handled = true;
            vm.CloseCommand.Execute(null);
        }
    }
}
