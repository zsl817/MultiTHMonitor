using MultiTHMonitor.Core.Models;

namespace MultiTHMonitor.BLL.Interfaces;

/// <summary>
/// 实时采集服务：连接建立后按固定周期读取保持寄存器，按变量表解析出工程量并推送。
/// 订阅 <see cref="IModbusTcpClient.ConnectionChanged"/>，连接成功自动开始、断开自动停止。
/// </summary>
public interface IModbusAcquisitionService
{
    /// <summary>当前是否正在轮询采集。</summary>
    bool IsRunning { get; }

    /// <summary>一次轮询完成后触发（在后台线程触发，订阅方自行切回 UI 线程）。</summary>
    event EventHandler<AcquisitionSnapshot>? DataReceived;

    /// <summary>开始采集：从数据库加载变量与通信组配置并启动定时轮询（已启动时重复调用无副作用）。</summary>
    Task StartAsync();

    /// <summary>停止采集（停止定时轮询，保留连接本身不动）。</summary>
    void Stop();
}
