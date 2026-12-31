using MultiTHMonitor.Core.Entities;

namespace MultiTHMonitor.Communication.Base;

/// <summary>
/// 通信事件参数：携带某设备的一次采集结果。
/// </summary>
public class DataReceivedEventArgs : EventArgs
{
    public DeviceEntity Device { get; }

    public DataReceivedEventArgs(DeviceEntity device)
    {
        Device = device;
    }
}

/// <summary>
/// 采集通信管理器：负责连接管理与数据收发的事件入口。
/// 具体协议实现由 ICommunicationClient 提供。
/// </summary>
public interface ICommunicationManager
{
    /// <summary>收到采集数据时触发。</summary>
    event EventHandler<DataReceivedEventArgs>? DataReceived;

    /// <summary>启动通信。</summary>
    Task StartAsync(CancellationToken cancellationToken = default);

    /// <summary>停止通信。</summary>
    Task StopAsync(CancellationToken cancellationToken = default);
}
