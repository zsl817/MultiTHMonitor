using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace MultiTHMonitor.ViewModel.Dialogs;

/// <summary>
/// 重置密码弹窗提交的数据载体。
/// </summary>
public sealed class ResetPasswordModel
{
    /// <summary>目标用户主键。</summary>
    public long UserId { get; init; }

    /// <summary>目标用户登录名（日志用）。</summary>
    public string UserName { get; init; } = string.Empty;

    /// <summary>新密码明文（仅用于本次提交，落库前由业务层加盐哈希）。</summary>
    public string Password { get; init; } = string.Empty;
}

/// <summary>
/// 重置密码弹窗视图模型：
/// 输入新密码并二次确认，校验通过后回调页面视图模型落库；
/// 支持一键填入默认密码，重置成功关闭弹窗，失败保留弹窗并显示错误。
/// </summary>
public partial class ResetPasswordDialogViewModel : DialogViewModelBase
{
    /// <summary>提交回调：返回 null 表示成功，返回字符串表示失败原因。</summary>
    private readonly Func<ResetPasswordModel, Task<string?>> _reset;

    /// <summary>建议的默认重置密码。</summary>
    public const string DefaultPasswordValue = "123456";

    /// <summary>默认密码提示文本（按钮展示用）。</summary>
    public string DefaultPasswordHint => $"填入默认密码 {DefaultPasswordValue}";

    /// <summary>弹窗标题。</summary>
    public string Title => "重置密码";

    /// <summary>英文副标题（装饰用）。</summary>
    public string Subtitle => "RESET PASSWORD";

    /// <summary>目标用户主键。</summary>
    public long UserId { get; }

    /// <summary>目标用户登录名。</summary>
    public string UserName { get; }

    /// <summary>目标用户显示名称。</summary>
    public string DisplayName { get; }

    /// <summary>目标账号展示文本。</summary>
    public string TargetText => $"{DisplayName}（{UserName}）";

    /// <summary>新密码（明文，仅用于本次提交）。</summary>
    [ObservableProperty]
    private string _newPassword = string.Empty;

    /// <summary>确认新密码。</summary>
    [ObservableProperty]
    private string _confirmPassword = string.Empty;

    /// <summary>校验或保存错误提示（空字符串表示无错误）。</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasError))]
    private string _errorText = string.Empty;

    /// <summary>是否正在提交（期间禁用表单与按钮）。</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsIdle))]
    private bool _isBusy;

    /// <summary>是否有错误提示。</summary>
    public bool HasError => !string.IsNullOrEmpty(ErrorText);

    /// <summary>是否空闲（可编辑 / 可点击）。</summary>
    public bool IsIdle => !IsBusy;

    public ResetPasswordDialogViewModel(long userId, string userName, string displayName, Func<ResetPasswordModel, Task<string?>> reset)
    {
        UserId = userId;
        UserName = userName;
        DisplayName = string.IsNullOrWhiteSpace(displayName) ? userName : displayName;
        _reset = reset;
    }

    partial void OnNewPasswordChanged(string value) => ClearError();

    partial void OnConfirmPasswordChanged(string value) => ClearError();

    private void ClearError()
    {
        if (HasError)
        {
            ErrorText = string.Empty;
        }
    }

    /// <summary>一键填入默认密码（两栏同时填充）。</summary>
    [RelayCommand]
    private void FillDefault()
    {
        NewPassword = DefaultPasswordValue;
        ConfirmPassword = DefaultPasswordValue;
    }

    /// <summary>确认重置：前端校验 → 回调落库，成功关闭弹窗，失败保留弹窗并提示。</summary>
    [RelayCommand]
    private async Task ConfirmAsync()
    {
        if (IsBusy) return;

        var password = NewPassword ?? string.Empty;
        if (password.Length == 0)
        {
            ErrorText = "请输入新密码";
            return;
        }

        if (password.Length < 3 || password.Length > 32)
        {
            ErrorText = "密码长度需为 3 ~ 32 位";
            return;
        }

        var confirm = ConfirmPassword ?? string.Empty;
        if (confirm.Length == 0)
        {
            ErrorText = "请再次输入新密码进行确认";
            return;
        }

        if (!string.Equals(password, confirm, StringComparison.Ordinal))
        {
            ErrorText = "两次输入的密码不一致";
            return;
        }

        IsBusy = true;
        try
        {
            var error = await _reset(new ResetPasswordModel
            {
                UserId = UserId,
                UserName = UserName,
                Password = password,
            });

            if (error is null)
            {
                CloseCommand.Execute(null);
            }
            else
            {
                ErrorText = error;
            }
        }
        catch (Exception ex)
        {
            ErrorText = $"重置失败：{ex.Message}";
        }
        finally
        {
            IsBusy = false;
        }
    }

    /// <summary>取消：关闭弹窗，不做任何修改。</summary>
    [RelayCommand]
    private void Cancel() => CloseCommand.Execute(null);
}
