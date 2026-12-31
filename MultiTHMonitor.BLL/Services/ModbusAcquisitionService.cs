using MultiTHMonitor.BLL.Interfaces;
using MultiTHMonitor.Communication.Modbus;
using MultiTHMonitor.Core.Entities;
using MultiTHMonitor.Core.Models;

namespace MultiTHMonitor.BLL.Services;

/// <summary>
/// 实时采集服务实现：连接建立后每 1 秒调用 <see cref="IModbusTcpClient.ReadOutputRegisters(ushort, ushort)"/>
/// 读取保持寄存器（03H），按数据库 Variables 表中的类型 / 位偏移 / 比例 / 偏移量解析出工程量，
/// 再通过 <see cref="DataReceived"/> 事件推送给界面。
/// <para>支持的数据类型：Short/Int16（有符号，×Scale+Offset）、UInt16/UShort（无符号，×Scale+Offset）、
/// Bool（取寄存器的第 OffsetOrLength 位，0 或 1）。</para>
/// </summary>
public sealed class ModbusAcquisitionService : IModbusAcquisitionService, IDisposable
{
    /// <summary>轮询周期（毫秒）。</summary>
    public const int PollIntervalMs = 1000;

    /// <summary>单帧最多读取的寄存器数量（03H 协议上限 125，留出余量按 120 分块）。</summary>
    private const int MaxRegistersPerRead = 120;

    private readonly IModbusTcpClient _modbusTcp;
    private readonly IVariableService _variableService;
    private readonly IGroupService _groupService;
    private readonly ILogService _logService;

    private readonly object _sync = new();
    private Timer? _timer;
    private RegisterBlock[] _blocks = Array.Empty<RegisterBlock>();
    private bool _running;
    private bool _starting;
    private int _busy; // 0/1：防止上一次轮询未结束又进入下一次

    /// <inheritdoc />
    public bool IsRunning
    {
        get
        {
            lock (_sync)
            {
                return _running;
            }
        }
    }

    /// <inheritdoc />
    public event EventHandler<AcquisitionSnapshot>? DataReceived;

    public ModbusAcquisitionService(
        IModbusTcpClient modbusTcp,
        IVariableService variableService,
        IGroupService groupService,
        ILogService logService)
    {
        _modbusTcp = modbusTcp;
        _variableService = variableService;
        _groupService = groupService;
        _logService = logService;

        // 连接成功 → 自动开始采集；断开 / 连接失败 → 停止采集（等待重连成功后再次自动开始）
        _modbusTcp.ConnectionChanged += OnConnectionChanged;
    }

    /// <inheritdoc />
    public async Task StartAsync()
    {
        lock (_sync)
        {
            // 已在运行或正在启动：不重复启动
            if (_running || _starting)
            {
                return;
            }

            _starting = true;
        }

        try
        {
            var blocks = await BuildBlocksAsync().ConfigureAwait(false);
            if (blocks.Length == 0)
            {
                await SafeLogWarningAsync("实时采集未启动：数据库中没有可采集的保持寄存器变量").ConfigureAwait(false);
                return;
            }

            // 加载配置期间连接可能已经断开：断开就不启动，等下次连上再来
            if (!_modbusTcp.IsConnected)
            {
                return;
            }

            int totalRegisters = 0;
            int totalVariables = 0;
            foreach (var b in blocks)
            {
                totalRegisters += b.Length;
                totalVariables += b.Variables.Count;
            }

            lock (_sync)
            {
                _blocks = blocks;
                _running = true;
                _timer?.Dispose();
                _timer = new Timer(_ => PollOnce(), null, 0, PollIntervalMs);
            }

            await _logService.InfoAsync(
                $"开始实时采集：每 {PollIntervalMs / 1000.0:0.#} 秒读取保持寄存器（03H），共 {totalRegisters} 个寄存器、{totalVariables} 个变量",
                "采集").ConfigureAwait(false);
        }
        finally
        {
            lock (_sync)
            {
                _starting = false;
            }
        }
    }

