using MultiTHMonitor.BLL.Interfaces;
using MultiTHMonitor.Core.Entities;
using MultiTHMonitor.Core.Enums;
using MultiTHMonitor.Core.Helpers;
using MultiTHMonitor.DAL.Repositories;

namespace MultiTHMonitor.BLL.Services;

/// <summary>
/// 用户与权限业务实现。
/// </summary>
public class UserService : IUserService
{
    private readonly IRepository<UserEntity> _userRepository;
    private readonly IRepository<MenuEntity> _menuRepository;
    private readonly IRepository<UserMenuPermissionEntity> _permissionRepository;

    public UserService(
        IRepository<UserEntity> userRepository,
        IRepository<MenuEntity> menuRepository,
        IRepository<UserMenuPermissionEntity> permissionRepository)
    {
        _userRepository = userRepository;
        _menuRepository = menuRepository;
        _permissionRepository = permissionRepository;
    }

    // ===== 用户 CRUD =====

    public Task<UserEntity?> GetByUserNameAsync(string userName, CancellationToken cancellationToken = default)
    { 
       return Task.FromResult(_userRepository.Find(u => u.UserName == userName).FirstOrDefault());
    }

    public async Task<UserEntity?> GetByIdAsync(long id, CancellationToken cancellationToken = default)
    { 
        return await _userRepository.GetByIdAsync(id, cancellationToken).ConfigureAwait(false); 
    }

    public Task<IReadOnlyList<UserEntity>> GetAllAsync(CancellationToken cancellationToken = default)
    {  
        return Task.FromResult<IReadOnlyList<UserEntity>>(
            _userRepository.Find(orderBy: q => q.OrderBy(x => x.Id)).ToList()); 
    
    }

    public async Task<UserEntity> CreateAsync(UserEntity user,IEnumerable<long>? menuIds = null,CancellationToken cancellationToken = default)
    {
        ValidateUserFields(user.UserName, user.DisplayName, user.Remark);
        user.UserName = (user.UserName ?? string.Empty).Trim();
        if (string.IsNullOrEmpty(user.Password) || user.Password.Length < 3 || user.Password.Length > 32)
        {
            throw new InvalidOperationException("密码长度需为 3 ~ 32 位。");
        }

        // 用户名唯一性校验
        if (_userRepository.Any(u => u.UserName == user.UserName))
        {
            throw new InvalidOperationException($"用户名 '{user.UserName}' 已存在。");
        }

        // 密码加盐哈希后存储
        user.Password = PasswordHasher.Hash(user.Password);

        await _userRepository.AddAsync(user, cancellationToken).ConfigureAwait(false);
        await _userRepository.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

        if (menuIds is not null)
        {
            await GrantPermissionsAsync(user.Id, menuIds, cancellationToken).ConfigureAwait(false);
        }

        return user;
    }

    public async Task UpdateAsync(UserEntity user, CancellationToken cancellationToken = default)
    {
        ValidateUserFields(user.UserName, user.DisplayName, user.Remark);
        user.UserName = (user.UserName ?? string.Empty).Trim();
        if (!string.IsNullOrEmpty(user.Password) && (user.Password.Length < 3 || user.Password.Length > 32))
        {
            throw new InvalidOperationException("密码长度需为 3 ~ 32 位。");
        }

        var existing = await _userRepository.GetByIdAsync(user.Id, cancellationToken).ConfigureAwait(false)
            ?? throw new InvalidOperationException($"用户（Id={user.Id}）不存在。");

        // 用户名变更时校验唯一性
        if (existing.UserName != user.UserName
            && _userRepository.Any(u => u.UserName == user.UserName))
        {
            throw new InvalidOperationException($"用户名 '{user.UserName}' 已存在。");
        }

        existing.UserName = user.UserName;
        existing.DisplayName = user.DisplayName;
        existing.UserType = user.UserType;
        existing.IsEnabled = user.IsEnabled;
        existing.Remark = user.Remark;
        if (!string.IsNullOrEmpty(user.Password))
        {
            existing.Password = PasswordHasher.Hash(user.Password);
        }

        _userRepository.Update(existing);
        await _userRepository.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
    }

    public async Task ResetPasswordAsync(long id, string newPassword, CancellationToken cancellationToken = default)
    {
        var password = newPassword ?? string.Empty;
        if (password.Length < 3 || password.Length > 32)
        {
            throw new InvalidOperationException("密码长度需为 3 ~ 32 位。");
        }

        var existing = await _userRepository.GetByIdAsync(id, cancellationToken).ConfigureAwait(false)
            ?? throw new InvalidOperationException($"用户（Id={id}）不存在。");

        existing.Password = PasswordHasher.Hash(password);
        _userRepository.Update(existing);
        await _userRepository.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
    }

    public async Task DeleteAsync(long id, CancellationToken cancellationToken = default)
    {
        var existing = await _userRepository.GetByIdAsync(id, cancellationToken).ConfigureAwait(false)
            ?? throw new InvalidOperationException($"用户（Id={id}）不存在。");

        // 业务层兜底：超级管理员账号一律不可删除（避免绕过界面直接调用服务层造成无管理员可用）
        if (IsSuperAdmin(existing))
        {
            throw new InvalidOperationException("超级管理员账号不可删除。");
        }

        // 级联删除权限关联（按主键删除，避免与已跟踪实例冲突）
        foreach (var p in _permissionRepository.Find(p => p.UserId == id))
        {
            _permissionRepository.Remove(p.Id);
        }

        _userRepository.Remove(id);
        await _userRepository.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
    }

