using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using MultiTHMonitor.BLL.Interfaces;
using MultiTHMonitor.Core.Entities;
using MultiTHMonitor.ViewModel.Base;

namespace MultiTHMonitor.ViewModel.Main;

/// <summary>
/// 登录窗口视图模型：调用用户服务进行用户名密码登录。
/// </summary>
public partial class LoginViewModel : ViewModelBase
{
    private readonly IAuthService _authService;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(LoginCommand))]
    private string _userName = "admin";

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(LoginCommand))]
    private string _password = "admin";

    [ObservableProperty]
    private string _errorMessage = string.Empty;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(LoginCommand))]
    private bool _isLoggingIn;

    /// <summary>登录成功事件（携带登录成功的用户）。</summary>
    public event EventHandler<UserEntity>? LoginSucceeded;

    /// <summary>请求退出应用事件（登录窗口关闭按钮）。</summary>
    public event EventHandler? ExitRequested;

    public LoginViewModel(IAuthService authService)
    {
        _authService = authService;
    }

    private bool CanLogin() => !IsLoggingIn
                                && !string.IsNullOrWhiteSpace(UserName)
                                && !string.IsNullOrWhiteSpace(Password);

    /// <summary>登录命令。</summary>
    [RelayCommand(CanExecute = nameof(CanLogin))]
    private async Task LoginAsync()
    {
        try
        {
            IsLoggingIn = true;
            ErrorMessage = string.Empty;

            var user = await _authService.LoginAsync(UserName.Trim(), Password);

            if (user is null)
            {
                ErrorMessage = "用户名或密码错误，或账号已被禁用。";
                return;
            }

            LoginSucceeded?.Invoke(this, user);
        }
        finally
        {
            IsLoggingIn = false;
        }
    }

    /// <summary>退出应用命令。</summary>
    [RelayCommand]
    private void Exit() => ExitRequested?.Invoke(this, EventArgs.Empty);
}
