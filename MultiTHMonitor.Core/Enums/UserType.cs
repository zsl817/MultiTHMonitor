namespace MultiTHMonitor.Core.Enums;

/// <summary>
/// 用户类型：用于区分普通用户与超级管理员（不引入角色表）。
/// </summary>
public enum UserType
{
    /// <summary>普通用户：只能看到被授权的菜单。</summary>
    Normal = 0,

    /// <summary>超级管理员：拥有全部菜单权限，并可为用户配置权限。</summary>
    SuperAdmin = 1,
}