    // ===== 权限 =====

    /// <summary>判断用户是否为超级管理员（内部辅助）。</summary>
    private static bool IsSuperAdmin(UserEntity user) => user.UserType == UserType.SuperAdmin;

    /// <summary>业务层兜底校验：用户名 / 显示名称 / 备注（与界面输入规则保持一致，防止绕过界面写入非法数据）。</summary>
    private static void ValidateUserFields(string? userName, string? displayName, string? remark)
    {
        var name = userName?.Trim() ?? string.Empty;
        if (name.Length < 2 || name.Length > 32)
        {
            throw new InvalidOperationException("用户名长度需为 2 ~ 32 个字符。");
        }

        if (name.Any(char.IsWhiteSpace))
        {
            throw new InvalidOperationException("用户名不能包含空格。");
        }

        if ((displayName?.Trim().Length ?? 0) > 32)
        {
            throw new InvalidOperationException("显示名称不能超过 32 个字符。");
        }

        if ((remark?.Trim().Length ?? 0) > 100)
        {
            throw new InvalidOperationException("备注不能超过 100 个字符。");
        }
    }

    public async Task<IReadOnlyList<MenuEntity>> GetMenusAsync(long userId, CancellationToken cancellationToken = default)
    {
        var user = await GetByIdAsync(userId, cancellationToken).ConfigureAwait(false)
            ?? throw new InvalidOperationException($"用户（Id={userId}）不存在。");

        // 超级管理员拥有全部菜单
        if (IsSuperAdmin(user))
        {
            return await _menuRepository.GetAllAsync(cancellationToken).ConfigureAwait(false);
        }

        var menuIds = _permissionRepository
            .Find(p => p.UserId == userId)
            .Select(p => p.MenuId)
            .ToList();

        if (menuIds.Count == 0)
        {
            return Array.Empty<MenuEntity>();
        }

        return _menuRepository
            .Find(m => menuIds.Contains(m.Id) && m.IsEnabled,
                  orderBy: q => q.OrderBy(m => m.SortOrder).ThenBy(m => m.Id))
            .ToList();
    }

    public async Task<IReadOnlyList<string>> GetMenuCodesAsync(long userId, CancellationToken cancellationToken = default)
    {
        var menus = await GetMenusAsync(userId, cancellationToken).ConfigureAwait(false);
        return menus.Select(m => m.MenuCode).ToList();
    }

    public async Task<bool> HasPermissionAsync(long userId, string menuCode, CancellationToken cancellationToken = default)
    {
        var user = await GetByIdAsync(userId, cancellationToken).ConfigureAwait(false);
        if (user is null)
        {
            return false;
        }

        if (IsSuperAdmin(user))
        {
            return true;
        }

        return _permissionRepository
            .Find(p => p.UserId == userId)
            .Select(p => p.MenuId)
            .Any(menuId =>
            {
                var menu = _menuRepository.GetById(menuId);
                return menu is not null && menu.MenuCode == menuCode && menu.IsEnabled;
            });
    }

    public async Task GrantPermissionsAsync(long userId, IEnumerable<long> menuIds, CancellationToken cancellationToken = default)
    {
        var user = await GetByIdAsync(userId, cancellationToken).ConfigureAwait(false)
            ?? throw new InvalidOperationException($"用户（Id={userId}）不存在。");

        // 超级管理员无需配置权限
        if (IsSuperAdmin(user))
        {
            return;
        }

        // 覆盖式：先清空再授予（按主键删除，避免与已跟踪实例冲突）
        foreach (var p in _permissionRepository.Find(p => p.UserId == userId))
        {
            _permissionRepository.Remove(p.Id);
        }

        foreach (var menuId in menuIds.Distinct())
        {
            _permissionRepository.Add(new UserMenuPermissionEntity
            {
                UserId = userId,
                MenuId = menuId,
                GrantedAt = DateTime.UtcNow,
            });
        }

        await _permissionRepository.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
    }

    public async Task AddPermissionAsync(long userId, long menuId, CancellationToken cancellationToken = default)
    {
        // 已存在则不重复添加
        if (_permissionRepository.Any(p => p.UserId == userId && p.MenuId == menuId))
        {
            return;
        }

        _permissionRepository.Add(new UserMenuPermissionEntity
        {
            UserId = userId,
            MenuId = menuId,
            GrantedAt = DateTime.UtcNow,
        });
        await _permissionRepository.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
    }

    public async Task RevokePermissionAsync(long userId, long menuId, CancellationToken cancellationToken = default)
    {
        var item = _permissionRepository
            .Find(p => p.UserId == userId && p.MenuId == menuId)
            .FirstOrDefault();

        if (item is not null)
        {
            _permissionRepository.Remove(item.Id);
            await _permissionRepository.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        }
    }

    public async Task RevokeAllPermissionsAsync(long userId, CancellationToken cancellationToken = default)
    {
        foreach (var p in _permissionRepository.Find(p => p.UserId == userId))
        {
            _permissionRepository.Remove(p.Id);
        }

        await _permissionRepository.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
    }
}