    /// <inheritdoc />
    public void Stop()
    {
        Timer? timer;
        bool wasRunning;
        lock (_sync)
        {
            wasRunning = _running;
            _running = false;
            timer = _timer;
            _timer = null;
            _blocks = Array.Empty<RegisterBlock>();
        }

        timer?.Dispose();

        if (wasRunning)
        {
            _ = SafeLogAsync("停止实时采集（连接断开或已取消连接）");
        }
    }

    /// <summary>连接状态变化回调（可能在后台线程触发）。</summary>
    private void OnConnectionChanged(object? sender, bool connected)
    {
        if (connected)
        {
            _ = StartSafeAsync();
        }
        else
        {
            Stop();
        }
    }

    private async Task StartSafeAsync()
    {
        try
        {
            await StartAsync().ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            await SafeLogWarningAsync($"启动实时采集异常：{ex.Message}").ConfigureAwait(false);
        }
    }

    /// <summary>定时器回调（后台线程）：读取一轮寄存器并解析推送。</summary>
    private void PollOnce()
    {
        if (Interlocked.Exchange(ref _busy, 1) == 1)
        {
            return;
        }

        try
        {
            RegisterBlock[] blocks;
            lock (_sync)
            {
                if (!_running)
                {
                    return;
                }

                blocks = _blocks;
            }

            if (blocks.Length == 0 || !_modbusTcp.IsConnected)
            {
                return;
            }

            var snapshot = ReadSnapshot(blocks);
            if (snapshot is not null)
            {
                DataReceived?.Invoke(this, snapshot);
            }
        }
        catch
        {
            // 单次采集异常（断线 / 超时）不向外抛出：本轮作废，交给下一次轮询或断线重连处理
        }
        finally
        {
            Interlocked.Exchange(ref _busy, 0);
        }
    }

    /// <summary>读取全部寄存器块并解析为一个快照；任意一块读取失败返回 null。</summary>
    private AcquisitionSnapshot? ReadSnapshot(RegisterBlock[] blocks)
    {
        var timestamp = DateTime.Now;
        var values = new Dictionary<string, VariableReading>(StringComparer.Ordinal);

        foreach (var block in blocks)
        {
            var registers = ReadBlock(block.Start, block.Length);
            if (registers is null)
            {
                return null;
            }

            foreach (var variable in block.Variables)
            {
                int index = variable.Start - block.Start;
                if (index < 0 || index >= registers.Length)
                {
                    continue;
                }

                var reading = Parse(variable, registers[index]);
                if (reading is not null)
                {
                    values[variable.VariableName] = reading;
                }
            }
        }

        if (values.Count == 0)
        {
            return null;
        }

        return new AcquisitionSnapshot { Timestamp = timestamp, Values = values };
    }

    /// <summary>按功能码 03H 分块读取连续保持寄存器，返回寄存器值数组；失败返回 null。</summary>
    private ushort[]? ReadBlock(ushort start, ushort length)
    {
        var registers = new ushort[length];
        int read = 0;

        while (read < length)
        {
            int chunk = Math.Min(MaxRegistersPerRead, length - read);
            var bytes = _modbusTcp.ReadOutputRegisters((ushort)(start + read), (ushort)chunk);
            if (bytes is null || bytes.Length < chunk * 2)
            {
                return null;
            }

            for (int i = 0; i < chunk; i++)
            {
                // 大端：高字节在前
                registers[read + i] = (ushort)((bytes[i * 2] << 8) | bytes[i * 2 + 1]);
            }

            read += chunk;
        }

        return registers;
    }

