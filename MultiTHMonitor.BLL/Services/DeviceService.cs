using MultiTHMonitor.BLL.Interfaces;
using MultiTHMonitor.Core.Entities;
using MultiTHMonitor.DAL.Repositories;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Linq.Expressions;
using System.Text;
using System.Threading.Tasks;

namespace MultiTHMonitor.BLL.Services
{
    public class DeviceService : IDeviceService
    {

        private readonly IRepository<DeviceEntity> _deviceRepository;

        public DeviceService(IRepository<DeviceEntity> deviceRepository)
        {
            _deviceRepository = deviceRepository;
        }

        // ===== 设备 CRUD =====

        /// <summary>
        /// 根据设备编号获取设备。
        /// </summary>
        public Task<DeviceEntity?> GetByDeviceNoAsync(string deviceNo,CancellationToken cancellationToken = default)
        {
            return Task.FromResult(_deviceRepository.Find(d => d.DeviceNo == deviceNo).FirstOrDefault());
        }

        /// <summary>
        /// 根据ID获取设备。
        /// </summary>
        public async Task<DeviceEntity?> GetByIdAsync(long id,CancellationToken cancellationToken = default)
        {
            return await _deviceRepository.GetByIdAsync(id, cancellationToken).ConfigureAwait(false);
        }

        /// <summary>
        /// 获取所有设备。
        /// </summary>
        public Task<IReadOnlyList<DeviceEntity>> GetAllAsync(
            CancellationToken cancellationToken = default)
        {
            return Task.FromResult<IReadOnlyList<DeviceEntity>>(_deviceRepository
                    .Find(orderBy: q => q.OrderBy(x => x.Id)).ToList());
        }

        /// <summary>
        /// 创建设备。
        /// </summary>
        public async Task<DeviceEntity> CreateAsync(DeviceEntity device,CancellationToken cancellationToken = default)
        {
            // 设备编号唯一性校验
            if (_deviceRepository.Any(d => d.DeviceNo == device.DeviceNo))
            {
                throw new InvalidOperationException($"设备编号 '{device.DeviceNo}' 已存在。");
            }

            await _deviceRepository.AddAsync(device, cancellationToken).ConfigureAwait(false);

            await _deviceRepository.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

            return device;
        }

        /// <summary>
        /// 更新设备。
        /// </summary>
        public async Task UpdateAsync(
            DeviceEntity device,
            CancellationToken cancellationToken = default)
        {
            var existing = await _deviceRepository
                .GetByIdAsync(device.Id, cancellationToken)
                .ConfigureAwait(false)
                ?? throw new InvalidOperationException(
                    $"设备（Id={device.Id}）不存在。");

            // 设备编号变更时校验唯一性
            if (existing.DeviceNo != device.DeviceNo
                && _deviceRepository.Any(d => d.DeviceNo == device.DeviceNo))
            {
                throw new InvalidOperationException(
                    $"设备编号 '{device.DeviceNo}' 已存在。");
            }

            // 更新设备基本信息
            existing.DeviceNo = device.DeviceNo;
            existing.Name = device.Name;
            existing.Address = device.Address;
            existing.IsEnabled = device.IsEnabled;
            existing.Remark = device.Remark;

            _deviceRepository.Update(existing);

            await _deviceRepository.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        }

        /// <summary>
        /// 删除设备。
        /// </summary>
        public async Task DeleteAsync(long id,CancellationToken cancellationToken = default)
        {
            var existing = await _deviceRepository
                .GetByIdAsync(id, cancellationToken)
                .ConfigureAwait(false);

            if (existing is null)
            {
                throw new InvalidOperationException(
                    $"设备（Id={id}）不存在。");
            }

            _deviceRepository.Remove(existing);

            await _deviceRepository
                .SaveChangesAsync(cancellationToken)
                .ConfigureAwait(false);
        }

        public async Task<DeviceEntity?> GetFirstOrDefaultAsync(Expression<Func<DeviceEntity, bool>> predicate,CancellationToken cancellationToken = default)
        {
            if (predicate is null)
            {
                throw new ArgumentNullException(nameof(predicate));
            }
            var list = await _deviceRepository.FindAsync(predicate);
            var data = list?.FirstOrDefault();
            return data;
        }
    }
}
