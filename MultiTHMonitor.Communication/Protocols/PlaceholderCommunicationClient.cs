using MultiTHMonitor.Communication.Base;

namespace MultiTHMonitor.Communication.Protocols;

/// <summary>
/// 占位通信客户端：返回模拟数据，用于在真实串口/网络协议实现前跑通整条链路。
/// 实现真实通信时，新增一个 ICommunicationClient 实现并在 App 中替换注册即可。
/// </summary>
public class PlaceholderCommunicationClient : ICommunicationClient
{
    public bool IsConnected { get; private set; }

    public Task ConnectAsync(CancellationToken cancellationToken = default)
    {
        IsConnected = true;
        return Task.CompletedTask;
    }

    public Task DisconnectAsync(CancellationToken cancellationToken = default)
    {
        IsConnected = false;
        return Task.CompletedTask;
    }

    public void Dispose()
    {
    }
}
