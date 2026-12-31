using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using MultiTHMonitor.ViewModel.Dialogs;

namespace MultiTHMonitor.Wpf.Dialogs;

/// <summary>
/// 切换账号弹窗视图：PasswordBox 不支持直接绑定，这里手动同步到视图模型；
/// 打开后自动聚焦用户名输入框，回车提交、Esc 关闭弹窗。
/// </summary>
public partial class SwitchUserDialog : UserControl
{
    public SwitchUserDialog()
    {
        InitializeComponent();
        Loaded += OnLoaded;
    }

    /// <summary>弹窗加载完成：聚焦用户名输入框。</summary>
    private void OnLoaded(object sender, RoutedEventArgs e)
    {
        UserNameBox.Focus();
        UserNameBox.SelectAll();
    }

    /// <summary>PasswordBox 密码变化时同步到视图模型。</summary>
    private void PasswordInput_PasswordChanged(object sender, RoutedEventArgs e)
    {
        if (sender is PasswordBox pb && DataContext is SwitchUserDialogViewModel vm)
        {
            vm.Password = pb.Password;
        }
    }

    /// <summary>Esc 关闭弹窗；回车等价于点击「登录并切换」。</summary>
    private void Dialog_PreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (DataContext is not SwitchUserDialogViewModel vm) return;

        if (e.Key == Key.Escape)
        {
            e.Handled = true;
            vm.CloseCommand.Execute(null);
        }
        else if (e.Key == Key.Enter && vm.ConfirmCommand.CanExecute(null))
        {
            e.Handled = true;
            vm.ConfirmCommand.Execute(null);
        }
    }
}
