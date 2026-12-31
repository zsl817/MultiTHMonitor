using MultiTHMonitor.BLL.Interfaces;
using MultiTHMonitor.Core.Entities;
using MultiTHMonitor.DAL.Repositories;

namespace MultiTHMonitor.BLL.Services;

/// <summary>
/// 菜单业务实现。
/// </summary>
public class MenuService : IMenuService
{
    private readonly IRepository<MenuEntity> _menuRepository;
    private readonly IRepository<UserMenuPermissionEntity> _permissionRepository;

    public MenuService(
        IRepository<MenuEntity> menuRepository,
        IRepository<UserMenuPermissionEntity> permissionRepository)
    {
        _menuRepository = menuRepository;
        _permissionRepository = permissionRepository;
    }

    public Task<IReadOnlyList<MenuEntity>> GetAllAsync(CancellationToken cancellationToken = default)
    {
        return Task.FromResult<IReadOnlyList<MenuEntity>>(
            _menuRepository.Find(orderBy: q => q.OrderBy(m => m.SortOrder).ThenBy(m => m.Id)).ToList());
    }

    public async Task<MenuEntity?> GetByIdAsync(long id, CancellationToken cancellationToken = default)
    { 
        return await _menuRepository.GetByIdAsync(id, cancellationToken).ConfigureAwait(false); 
    
    }

    public async Task<MenuEntity> CreateAsync(MenuEntity menu, CancellationToken cancellationToken = default)
    {
        if (_menuRepository.Any(m => m.MenuCode == menu.MenuCode))
        {
            throw new InvalidOperationException($"菜单编码 '{menu.MenuCode}' 已存在。");
        }

        await _menuRepository.AddAsync(menu, cancellationToken).ConfigureAwait(false);
        await _menuRepository.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        return menu;
    }

    public async Task UpdateAsync(MenuEntity menu, CancellationToken cancellationToken = default)
    {
        var existing = await _menuRepository.GetByIdAsync(menu.Id, cancellationToken).ConfigureAwait(false)
            ?? throw new InvalidOperationException($"菜单（Id={menu.Id}）不存在。");

        if (existing.MenuCode != menu.MenuCode
            && _menuRepository.Any(m => m.MenuCode == menu.MenuCode))
        {
            throw new InvalidOperationException($"菜单编码 '{menu.MenuCode}' 已存在。");
        }

        existing.MenuCode = menu.MenuCode;
        existing.Name = menu.Name;
        existing.ParentId = menu.ParentId;
        existing.Url = menu.Url;
        existing.Icon = menu.Icon;
        existing.SortOrder = menu.SortOrder;
        existing.IsEnabled = menu.IsEnabled;

        _menuRepository.Update(existing);
        await _menuRepository.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
    }

    public async Task DeleteAsync(long id, CancellationToken cancellationToken = default)
    {
        // 级联删除关联权限（按主键删除，避免与已跟踪实例冲突）
        foreach (var p in _permissionRepository.Find(p => p.MenuId == id))
        {
            _permissionRepository.Remove(p.Id);
        }

        _menuRepository.Remove(id);
        await _menuRepository.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
    }
}
