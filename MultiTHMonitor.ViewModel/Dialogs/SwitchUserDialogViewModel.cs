using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using MultiTHMonitor.BLL.Interfaces;
using MultiTHMonitor.Core.Entities;

namespace MultiTHMonitor.ViewModel.Dialogs;

/// <summary>
/// 切换账号弹窗视图模型：
/// 在主窗口内部以浮层方式完成账号切换的登录校验，不关闭主窗口；
/// 校验通过后抛出 <see cref="SwitchUserRequested"/>，由主视图模型通知窗口层按新用户重建会话。
/// </summary>
public partial class SwitchUserDialogViewModel : DialogViewModelBase
{
    private readonly IAuthService _authService;

    /// <summary>弹窗标题。</summary>
    public string Title => "切换账号";

    /// <summary>英文副标题（装饰用）。</summary>
    public string Subtitle => "SWITCH ACCOUNT";

    /// <summary>当前登录账号展示文本（如「管理员（admin）」）。</summary>
    public string CurrentUserText { get; }

    /// <summary>新账号登录用户名。</summary>
    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(ConfirmCommand))]
    private string _userName = string.Empty;

    /// <summary>新账号登录密码（明文，仅用于本次校验）。</summary>
    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(ConfirmCommand))]
    private string _password = string.Empty;

    /// <summary>校验错误提示（空字符串表示无错误）。</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasError))]
    private string _errorText = string.Empty;

    /// <summary>是否正在校验登录（期间禁用表单与按钮）。</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsIdle))]
    [NotifyCanExecuteChangedFor(nameof(ConfirmCommand))]
    private bool _isBusy;

    /// <summary>是否有错误提示。</summary>
    public bool HasError => !string.IsNullOrEmpty(ErrorText);

    /// <summary>是否空闲（可编辑 / 可点击）。</summary>
    public bool IsIdle => !IsBusy;

    /// <summary>登录校验通过：携带新登录用户，请求窗口层重建会话。</summary>
    public event EventHandler<UserEntity>? SwitchUserRequested;

    public SwitchUserDialogViewModel(IAuthService authService, string currentUserText)
    {
        _authService = authService;
        CurrentUserText = currentUserText;
    }

    partial void OnUserNameChanged(string value) => ClearError();

    partial void OnPasswordChanged(string value) => ClearError();

    private void ClearError()
    {
        if (HasError)
        {
            ErrorText = string.Empty;
        }
    }

    private bool CanConfirm() => !IsBusy
                                 && !string.IsNullOrWhiteSpace(UserName)
                                 && !string.IsNullOrWhiteSpace(Password);

    /// <summary>确认切换：校验用户名密码，通过后通知窗口层重建会话；失败保留弹窗并提示。</summary>
    [RelayCommand(CanExecute = nameof(CanConfirm))]
    private async Task ConfirmAsync()
    {
        if (IsBusy) return;

        var userName = UserName?.Trim() ?? string.Empty;
        if (userName.Length == 0)
        {
            ErrorText = "请输入用户名";
            return;
        }

        if (string.IsNullOrEmpty(Password))
        {
            ErrorText = "请输入密码";
            return;
        }

        IsBusy = true;
        try
        {
            var user = await _authService.LoginAsync(userName, Password);
            if (user is null)
            {
                ErrorText = "用户名或密码错误，或账号已被禁用";
                return;
            }

            SwitchUserRequested?.Invoke(this, user);
        }
        catch (Exception ex)
        {
            ErrorText = $"登录失败：{ex.Message}";
        }
        finally
        {
            IsBusy = false;
        }
    }

    /// <summary>取消：关闭弹窗，保持当前账号不变。</summary>
    [RelayCommand]
    private void Cancel() => CloseCommand.Execute(null);
}
