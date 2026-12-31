using MultiTHMonitor.BLL.Interfaces;
using MultiTHMonitor.Core.Enums;
using MultiTHMonitor.Core.Helpers;
using MultiTHMonitor.Core.Entities;
using MultiTHMonitor.DAL.Repositories;

namespace MultiTHMonitor.BLL.Services;

/// <summary>
/// 认证服务实现：登录鉴权。
/// </summary>
public class AuthService : IAuthService
{
    private readonly IRepository<UserEntity> _userRepository;

    public AuthService(IRepository<UserEntity> userRepository)
    {
        _userRepository = userRepository;
    }

    /// <summary>登录：校验用户名、密码哈希与账号启用状态。</summary>
    public Task<UserEntity?> LoginAsync(string userName, string password, CancellationToken cancellationToken = default)
    {
        var user = _userRepository.Find(u => u.UserName == userName && u.IsEnabled).FirstOrDefault();

        if (user is null || !PasswordHasher.Verify(password, user.Password))
        {
            return Task.FromResult<UserEntity?>(null);
        }

        return Task.FromResult<UserEntity?>(user);
    }

    public bool IsSuperAdmin(UserEntity user) => user.UserType == UserType.SuperAdmin;
}
