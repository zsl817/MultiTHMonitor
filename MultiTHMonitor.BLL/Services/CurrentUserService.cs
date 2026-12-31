using MultiTHMonitor.BLL.Interfaces;
using MultiTHMonitor.Core.Entities;

namespace MultiTHMonitor.BLL.Services;

/// <summary>
/// <see cref="ICurrentUserService"/> 的默认实现：线程安全地保存当前登录用户。
/// </summary>
public sealed class CurrentUserService : ICurrentUserService
{
    private readonly object _lock = new();
    private UserEntity? _user;

    /// <inheritdoc />
    public UserEntity? User
    {
        get
        {
            lock (_lock)
            {
                return _user;
            }
        }
    }

    /// <inheritdoc />
    public long? UserId
    {
        get
        {
            lock (_lock)
            {
                return _user?.Id;
            }
        }
    }

    /// <inheritdoc />
    public string DisplayName
    {
        get
        {
            lock (_lock)
            {
                if (_user is null)
                {
                    return string.Empty;
                }

                return string.IsNullOrWhiteSpace(_user.DisplayName) ? _user.UserName : _user.DisplayName;
            }
        }
    }

    /// <inheritdoc />
    public void SetUser(UserEntity? user)
    {
        lock (_lock)
        {
            _user = user;
        }
    }

    /// <inheritdoc />
    public void Clear()
    {
        lock (_lock)
        {
            _user = null;
        }
    }
}
