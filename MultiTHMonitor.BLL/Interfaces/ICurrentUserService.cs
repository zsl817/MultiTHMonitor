using MultiTHMonitor.Core.Entities;

namespace MultiTHMonitor.BLL.Interfaces;

/// <summary>
/// 当前登录用户会话：保存登录成功后的用户信息，供业务层（如日志记录）自动获取操作人员。
/// 整个应用进程内单例，登录时写入、切换账号/注销时清空。
/// </summary>
public interface ICurrentUserService
{
    /// <summary>当前登录用户（未登录为 null）。</summary>
    UserEntity? User { get; }

    /// <summary>当前登录用户主键（未登录为 null）。</summary>
    long? UserId { get; }

    /// <summary>当前登录用户显示名称（显示名称为空时回退为用户名；未登录为空串）。</summary>
    string DisplayName { get; }

    /// <summary>登录成功后设置当前用户。</summary>
    void SetUser(UserEntity? user);

    /// <summary>退出登录 / 切换账号时清空当前用户。</summary>
    void Clear();
}
