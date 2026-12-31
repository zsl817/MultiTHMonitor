using MultiTHMonitor.Core.Entities;

namespace MultiTHMonitor.BLL.Interfaces;

/// <summary>
/// 采集业务接口：面向 ViewModel 的业务入口。
/// </summary>
public interface IMonitorService
{
    /// <summary>获取所有已启用设备。</summary>
    Task<IReadOnlyList<DeviceEntity>> GetDevicesAsync(CancellationToken cancellationToken = default);

    /// <summary>新增设备。</summary>
    Task<DeviceEntity> AddDeviceAsync(DeviceEntity device, CancellationToken cancellationToken = default);

    /// <summary>更新设备。</summary>
    Task UpdateDeviceAsync(DeviceEntity device, CancellationToken cancellationToken = default);

    /// <summary>删除设备。</summary>
    Task RemoveDeviceAsync(long deviceId, CancellationToken cancellationToken = default);
}
