using MultiTHMonitor.Core.Entities;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Linq.Expressions;
using System.Text;
using System.Threading.Tasks;

namespace MultiTHMonitor.BLL.Interfaces
{
    public interface IDeviceService
    {

        /// <summary>
        /// 根据设备编号获取设备。
        /// </summary>
        Task<DeviceEntity?> GetByDeviceNoAsync(string deviceNo,CancellationToken cancellationToken = default);

        /// <summary>
        /// 根据ID获取设备。
        /// </summary>
        Task<DeviceEntity?> GetByIdAsync(long id,CancellationToken cancellationToken = default);

        /// <summary>
        /// 获取所有设备。
        /// </summary>
        Task<IReadOnlyList<DeviceEntity>> GetAllAsync(CancellationToken cancellationToken = default);

        /// <summary>
        /// 创建设备。
        /// </summary>
        Task<DeviceEntity> CreateAsync(DeviceEntity device,CancellationToken cancellationToken = default);

        /// <summary>
        /// 更新设备。
        /// </summary>
        Task UpdateAsync(DeviceEntity device,CancellationToken cancellationToken = default);

        /// <summary>
        /// 删除设备。
        /// </summary>
        Task DeleteAsync(long id,CancellationToken cancellationToken = default);

        Task<DeviceEntity?> GetFirstOrDefaultAsync(Expression<Func<DeviceEntity, bool>> predicate,CancellationToken cancellationToken = default);
    }
}
