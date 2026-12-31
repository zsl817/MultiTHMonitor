using MultiTHMonitor.Core.Entities;

namespace MultiTHMonitor.BLL.Interfaces;

/// <summary>
/// 菜单业务接口：菜单的增删改查（通常由超级管理员维护）。
/// </summary>
public interface IMenuService
{
    /// <summary>查询全部菜单（按排序号）。</summary>
    Task<IReadOnlyList<MenuEntity>> GetAllAsync(CancellationToken cancellationToken = default);

    /// <summary>按主键查询菜单。</summary>
    Task<MenuEntity?> GetByIdAsync(long id, CancellationToken cancellationToken = default);

    /// <summary>新增菜单。</summary>
    Task<MenuEntity> CreateAsync(MenuEntity menu, CancellationToken cancellationToken = default);

    /// <summary>更新菜单。</summary>
    Task UpdateAsync(MenuEntity menu, CancellationToken cancellationToken = default);

    /// <summary>删除菜单（级联删除关联权限）。</summary>
    Task DeleteAsync(long id, CancellationToken cancellationToken = default);
}
