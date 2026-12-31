namespace MultiTHMonitor.Communication.Base;

/// <summary>
/// 通信客户端抽象：屏蔽底层串口 / 网络等具体传输方式，
/// 业务层仅依赖此接口，实现界面、业务、通信解耦。
/// </summary>
public interface ICommunicationClient : IDisposable
{
    /// <summary>是否已连接。</summary>
    bool IsConnected { get; }

    /// <summary>建立连接。</summary>
    Task ConnectAsync(CancellationToken cancellationToken = default);

    /// <summary>断开连接。</summary>
    Task DisconnectAsync(CancellationToken cancellationToken = default);
}
