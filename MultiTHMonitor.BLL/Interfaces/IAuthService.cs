using MultiTHMonitor.Core.Entities;

namespace MultiTHMonitor.BLL.Interfaces;

/// <summary>
/// 认证服务接口：负责登录鉴权与当前登录用户状态。
/// 与用户管理（IUserService）分离，专责登录相关逻辑。
/// </summary>
public interface IAuthService
{
    /// <summary>
    /// 校验用户名密码，通过则返回登录成功的用户，失败返回 null。
    /// </summary>
    /// <param name="userName">用户名。</param>
    /// <param name="password">密码。</param>
    /// <param name="cancellationToken">取消令牌。</param>
    Task<UserEntity?> LoginAsync(string userName, string password, CancellationToken cancellationToken = default);

    /// <summary>
    /// 判断用户是否为超级管理员。
    /// </summary>
    bool IsSuperAdmin(UserEntity user);
}
