using MultiTHMonitor.BLL.Interfaces;
using MultiTHMonitor.Core.Entities;
using MultiTHMonitor.DAL.Repositories;

namespace MultiTHMonitor.BLL.Services;

/// <summary>
/// 采集业务实现：编排通信与数据持久化，向上屏蔽细节。
/// </summary>
public class MonitorService : IMonitorService
{
    private readonly IRepository<DeviceEntity> _deviceRepository;

    public MonitorService(IRepository<DeviceEntity> deviceRepository)
    {
        _deviceRepository = deviceRepository;
    }

    public async Task<IReadOnlyList<DeviceEntity>> GetDevicesAsync(CancellationToken cancellationToken = default)
        => await _deviceRepository.GetAllAsync(cancellationToken).ConfigureAwait(false);

    public async Task<DeviceEntity> AddDeviceAsync(DeviceEntity device, CancellationToken cancellationToken = default)
    {
        await _deviceRepository.AddAsync(device, cancellationToken).ConfigureAwait(false);
        await _deviceRepository.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        return device;
    }

    public async Task UpdateDeviceAsync(DeviceEntity device, CancellationToken cancellationToken = default)
    {
        _deviceRepository.Update(device);
        await _deviceRepository.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
    }

    public async Task RemoveDeviceAsync(long deviceId, CancellationToken cancellationToken = default)
    {
        _deviceRepository.Remove(deviceId);
        await _deviceRepository.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
    }
}
