using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using MultiTHMonitor.ViewModel.Dialogs;

namespace MultiTHMonitor.Wpf.Dialogs;

/// <summary>
/// 用户新增 / 编辑弹窗视图：PasswordBox 不支持直接绑定，这里手动同步到视图模型；
/// 打开后自动聚焦用户名输入框，Esc 关闭弹窗。
/// </summary>
public partial class UserEditDialog : UserControl
{
    public UserEditDialog()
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
        if (sender is PasswordBox pb && DataContext is UserEditDialogViewModel vm)
        {
            vm.Password = pb.Password;
        }
    }

    /// <summary>Esc 关闭弹窗。</summary>
    private void Dialog_PreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Escape && DataContext is UserEditDialogViewModel vm)
        {
            e.Handled = true;
            vm.CloseCommand.Execute(null);
        }
    }
}