    /// <summary>按变量定义解析原始寄存器值。</summary>
    private static VariableReading? Parse(VariableEntity variable, ushort raw)
    {
        switch ((variable.DataType ?? string.Empty).Trim().ToUpperInvariant())
        {
            case "SHORT":
            case "INT16":
                {
                    double value = (short)raw * (double)variable.Scale + variable.Offset;
                    return new VariableReading(variable.VariableName, raw, Math.Round(value, 3), false);
                }

            case "UINT16":
            case "USHORT":
                {
                    double value = raw * (double)variable.Scale + variable.Offset;
                    return new VariableReading(variable.VariableName, raw, Math.Round(value, 3), false);
                }

            case "BOOL":
                {
                    int bit = variable.OffsetOrLength;
                    if (bit < 0 || bit > 15)
                    {
                        return null;
                    }

                    bool isOn = ((raw >> bit) & 0x01) == 1;
                    return new VariableReading(variable.VariableName, raw, isOn ? 1d : 0d, isOn);
                }

            default:
                return null;
        }
    }

    /// <summary>从数据库加载分组与变量，构造需要读取的保持寄存器块。</summary>
    private async Task<RegisterBlock[]> BuildBlocksAsync()
    {
        var groups = await _groupService.GetAllAsync().ConfigureAwait(false);
        var variables = await _variableService.GetAllAsync().ConfigureAwait(false);
        var supported = variables.Where(IsSupported).ToList();

        var blocks = new List<RegisterBlock>();

        // 优先按通信组配置的起止地址读取（保持寄存器 4x 分组）
        foreach (var group in groups.Where(g => IsHoldingRegister(g) && g.Length > 0))
        {
            int gStart = group.Start;
            int gEnd = group.Start + group.Length; // 不含上界
            var groupVars = supported
                .Where(v => v.GroupId == group.Id && v.Start >= gStart && v.Start < gEnd)
                .ToList();

            if (groupVars.Count == 0)
            {
                continue;
            }

            blocks.Add(new RegisterBlock
            {
                Start = group.Start,
                Length = group.Length,
                Variables = groupVars
            });
        }

        // 兜底：数据库里没有保持寄存器分组时，按变量实际地址范围组织成一块读取
        if (blocks.Count == 0 && supported.Count > 0)
        {
            int min = supported.Min(v => (int)v.Start);
            int max = supported.Max(v => (int)v.Start);
            int length = max - min + 1;
            if (length > 0 && length <= ushort.MaxValue)
            {
                blocks.Add(new RegisterBlock
                {
                    Start = (ushort)min,
                    Length = (ushort)length,
                    Variables = supported
                });
            }
        }

        return blocks.ToArray();
    }

    private static bool IsSupported(VariableEntity variable)
    {
        var type = (variable.DataType ?? string.Empty).Trim().ToUpperInvariant();
        return type is "SHORT" or "INT16" or "UINT16" or "USHORT" or "BOOL";
    }

    private static bool IsHoldingRegister(GroupEntity group)
    {
        var area = (group.StoreArea ?? string.Empty).Trim();
        return area.Contains("保持") || area.Contains("4X", StringComparison.OrdinalIgnoreCase)
               || area.Contains("HOLDING", StringComparison.OrdinalIgnoreCase)
               || area.StartsWith("4", StringComparison.Ordinal);
    }

    private Task SafeLogAsync(string message)
    {
        try
        {
            return _logService.InfoAsync(message, "采集");
        }
        catch
        {
            return Task.CompletedTask;
        }
    }

    private async Task SafeLogWarningAsync(string message)
    {
        try
        {
            await _logService.WarningAsync(message, "采集").ConfigureAwait(false);
        }
        catch
        {
            // 日志失败不影响采集
        }
    }

    /// <inheritdoc />
    public void Dispose()
    {
        _modbusTcp.ConnectionChanged -= OnConnectionChanged;
        Stop();
    }

    /// <summary>一个待读取的保持寄存器块：起始地址 + 长度 + 落在范围内的变量。</summary>
    private sealed class RegisterBlock
    {
        public ushort Start { get; init; }
        public ushort Length { get; init; }
        public List<VariableEntity> Variables { get; init; } = new();
    }
}
