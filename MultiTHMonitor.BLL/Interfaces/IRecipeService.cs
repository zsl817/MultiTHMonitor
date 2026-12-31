using MultiTHMonitor.Core.Entities;
using MultiTHMonitor.Core.Models;

namespace MultiTHMonitor.BLL.Interfaces;

/// <summary>
/// 配方管理服务：配方主/子表的增删改查，以及启用配方时把各站点高低限与报警启用写入 PLC 寄存器。
/// </summary>
public interface IRecipeService
{
    /// <summary>查询全部配方（按更新时间倒序，不含子表）。</summary>
    Task<IReadOnlyList<RecipeEntity>> GetRecipesAsync(CancellationToken cancellationToken = default);

    /// <summary>按 ID 查询配方及其站点参数子表（不存在返回 null）。</summary>
    Task<RecipeEntity?> GetRecipeAsync(long id, CancellationToken cancellationToken = default);

    /// <summary>
    /// 保存配方（Id = 0 新建，否则更新）及其全部站点参数子表。
    /// 名称重复、名称为空、配方不存在等情况抛出 <see cref="InvalidOperationException"/>（消息可直接展示）。
    /// </summary>
    /// <param name="recipe">配方主表数据（Id / Name / Description）。</param>
    /// <param name="items">站点参数子表记录（按模块号覆盖旧记录）。</param>
    Task<RecipeEntity> SaveAsync(RecipeEntity recipe, IReadOnlyList<RecipeItemEntity> items, CancellationToken cancellationToken = default);

    /// <summary>删除配方及其全部站点参数子表（不影响 PLC 中当前参数）。</summary>
    Task DeleteAsync(long id, CancellationToken cancellationToken = default);

    /// <summary>
    /// 把配方各站点参数写入 PLC（按变量表取地址与比例换算，06H 预置单寄存器）。
    /// 未连接、变量缺失、换算失败或写入失败时返回失败结果，不修改启用状态。
    /// </summary>
    Task<RecipeApplyResult> ApplyToPlcAsync(long id, CancellationToken cancellationToken = default);

    /// <summary>
    /// 启用配方：先把参数写入 PLC，全部写入成功后才把该配方标记为启用（其余配方自动停用）。
    /// </summary>
    Task<RecipeApplyResult> EnableAsync(long id, CancellationToken cancellationToken = default);

    /// <summary>停用配方（仅取消启用标记，PLC 中当前参数保持不变）。</summary>
    Task DisableAsync(long id, CancellationToken cancellationToken = default);
}
