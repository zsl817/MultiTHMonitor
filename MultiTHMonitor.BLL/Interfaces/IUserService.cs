using MultiTHMonitor.Core.Entities;

namespace MultiTHMonitor.BLL.Interfaces;

/// <summary>
/// 用户与权限业务接口：用户 CRUD、登录鉴权、菜单权限配置与查询。
/// </summary>
public interface IUserService
{
    // ===== 用户 CRUD =====

    /// <summary>按用户名查询用户。</summary>
    Task<UserEntity?> GetByUserNameAsync(string userName, CancellationToken cancellationToken = default);

    /// <summary>按主键查询用户。</summary>
    Task<UserEntity?> GetByIdAsync(long id, CancellationToken cancellationToken = default);

    /// <summary>查询全部用户。</summary>
    Task<IReadOnlyList<UserEntity>> GetAllAsync(CancellationToken cancellationToken = default);

    /// <summary>新增用户（可同时赋予初始菜单权限）。</summary>
    /// <param name="user">用户。</param>
    /// <param name="menuIds">要授权的菜单主键集合，可为空。</param>
    Task<UserEntity> CreateAsync(UserEntity user, IEnumerable<long>? menuIds = null, CancellationToken cancellationToken = default);

    /// <summary>更新用户基础信息。</summary>
    Task UpdateAsync(UserEntity user, CancellationToken cancellationToken = default);

    /// <summary>重置用户密码（仅更新密码哈希，不修改其他账号信息）。</summary>
    /// <param name="id">用户主键。</param>
    /// <param name="newPassword">新密码明文（长度 3 ~ 32 位）。</param>
    Task ResetPasswordAsync(long id, string newPassword, CancellationToken cancellationToken = default);

    /// <summary>删除用户（级联删除其权限关联）。</summary>
    Task DeleteAsync(long id, CancellationToken cancellationToken = default);

    // ===== 权限配置（仅超级管理员可调用） =====

    /// <summary>查询某用户可见的菜单列表（超级管理员返回全部）。</summary>
    Task<IReadOnlyList<MenuEntity>> GetMenusAsync(long userId, CancellationToken cancellationToken = default);

    /// <summary>查询某用户可见的菜单编码集合。</summary>
    Task<IReadOnlyList<string>> GetMenuCodesAsync(long userId, CancellationToken cancellationToken = default);

    /// <summary>判断某用户是否拥有指定菜单编码的权限。</summary>
    Task<bool> HasPermissionAsync(long userId, string menuCode, CancellationToken cancellationToken = default);

    /// <summary>授予某用户菜单权限（覆盖式设置）。</summary>
    Task GrantPermissionsAsync(long userId, IEnumerable<long> menuIds, CancellationToken cancellationToken = default);

    /// <summary>追加授予某用户单个菜单权限。</summary>
    Task AddPermissionAsync(long userId, long menuId, CancellationToken cancellationToken = default);

    /// <summary>撤销某用户单个菜单权限。</summary>
    Task RevokePermissionAsync(long userId, long menuId, CancellationToken cancellationToken = default);

    /// <summary>撤销某用户全部菜单权限。</summary>
    Task RevokeAllPermissionsAsync(long userId, CancellationToken cancellationToken = default);
}
