using MultiTHMonitor.Core.Entities;
using MultiTHMonitor.Core.Enums;

namespace MultiTHMonitor.ViewModel.ViewModels;

/// <summary>
/// 用户管理页的列表行模型：从 <see cref="UserEntity"/> 拷贝展示所需字段，
/// 与数据库实体解耦（列表只读展示，所有修改统一走业务服务的编辑接口，避免脏跟踪）。
/// </summary>
public sealed class UserRowViewModel
{
    public UserRowViewModel(UserEntity entity, bool isSelf)
    {
        Id = entity.Id;
        UserName = entity.UserName;
        DisplayName = entity.DisplayName;
        UserType = entity.UserType;
        IsEnabled = entity.IsEnabled;
        Remark = entity.Remark;
        CreatedAt = entity.CreatedAt;
        IsSelf = isSelf;
    }

    /// <summary>用户主键。</summary>
    public long Id { get; }

    /// <summary>登录用户名。</summary>
    public string UserName { get; }

    /// <summary>显示名称。</summary>
    public string DisplayName { get; }

    /// <summary>用户类型（普通用户 / 超级管理员）。</summary>
    public UserType UserType { get; }

    /// <summary>是否启用。</summary>
    public bool IsEnabled { get; }

    /// <summary>备注。</summary>
    public string? Remark { get; }

    /// <summary>创建时间。</summary>
    public DateTime CreatedAt { get; }

    /// <summary>是否为当前登录账号（不允许删除 / 禁用 / 降级自己）。</summary>
    public bool IsSelf { get; }

    /// <summary>是否超级管理员。</summary>
    public bool IsSuperAdmin => UserType == UserType.SuperAdmin;

    /// <summary>是否普通用户。</summary>
    public bool IsNormal => !IsSuperAdmin;

    /// <summary>角色显示文本。</summary>
    public string RoleText => IsSuperAdmin ? "超级管理员" : "普通用户";

    /// <summary>状态显示文本。</summary>
    public string StatusText => IsEnabled ? "已启用" : "已禁用";

    /// <summary>优先显示名称，未填写时退回用户名。</summary>
    public string DisplayNameOrUserName => string.IsNullOrWhiteSpace(DisplayName) ? UserName : DisplayName;

    /// <summary>账号显示文本（带 @ 前缀）。</summary>
    public string AccountText => "@" + UserName;

    /// <summary>头像首字。</summary>
    public string AvatarText
    {
        get
        {
            var source = string.IsNullOrWhiteSpace(DisplayName) ? UserName : DisplayName.Trim();
            return source.Length > 0 ? source[..1].ToUpperInvariant() : "?";
        }
    }

    /// <summary>备注显示文本（为空时显示破折号）。</summary>
    public string RemarkText => string.IsNullOrWhiteSpace(Remark) ? "—" : Remark!;

    /// <summary>创建时间显示文本。</summary>
    public string CreatedAtText => CreatedAt.ToString("yyyy-MM-dd HH:mm");

    /// <summary>启用 / 禁用按钮文本。</summary>
    public string ToggleEnableText => IsEnabled ? "禁用" : "启用";
}
