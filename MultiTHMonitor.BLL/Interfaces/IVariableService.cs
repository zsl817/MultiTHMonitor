using MultiTHMonitor.Core.Entities;

namespace MultiTHMonitor.BLL.Interfaces
{
    /// <summary>
    /// 变量服务接口：提供变量配置的基础增删改查与按通信组查询能力。
    /// </summary>
    public interface IVariableService
    {
        /// <summary>
        /// 根据ID获取变量。
        /// </summary>
        Task<VariableEntity?> GetByIdAsync(long id, CancellationToken cancellationToken = default);

        /// <summary>
        /// 获取所有变量。
        /// </summary>
        Task<IReadOnlyList<VariableEntity>> GetAllAsync(CancellationToken cancellationToken = default);

        /// <summary>
        /// 根据通信组ID获取该组下的所有变量。
        /// </summary>
        Task<IReadOnlyList<VariableEntity>> GetByGroupIdAsync(long groupId, CancellationToken cancellationToken = default);

        /// <summary>
        /// 根据变量名获取变量。
        /// </summary>
        Task<VariableEntity?> GetByVariableNameAsync(string variableName, CancellationToken cancellationToken = default);

        /// <summary>
        /// 创建变量。
        /// </summary>
        Task<VariableEntity> CreateAsync(VariableEntity variable, CancellationToken cancellationToken = default);

        /// <summary>
        /// 更新变量。
        /// </summary>
        Task UpdateAsync(VariableEntity variable, CancellationToken cancellationToken = default);

        /// <summary>
        /// 删除变量。
        /// </summary>
        Task DeleteAsync(long id, CancellationToken cancellationToken = default);
    }
}
