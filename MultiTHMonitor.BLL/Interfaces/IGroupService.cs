using MultiTHMonitor.Core.Entities;

namespace MultiTHMonitor.BLL.Interfaces
{
    /// <summary>
    /// 通信组服务接口：提供分组的基础增删改查能力。
    /// </summary>
    public interface IGroupService
    {
        /// <summary>
        /// 根据ID获取通信组。
        /// </summary>
        Task<GroupEntity?> GetByIdAsync(long id, CancellationToken cancellationToken = default);

        /// <summary>
        /// 获取所有通信组。
        /// </summary>
        Task<IReadOnlyList<GroupEntity>> GetAllAsync(CancellationToken cancellationToken = default);

        /// <summary>
        /// 根据设备ID获取该设备下的所有通信组。
        /// </summary>
        Task<IReadOnlyList<GroupEntity>> GetByDeviceIdAsync(long deviceId, CancellationToken cancellationToken = default);

        /// <summary>
        /// 根据组名获取通信组。
        /// </summary>
        Task<GroupEntity?> GetByGroupNameAsync(string groupName, CancellationToken cancellationToken = default);

        /// <summary>
        /// 创建通信组。
        /// </summary>
        Task<GroupEntity> CreateAsync(GroupEntity group, CancellationToken cancellationToken = default);

        /// <summary>
        /// 更新通信组。
        /// </summary>
        Task UpdateAsync(GroupEntity group, CancellationToken cancellationToken = default);

        /// <summary>
        /// 删除通信组。
        /// </summary>
        Task DeleteAsync(long id, CancellationToken cancellationToken = default);
    }
}
