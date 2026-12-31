using System.Windows;
using System.Windows.Controls;
using MultiTHMonitor.Core.Entities;
using MultiTHMonitor.ViewModel.Main;

namespace MultiTHMonitor.Wpf.Views;

/// <summary>
/// 登录窗口：用户名密码登录，成功后触发 LoginSucceeded 事件。
/// </summary>
public partial class LoginWindow : Window
{
    private readonly LoginViewModel _viewModel;

    public LoginWindow(LoginViewModel viewModel)
    {
        InitializeComponent();
        _viewModel = viewModel;
        DataContext = viewModel;

        // 回填默认账号密码，方便测试直接点击登录
        Loaded += (_, _) =>
        {
            PasswordInput.Password = _viewModel.Password;
        };

        _viewModel.LoginSucceeded += (_, user) =>
        {
            LoginUser = user;
            DialogResult = true; // 表示登录成功
            Close();
        };

        _viewModel.ExitRequested += (_, _) =>
        {
            DialogResult = false;
            Close();
        };
    }

    /// <summary>登录成功的用户（登录成功后由 App 读取）。</summary>
    public UserEntity? LoginUser { get; private set; }

    // PasswordBox 不支持直接绑定，需手动同步到 VM
    private void PasswordInput_PasswordChanged(object sender, RoutedEventArgs e)
    {
        if (sender is PasswordBox pb)
        {
            _viewModel.Password = pb.Password;
        }
    }
}
