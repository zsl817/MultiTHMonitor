namespace MultiTHMonitor.Communication.Modbus;

/// <summary>
/// <see cref="IModbusTcpClient"/> 的默认实现：封装 <see cref="ModbusTCP"/> 底层类，
/// 负责连接状态记录与线程安全切换，读写方法直接转发底层实现。
/// </summary>
public sealed class ModbusTcpClient : IModbusTcpClient
{
    private readonly ModbusTCP _client = new();
    private readonly object _connectionLock = new();

    private string _connectedIp = string.Empty;
    private int _connectedPort;

    /// <inheritdoc />
    public event EventHandler<bool>? ConnectionChanged;

    /// <inheritdoc />
    public bool IsConnected => _client.IsConnected;

    /// <inheritdoc />
    public string ConnectedIp
    {
        get
        {
            lock (_connectionLock)
            {
                return _connectedIp;
            }
        }
    }

    /// <inheritdoc />
    public int ConnectedPort
    {
        get
        {
            lock (_connectionLock)
            {
                return _connectedPort;
            }
        }
    }

    /// <inheritdoc />
    public byte SlaveId
    {
        get => _client.SlaveId;
        set => _client.SlaveId = value;
    }

    /// <inheritdoc />
    public int SendTimeout
    {
        get => _client.SendTimeOut;
        set => _client.SendTimeOut = value;
    }

    /// <inheritdoc />
    public int ReceiveTimeout
    {
        get => _client.ReceiveTimeOut;
        set => _client.ReceiveTimeOut = value;
    }

    /// <inheritdoc />
    public bool Connect(string ip, int port)
    {
        if (string.IsNullOrWhiteSpace(ip))
        {
            throw new ArgumentException("IP 地址不能为空。", nameof(ip));
        }

        if (port < 1 || port > 65535)
        {
            throw new ArgumentOutOfRangeException(nameof(port), "端口号必须在 1~65535 之间。");
        }

        bool ok;
        lock (_connectionLock)
        {
            // 已连接到同一个地址则直接复用，不再重复建 socket
            if (_client.IsConnected && _connectedIp == ip && _connectedPort == port)
            {
                return true;
            }

            // 切换地址 / 重连前先断开旧连接
            _client.DisConnect();
            _connectedIp = string.Empty;
            _connectedPort = 0;

            ok = _client.Connect(ip, port);
            if (ok)
            {
                _connectedIp = ip;
                _connectedPort = port;
            }
        }

        // 锁外触发事件，避免订阅方回调里访问客户端造成死锁
        ConnectionChanged?.Invoke(this, ok);
        return ok;
    }

    /// <inheritdoc />
    public void Disconnect()
    {
        bool wasConnected;
        lock (_connectionLock)
        {
            wasConnected = _client.IsConnected || _connectedIp.Length > 0;
            _client.DisConnect();
            _connectedIp = string.Empty;
            _connectedPort = 0;
        }

        if (wasConnected)
        {
            ConnectionChanged?.Invoke(this, false);
        }
    }

    /// <inheritdoc />
    public byte[]? ReadOutputCoils(ushort start, ushort length)
        => _client.ReadOutputCoils(start, length);

    /// <inheritdoc />
    public byte[]? ReadInputCoils(ushort start, ushort length)
        => _client.ReadInputCoils(start, length);

    /// <inheritdoc />
    public byte[]? ReadOutputRegisters(ushort start, ushort length)
        => _client.ReadOutputRegisters(start, length);

    /// <inheritdoc />
    public byte[]? ReadInputRegisters(ushort start, ushort length)
        => _client.ReadInputRegisters(start, length);

    /// <inheritdoc />
    public bool WriteSingleCoil(ushort address, bool value)
        => _client.WriteSingleCoil(address, value);

    /// <inheritdoc />
    public bool WriteSingleRegister(ushort address, ushort value)
        => _client.WriteSingleRegister(address, value);

    /// <inheritdoc />
    public bool WriteSingleRegister(ushort address, short value)
        => _client.WriteSingleRegister(address, value);

    /// <inheritdoc />
    public bool WriteMultipleCoils(ushort start, bool[] values)
        => _client.WriteMultipleCoils(start, values);

    /// <inheritdoc />
    public bool WriteMultipleRegisters(ushort start, ushort[] values)
        => _client.WriteMultipleRegisters(start, values);

    /// <inheritdoc />
    public bool WriteMultipleRegisters(ushort start, short[] values)
        => _client.WriteMultipleRegisters(start, values);

    /// <inheritdoc />
    public void Dispose()
    {
        Disconnect();
    }
}
