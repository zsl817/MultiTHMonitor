using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using MultiTHMonitor.ViewModel.Dialogs;

namespace MultiTHMonitor.Wpf.Dialogs;

/// <summary>
/// 重置密码弹窗视图：PasswordBox 不支持直接绑定，这里手动与视图模型双向同步；
/// 打开后自动聚焦新密码输入框，Esc 关闭弹窗。
/// </summary>
public partial class ResetPasswordDialog : UserControl
{
    private ResetPasswordDialogViewModel? _vm;

    public ResetPasswordDialog()
    {
        InitializeComponent();
        Loaded += OnLoaded;
        DataContextChanged += OnDataContextChanged;
    }

    /// <summary>弹窗加载完成：聚焦新密码输入框。</summary>
    private void OnLoaded(object sender, RoutedEventArgs e)
    {
        NewPasswordBox.Focus();
    }

    /// <summary>数据上下文变化：重新订阅视图模型属性变化（支持「填入默认密码」同步到密码框）。</summary>
    private void OnDataContextChanged(object sender, DependencyPropertyChangedEventArgs e)
    {
        if (_vm is not null)
        {
            _vm.PropertyChanged -= OnVmPropertyChanged;
        }

        _vm = DataContext as ResetPasswordDialogViewModel;
        if (_vm is not null)
        {
            _vm.PropertyChanged += OnVmPropertyChanged;
        }
    }

    /// <summary>视图模型改了密码字段（例如一键填入默认密码）时同步到密码框。</summary>
    private void OnVmPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (_vm is null) return;

        if (e.PropertyName == nameof(ResetPasswordDialogViewModel.NewPassword)
            && NewPasswordBox.Password != _vm.NewPassword)
        {
            NewPasswordBox.Password = _vm.NewPassword;
        }
        else if (e.PropertyName == nameof(ResetPasswordDialogViewModel.ConfirmPassword)
            && ConfirmPasswordBox.Password != _vm.ConfirmPassword)
        {
            ConfirmPasswordBox.Password = _vm.ConfirmPassword;
        }
    }

    /// <summary>新密码输入变化：同步到视图模型。</summary>
    private void NewPasswordBox_PasswordChanged(object sender, RoutedEventArgs e)
    {
        if (sender is PasswordBox pb && DataContext is ResetPasswordDialogViewModel vm)
        {
            vm.NewPassword = pb.Password;
        }
    }

    /// <summary>确认新密码输入变化：同步到视图模型。</summary>
    private void ConfirmPasswordBox_PasswordChanged(object sender, RoutedEventArgs e)
    {
        if (sender is PasswordBox pb && DataContext is ResetPasswordDialogViewModel vm)
        {
            vm.ConfirmPassword = pb.Password;
        }
    }

    /// <summary>Esc 关闭弹窗。</summary>
    private void Dialog_PreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Escape && DataContext is ResetPasswordDialogViewModel vm)
        {
            e.Handled = true;
            vm.CloseCommand.Execute(null);
        }
    }
}
