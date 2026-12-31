using MultiTHMonitor.Core.Helpers;

namespace MultiTHMonitor.Core.Entities;

/// <summary>
/// 用户菜单权限关联实体：用户与菜单的多对多授权关系。
/// </summary>
public class UserMenuPermissionEntity : EntityBase
{
    /// <summary>用户主键。</summary>
    public long UserId { get; set; }

    /// <summary>菜单主键。</summary>
    public long MenuId { get; set; }

    /// <summary>授权时间。</summary>
    public DateTime GrantedAt { get; set; } = DateTime.UtcNow;

    // 导航属性（可选，便于联查）
    public UserEntity? User { get; set; }
    public MenuEntity? Menu { get; set; }
}
