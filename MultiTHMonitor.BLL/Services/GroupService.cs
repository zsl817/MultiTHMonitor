using MultiTHMonitor.BLL.Interfaces;
using MultiTHMonitor.Core.Entities;
using MultiTHMonitor.DAL.Repositories;

namespace MultiTHMonitor.BLL.Services
{
    /// <summary>
    /// 通信组服务实现：负责分组的增删改查与基本校验。
    /// </summary>
    public class GroupService : IGroupService
    {
        private readonly IRepository<GroupEntity> _groupRepository;

        public GroupService(IRepository<GroupEntity> groupRepository)
        {
            _groupRepository = groupRepository;
        }

        // ===== 通信组 CRUD =====

        /// <summary>
        /// 根据ID获取通信组。
        /// </summary>
        public async Task<GroupEntity?> GetByIdAsync(long id, CancellationToken cancellationToken = default)
        {
            return await _groupRepository.GetByIdAsync(id, cancellationToken).ConfigureAwait(false);
        }

        /// <summary>
        /// 获取所有通信组。
        /// </summary>
        public Task<IReadOnlyList<GroupEntity>> GetAllAsync(CancellationToken cancellationToken = default)
        {
            return Task.FromResult<IReadOnlyList<GroupEntity>>(
                _groupRepository.Find(orderBy: q => q.OrderBy(x => x.Id)).ToList());
        }

        /// <summary>
        /// 根据设备ID获取该设备下的所有通信组。
        /// </summary>
        public Task<IReadOnlyList<GroupEntity>> GetByDeviceIdAsync(
            long deviceId,
            CancellationToken cancellationToken = default)
        {
            return Task.FromResult<IReadOnlyList<GroupEntity>>(
                _groupRepository.Find(
                    predicate: g => g.DeviceId == deviceId,
                    orderBy: q => q.OrderBy(x => x.Id)).ToList());
        }

        /// <summary>
        /// 根据组名获取通信组。
        /// </summary>
        public Task<GroupEntity?> GetByGroupNameAsync(string groupName, CancellationToken cancellationToken = default)
        {
            return Task.FromResult(_groupRepository.Find(g => g.GroupName == groupName).FirstOrDefault());
        }

        /// <summary>
        /// 创建通信组。
        /// </summary>
        public async Task<GroupEntity> CreateAsync(GroupEntity group, CancellationToken cancellationToken = default)
        {
            // 同一设备下的组名不可重复
            if (_groupRepository.Any(g => g.DeviceId == group.DeviceId && g.GroupName == group.GroupName))
            {
                throw new InvalidOperationException(
                    $"设备（Id={group.DeviceId}）下已存在同名通信组 '{group.GroupName}'。");
            }

            await _groupRepository.AddAsync(group, cancellationToken).ConfigureAwait(false);
            await _groupRepository.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

            return group;
        }

        /// <summary>
        /// 更新通信组。
        /// </summary>
        public async Task UpdateAsync(GroupEntity group, CancellationToken cancellationToken = default)
        {
            var existing = await _groupRepository
                .GetByIdAsync(group.Id, cancellationToken)
                .ConfigureAwait(false)
                ?? throw new InvalidOperationException($"通信组（Id={group.Id}）不存在。");

            // 组名或所属设备变更时校验唯一性
            if ((existing.DeviceId != group.DeviceId || existing.GroupName != group.GroupName)
                && _groupRepository.Any(g => g.Id != group.Id
                                             && g.DeviceId == group.DeviceId
                                             && g.GroupName == group.GroupName))
            {
                throw new InvalidOperationException(
                    $"设备（Id={group.DeviceId}）下已存在同名通信组 '{group.GroupName}'。");
            }

            // 更新通信组基本信息
            existing.GroupName = group.GroupName;
            existing.DeviceId = group.DeviceId;
            existing.DeviceName = group.DeviceName;
            existing.Start = group.Start;
            existing.Length = group.Length;
            existing.StoreArea = group.StoreArea;
            existing.Remark = group.Remark;

            _groupRepository.Update(existing);

            await _groupRepository.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        }

        /// <summary>
        /// 删除通信组。
        /// </summary>
        public async Task DeleteAsync(long id, CancellationToken cancellationToken = default)
        {
            var existing = await _groupRepository
                .GetByIdAsync(id, cancellationToken)
                .ConfigureAwait(false);

            if (existing is null)
            {
                throw new InvalidOperationException($"通信组（Id={id}）不存在。");
            }

            _groupRepository.Remove(existing);

            await _groupRepository.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        }
    }
}
