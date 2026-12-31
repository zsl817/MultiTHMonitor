using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using MultiTHMonitor.Core.Enums;

namespace MultiTHMonitor.ViewModel.Dialogs;

/// <summary>
/// 用户新增 / 编辑弹窗提交的数据载体。
/// </summary>
public sealed class UserEditModel
{
    /// <summary>用户主键（null 表示新增）。</summary>
    public long? Id { get; init; }

    /// <summary>登录用户名。</summary>
    public string UserName { get; init; } = string.Empty;

    /// <summary>显示名称。</summary>
    public string DisplayName { get; init; } = string.Empty;

    /// <summary>明文密码（编辑时留空表示不修改）。</summary>
    public string Password { get; init; } = string.Empty;

    /// <summary>用户类型。</summary>
    public UserType UserType { get; init; } = UserType.Normal;

    /// <summary>是否启用账号。</summary>
    public bool IsEnabled { get; init; } = true;

    /// <summary>备注。</summary>
    public string? Remark { get; init; }
}

/// <summary>
/// 用户新增 / 编辑弹窗视图模型：
/// 负责表单字段、前端校验（用户名、密码、长度），校验通过后回调页面视图模型落库；
/// 保存成功关闭弹窗，失败（如用户名重复）保留弹窗并显示错误信息。
/// </summary>
public partial class UserEditDialogViewModel : DialogViewModelBase
{
    /// <summary>提交回调：返回 null 表示成功，返回字符串表示失败原因。</summary>
    private readonly Func<UserEditModel, Task<string?>> _save;

    /// <summary>编辑时的用户主键（新增为 null）。</summary>
    private readonly long? _editId;

    /// <summary>是否为编辑已有用户。</summary>
    public bool IsEdit { get; }

    /// <summary>弹窗标题。</summary>
    public string Title => IsEdit ? "编辑用户" : "新增用户";

    /// <summary>英文副标题（装饰用）。</summary>
    public string Subtitle => IsEdit ? "EDIT USER" : "CREATE USER";

    /// <summary>密码输入提示。</summary>
    public string PasswordHint => IsEdit ? "留空表示不修改密码" : "必填，长度 3 ~ 32 位";

    /// <summary>密码区域标签。</summary>
    public string PasswordLabel => IsEdit ? "登录密码（选填）" : "登录密码";

    /// <summary>确定按钮文本。</summary>
    public string ConfirmText => IsEdit ? "保存修改" : "创建用户";

    /// <summary>可选用户类型。</summary>
    public IReadOnlyList<string> UserTypeOptions { get; } = new[] { "普通用户", "超级管理员" };

    /// <summary>登录用户名。</summary>
    [ObservableProperty]
    private string _userName = string.Empty;

    /// <summary>显示名称。</summary>
    [ObservableProperty]
    private string _displayName = string.Empty;

    /// <summary>登录密码（明文，仅用于本次提交）。</summary>
    [ObservableProperty]
    private string _password = string.Empty;

    /// <summary>选中的用户类型文本。</summary>
    [ObservableProperty]
    private string _selectedUserType = "普通用户";

    /// <summary>是否启用账号。</summary>
    [ObservableProperty]
    private bool _isEnabled = true;

    /// <summary>备注。</summary>
    [ObservableProperty]
    private string _remark = string.Empty;

    /// <summary>校验或保存错误提示（空字符串表示无错误）。</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasError))]
    private string _errorText = string.Empty;

    /// <summary>是否正在保存（期间禁用表单与按钮）。</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsIdle))]
    private bool _isBusy;

    /// <summary>是否有错误提示。</summary>
    public bool HasError => !string.IsNullOrEmpty(ErrorText);

    /// <summary>是否空闲（可编辑 / 可点击）。</summary>
    public bool IsIdle => !IsBusy;

    public UserEditDialogViewModel(UserEditModel model, Func<UserEditModel, Task<string?>> save)
    {
        _save = save;
        _editId = model.Id;
        IsEdit = model.Id is not null;

        _userName = model.UserName;
        _displayName = model.DisplayName;
        _password = string.Empty;
        _selectedUserType = model.UserType == UserType.SuperAdmin ? "超级管理员" : "普通用户";
        _isEnabled = model.IsEnabled;
        _remark = model.Remark ?? string.Empty;
    }

    partial void OnUserNameChanged(string value) => ClearError();

    partial void OnDisplayNameChanged(string value) => ClearError();

    partial void OnPasswordChanged(string value) => ClearError();

    partial void OnSelectedUserTypeChanged(string value) => ClearError();

    partial void OnRemarkChanged(string value) => ClearError();

    private void ClearError()
    {
        if (HasError)
        {
            ErrorText = string.Empty;
        }
    }

    /// <summary>确定：前端校验 → 回调保存，成功关闭弹窗，失败保留弹窗并提示。</summary>
    [RelayCommand]
    private async Task ConfirmAsync()
    {
        if (IsBusy) return;

        var userName = UserName?.Trim() ?? string.Empty;
        if (userName.Length == 0)
        {
            ErrorText = "请输入登录用户名";
            return;
        }

        if (userName.Length < 2 || userName.Length > 32)
        {
            ErrorText = "用户名长度需为 2 ~ 32 个字符";
            return;
        }

        if (userName.Any(char.IsWhiteSpace))
        {
            ErrorText = "用户名不能包含空格";
            return;
        }

        var displayName = DisplayName?.Trim() ?? string.Empty;
        if (displayName.Length > 32)
        {
            ErrorText = "显示名称不能超过 32 个字符";
            return;
        }

        // 显示名称留空时默认使用用户名
        if (displayName.Length == 0)
        {
            displayName = userName;
        }

        var password = Password ?? string.Empty;
        if (!IsEdit && password.Length == 0)
        {
            ErrorText = "请输入登录密码";
            return;
        }

        if (password.Length > 0 && (password.Length < 3 || password.Length > 32))
        {
            ErrorText = "密码长度需为 3 ~ 32 位";
            return;
        }

        var remark = Remark?.Trim() ?? string.Empty;
        if (remark.Length > 100)
        {
            ErrorText = "备注不能超过 100 个字符";
            return;
        }

        var userType = SelectedUserType == "超级管理员" ? UserType.SuperAdmin : UserType.Normal;

        IsBusy = true;
        try
        {
            var error = await _save(new UserEditModel
            {
                Id = IsEdit ? _editId : null,
                UserName = userName,
                DisplayName = displayName,
                Password = password,
                UserType = userType,
                IsEnabled = IsEnabled,
                Remark = remark.Length == 0 ? null : remark,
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
            ErrorText = $"保存失败：{ex.Message}";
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
