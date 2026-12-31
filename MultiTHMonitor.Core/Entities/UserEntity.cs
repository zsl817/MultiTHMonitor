using MultiTHMonitor.Core.Helpers;
using MultiTHMonitor.Core.Enums;

namespace MultiTHMonitor.Core.Entities;

/// <summary>
/// 用户实体：系统登录账户，通过 UserType 字段区分普通用户与超级管理员。
/// </summary>
public class UserEntity : EntityBase
{
    /// <summary>登录用户名（唯一）。</summary>
    public string UserName { get; set; } = string.Empty;

    /// <summary>登录密码（建议存储加盐哈希，示例用明文仅为演示，生产请务必哈希）。</summary>
    public string Password { get; set; } = string.Empty;

    /// <summary>显示名称。</summary>
    public string DisplayName { get; set; } = string.Empty;

    /// <summary>用户类型：普通用户 / 超级管理员。</summary>
    public UserType UserType { get; set; } = UserType.Normal;

    /// <summary>是否启用（禁用后不可登录）。</summary>
    public bool IsEnabled { get; set; } = true;

    /// <summary>创建时间。</summary>
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    /// <summary>备注。</summary>
    public string? Remark { get; set; }
}
