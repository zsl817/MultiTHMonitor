namespace MultiTHMonitor.Communication.Modbus;

/// <summary>
/// Modbus TCP 客户端接口：屏蔽底层 Socket 报文细节，供业务层（参数设置 / 后续采集）统一调用。
/// </summary>
public interface IModbusTcpClient : IDisposable
{
    /// <summary>当前是否已建立连接。</summary>
    bool IsConnected { get; }

    /// <summary>
    /// 连接状态变化事件：参数 true 表示已连接成功，false 表示已断开 / 连接失败。
    /// 注意：该事件可能在后台线程触发，订阅方如需更新界面请自行切回 UI 线程。
    /// </summary>
    event EventHandler<bool>? ConnectionChanged;

    /// <summary>当前连接的设备 IP（未连接时为空串）。</summary>
    string ConnectedIp { get; }

    /// <summary>当前连接的端口（未连接时为 0）。</summary>
    int ConnectedPort { get; }

    /// <summary>从站地址（单元标识符，默认 1）。</summary>
    byte SlaveId { get; set; }

    /// <summary>发送超时时间（毫秒）。</summary>
    int SendTimeout { get; set; }

    /// <summary>接收超时时间（毫秒）。</summary>
    int ReceiveTimeout { get; set; }

    /// <summary>连接到指定的 IP 与端口（会先断开旧连接，连接失败返回 false）。</summary>
    bool Connect(string ip, int port);

    /// <summary>断开当前连接。</summary>
    void Disconnect();

    /// <summary>01H 读取输出线圈，失败返回 null。</summary>
    byte[]? ReadOutputCoils(ushort start, ushort length);

    /// <summary>02H 读取输入线圈，失败返回 null。</summary>
    byte[]? ReadInputCoils(ushort start, ushort length);

    /// <summary>03H 读取保持寄存器（输出寄存器），失败返回 null。</summary>
    byte[]? ReadOutputRegisters(ushort start, ushort length);

    /// <summary>04H 读取输入寄存器，失败返回 null。</summary>
    byte[]? ReadInputRegisters(ushort start, ushort length);

    /// <summary>05H 预置单线圈。</summary>
    bool WriteSingleCoil(ushort address, bool value);

    /// <summary>06H 预置单寄存器（无符号）。</summary>
    bool WriteSingleRegister(ushort address, ushort value);

    /// <summary>06H 预置单寄存器（有符号）。</summary>
    bool WriteSingleRegister(ushort address, short value);

    /// <summary>0FH 预置多线圈。</summary>
    bool WriteMultipleCoils(ushort start, bool[] values);

    /// <summary>10H 预置多寄存器（无符号）。</summary>
    bool WriteMultipleRegisters(ushort start, ushort[] values);

    /// <summary>10H 预置多寄存器（有符号）。</summary>
    bool WriteMultipleRegisters(ushort start, short[] values);
}
