using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using MultiTHMonitor.BLL.Interfaces;
using MultiTHMonitor.Core.Entities;
using MultiTHMonitor.Core.Enums;
using MultiTHMonitor.Core.Models;
using MultiTHMonitor.Communication.Modbus;
using MultiTHMonitor.ViewModel.Base;
using MultiTHMonitor.ViewModel.Dialogs;
using MultiTHMonitor.ViewModel.Factories;
using MultiTHMonitor.ViewModel.Notifications;
using System.Collections.ObjectModel;
using System.Globalization;
using System.Net;

namespace MultiTHMonitor.ViewModel.ViewModels;

/// <summary>
/// 通信目标地址（自动重连用）。
/// </summary>
public sealed record ConnectionTarget(string Ip, int Port);

/// <summary>
/// 参数设置页面视图模型（单设备：全系统只有一台采集设备）。
/// </summary>
public partial class ConfigViewModel : ViewModelBase, IDisposable
{
    private readonly IDeviceService _deviceService;
    private readonly IToastService _toast;
    private readonly IDialogViewModelFactory _dialogFactory;
    private readonly ILogService _logService;
    private readonly IModbusTcpClient _modbusTcp;
    private readonly IModbusAcquisitionService _acquisition;
    private readonly IVariableService _variableService;

    /// <summary>正在写入 PLC 的字段（格式 "模块号:属性名"），写入完成前不用采集快照回写该字段。</summary>
    private readonly HashSet<string> _pendingWrites = new();

    /// <summary>同一时刻只允许一个写入操作，防止连续回车造成并发写入。</summary>
    private bool _writing;

    /// <summary>UI 线程上下文：实时采集回调在后台线程触发，更新界面前切回 UI 线程。</summary>
    private readonly SynchronizationContext? _uiContext;

    private volatile bool _disposed;

    /// <summary>6 个站点（模块 1~6）的报警参数显示集合：限值、报警启用、状态灯，数据实时读取自 PLC。</summary>
    public ObservableCollection<StationAlarmSetting> Stations { get; } = new();

    public string Title => "参数设置";

    public event EventHandler<object?>? DialogRequested;

    /// <summary>请求开启自动重连（每次保存配置成功 / 加载到已启用设备时触发，主视图模型按 5 秒间隔重连）。</summary>
    public event EventHandler<ConnectionTarget>? AutoReconnectRequested;

    /// <summary>请求停止自动重连（取消配置时触发）。</summary>
    public event EventHandler? AutoReconnectStopped;

    [ObservableProperty]
    private string ipAddress = "192.168.1.100";

    [ObservableProperty]
    private string port = "502";

    /// <summary>
    /// 是否正在连接设备（连接过程在后台线程执行，期间禁止重复点击保存 / 取消）。
    /// </summary>
    [ObservableProperty]
    private bool isConnecting;

    /// <summary>
    /// 构造函数：创建 ViewModel 时自动执行。
    /// </summary>
    public ConfigViewModel(IDeviceService deviceService, IToastService toastService,
        IDialogViewModelFactory dialogFactory, ILogService logService, IModbusTcpClient modbusTcpClient,
        IModbusAcquisitionService acquisition, IVariableService variableService)
    {
        _deviceService = deviceService;
        _toast = toastService;
        _dialogFactory = dialogFactory;
        _logService = logService;
        _modbusTcp = modbusTcpClient;
        _acquisition = acquisition;
        _variableService = variableService;
        _uiContext = SynchronizationContext.Current;

        // 6 个站点报警参数面板（1#~6# 对应模块 1~6），默认未连接：限值为 0、状态灯灰色
        for (int i = 1; i <= 6; i++)
        {
            Stations.Add(new StationAlarmSetting { StationName = $"{i}#站点" });
        }

        // 实时采集快照 → 刷新站点高/低限值、报警启用、报警状态灯
        _acquisition.DataReceived += OnDeviceDataReceived;

        // 连接断开 / 连接失败 → 面板数据复位（状态灯变灰）
        _modbusTcp.ConnectionChanged += OnConnectionChanged;
    }

    /// <summary>
    /// 页面初始化加载：读取唯一设备的地址显示在界面上；数据库没有设备时保留默认值。
    /// 由主视图模型在订阅事件后调用。
    /// </summary>
    public async Task LoadAsync()
    {
        try
        {
            var deviceEntity = (await _deviceService.GetAllAsync())
                .OrderBy(d => d.Id)
                .FirstOrDefault();

            if (deviceEntity is null)
            {
                // 没有设备记录：界面保留默认 IP / 端口
                return;
            }

            var parts = deviceEntity.Address.Split(':');
            IpAddress = parts.Length > 0 ? parts[0] : IpAddress;
            Port = parts.Length > 1 ? parts[1] : Port;
        }
        catch (Exception ex)
        {
            await _logService.ErrorAsync($"加载设备通信配置异常：{ex.Message}", "参数设置");
        }
    }

    /// <summary>
    /// 保存配置：把 IP + 端口写入设备通信地址并建立 ModbusTCP 连接，给出成功 / 失败提示。
    /// </summary>
    [RelayCommand]
    private async Task SaveDataAsync()
    {
        // 防重复点击：上一次连接尚未完成时直接忽略
        if (IsConnecting)
        {
            _toast.Info("正在连接设备，请稍候…");
            return;
        }

        try
        {
            // 校验 IP 与端口格式
            if (!IPAddress.TryParse(IpAddress, out _))
            {
                _toast.Error($"保存失败：IP 地址 '{IpAddress}' 格式不正确");
                await _logService.WarningAsync($"保存设备通信配置失败：IP 地址 '{IpAddress}' 格式不正确", "参数设置");
                return;
            }
            if (!int.TryParse(Port, out var portNumber) || portNumber < 1 || portNumber > 65535)
            {
                _toast.Error($"保存失败：端口号 {Port} 超出有效范围（1-65535）");
                await _logService.WarningAsync($"保存设备通信配置失败：端口号 {Port} 超出有效范围（1-65535）", "参数设置");
                return;
            }

            var address = $"{IpAddress}:{portNumber}";

            // 单设备：无论怎么修改 IP / 端口，始终更新同一条设备记录（第一条），不再新建
            var deviceEntity = (await _deviceService.GetAllAsync())
                .OrderBy(d => d.Id)
                .FirstOrDefault();

            if (deviceEntity != null)
            {
                deviceEntity.DeviceNo = IpAddress;
                deviceEntity.Address = address;
                deviceEntity.IsEnabled = true;
                deviceEntity.IsDefault = true;
                await _deviceService.UpdateAsync(deviceEntity);
            }
            else
            {
                deviceEntity = new DeviceEntity
                {
                    DeviceNo = IpAddress,
                    Name = "默认采集设备",
                    Address = address,
                    IsEnabled = true,
                    IsDefault = true
                };
                await _deviceService.CreateAsync(deviceEntity);
            }

            // 已连接到同一地址：不再重复建立连接，直接提示（修改 IP / 端口则不会命中，继续往下切换连接）
            if (_modbusTcp.IsConnected &&
                _modbusTcp.ConnectedIp == IpAddress &&
                _modbusTcp.ConnectedPort == portNumber)
            {
                _toast.Info($"已连接 {address}，无需重复连接");
                // 确保自动重连监控处于开启状态
                AutoReconnectRequested?.Invoke(this, new ConnectionTarget(IpAddress, portNumber));
                return;
            }

            // 记录切换前的连接地址（已连接到别的地址时，连接新地址会自动断开旧连接）
            var previousEndpoint = _modbusTcp.IsConnected
                ? $"{_modbusTcp.ConnectedIp}:{_modbusTcp.ConnectedPort}"
                : null;

            // 保存成功后按配置的 IP / 端口建立 ModbusTCP 连接（后台线程连接，避免阻塞界面）
            IsConnecting = true;
            bool connected;
            string? connectError = null;
            try
            {
                connected = await Task.Run(() => _modbusTcp.Connect(IpAddress, portNumber));
            }
            catch (Exception ex)
            {
                connected = false;
                connectError = ex.Message;
            }
            finally
            {
                IsConnecting = false;
            }

            if (connected)
            {
                // 只有连接成功后才开启断线重连：之后若连接断开，每 5 秒重连一次
                AutoReconnectRequested?.Invoke(this, new ConnectionTarget(IpAddress, portNumber));

                if (previousEndpoint is not null && previousEndpoint != address)
                {
                    _toast.Success($"已切换连接：{previousEndpoint} → {address}");
                    await _logService.InfoAsync($"切换 ModbusTCP 连接：{previousEndpoint} → {address}", "参数设置");
                }
                else
                {
                    _toast.Success($"保存成功，已连接 {address}");
                    await _logService.InfoAsync($"保存设备通信配置成功并建立 ModbusTCP 连接：{address}", "参数设置");
                }
            }
            else
            {
                var detail = string.IsNullOrWhiteSpace(connectError) ? "请检查设备与网络" : connectError;
                _toast.Warning($"配置已保存，但连接 {address} 失败：{detail}");
                await _logService.WarningAsync($"配置已保存，但 ModbusTCP 连接失败：{address}（{detail}）", "参数设置");
            }
        }
        catch (Exception ex)
        {
            _toast.Error($"保存失败：{ex.Message}");
            await _logService.ErrorAsync($"保存设备通信配置异常：{ex.Message}", "参数设置");
        }
    }

    /// <summary>
    /// 取消配置：断开当前 ModbusTCP 连接、停止自动重连，并把唯一设备的 IsEnabled 置为 false（停用）。
    /// </summary>
    [RelayCommand]
    private async Task CancelConfigAsync()
    {
        if (IsConnecting)
        {
            _toast.Info("正在连接设备，请稍候…");
            return;
        }

        try
        {
            var wasConnected = _modbusTcp.IsConnected;
            var endpoint = wasConnected ? $"{_modbusTcp.ConnectedIp}:{_modbusTcp.ConnectedPort}" : string.Empty;

            // 1. 停止自动重连并断开连接（后台执行，避免重连中的 Connect 占锁导致界面卡顿）
            AutoReconnectStopped?.Invoke(this, EventArgs.Empty);
            await Task.Run(() => _modbusTcp.Disconnect());

            // 2. 唯一设备 IsEnabled 置为 false
            var deviceEntity = (await _deviceService.GetAllAsync())
                .OrderBy(d => d.Id)
                .FirstOrDefault();

            var disabled = false;
            if (deviceEntity is not null)
            {
                deviceEntity.IsEnabled = false;
                await _deviceService.UpdateAsync(deviceEntity);
                disabled = true;
            }

            if (wasConnected)
            {
                _toast.Info($"已断开 {endpoint} 连接");
                await _logService.InfoAsync($"取消配置：已断开 ModbusTCP 连接（{endpoint}），设备 {deviceEntity?.Address} 已停用（IsEnabled=false）", "参数设置");
            }
            else if (disabled)
            {
                _toast.Info($"当前未连接设备，设备 {deviceEntity!.Address} 已停用");
                await _logService.InfoAsync($"取消配置：设备 {deviceEntity.Address} 已停用（IsEnabled=false）", "参数设置");
            }
            else
            {
                _toast.Info("当前未连接设备");
            }
        }
        catch (Exception ex)
        {
            _toast.Error($"断开连接失败：{ex.Message}");
            await _logService.ErrorAsync($"断开 ModbusTCP 连接异常：{ex.Message}", "参数设置");
        }
    }

    /// <summary>
    /// 打开通信组配置弹窗。
    /// </summary>
    [RelayCommand]
    private async Task OpenCommGroupAsync()
    {
        // 单设备：取唯一设备作为分组外键
        var deviceEntity = (await _deviceService.GetAllAsync())
            .OrderBy(d => d.Id)
            .FirstOrDefault();
        if (deviceEntity is null)
        {
            _toast.Warning("请先在参数设置中保存默认设备");
            return;
        }

        DialogRequested?.Invoke(this, _dialogFactory.Create<GroupConfigViewModel>(deviceEntity.Id, deviceEntity.Name));
    }

    /// <summary>
    /// 打开变量配置弹窗。
    /// </summary>
    [RelayCommand]
    private async Task OpenVariableConfigAsync()
    {
        // 单设备：取唯一设备作为分组外键
        var deviceEntity = (await _deviceService.GetAllAsync())
            .OrderBy(d => d.Id)
            .FirstOrDefault();
        if (deviceEntity is null)
        {
            _toast.Warning("请先在参数设置中保存默认设备");
            return;
        }

        DialogRequested?.Invoke(this, _dialogFactory.Create<VariableConfigViewModel>(deviceEntity.Id, deviceEntity.Name));
    }

    // ===== 站点报警参数（PLC 实时数据）=====

    /// <summary>实时采集回调（后台线程）：切回 UI 线程刷新 6 个站点的限值 / 启用 / 状态灯。</summary>
    private void OnDeviceDataReceived(object? sender, AcquisitionSnapshot snapshot)
        => RunOnUi(() => ApplySnapshot(snapshot));

    /// <summary>连接状态变化（后台线程）：断开后复位面板，状态灯变灰。</summary>
    private void OnConnectionChanged(object? sender, bool connected)
    {
        if (connected)
        {
            return;
        }

        RunOnUi(() =>
        {
            foreach (var station in Stations)
            {
                station.Reset();
            }
        });
    }

    /// <summary>把一次采集快照按变量名写入各站点显示模型。</summary>
    private void ApplySnapshot(AcquisitionSnapshot snapshot)
    {
        for (int i = 0; i < Stations.Count; i++)
        {
            int moduleNo = i + 1;
            var station = Stations[i];
            bool any = false;

            // 温湿度上下限（Short，已按比例 0.1 换算）：
            // 正在输入或正在写入 PLC 的字段不被快照覆盖，避免界面输入被每秒刷新打断
            bool pendingTempHigh = _pendingWrites.Contains($"{moduleNo}:TempHighLimit");
            bool pendingTempLow = _pendingWrites.Contains($"{moduleNo}:TempLowLimit");
            bool pendingHumiHigh = _pendingWrites.Contains($"{moduleNo}:HumiHighLimit");
            bool pendingHumiLow = _pendingWrites.Contains($"{moduleNo}:HumiLowLimit");

            if (!station.IsLimitEditing)
            {
                if (!pendingTempHigh) any |= TrySetValue(snapshot, $"模块{moduleNo}温度高限", v => station.TempHighLimit = v);
                if (!pendingTempLow) any |= TrySetValue(snapshot, $"模块{moduleNo}温度低限", v => station.TempLowLimit = v);
                if (!pendingHumiHigh) any |= TrySetValue(snapshot, $"模块{moduleNo}湿度高限", v => station.HumiHighLimit = v);
                if (!pendingHumiLow) any |= TrySetValue(snapshot, $"模块{moduleNo}湿度低限", v => station.HumiLowLimit = v);
            }

            // 报警启用标志（Bool）：写入完成前不被快照覆盖
            if (!_pendingWrites.Contains($"{moduleNo}:TempAlarmEnabled"))
                any |= TrySetBit(snapshot, $"模块{moduleNo}温度报警启用", v => station.TempAlarmEnabled = v);
            if (!_pendingWrites.Contains($"{moduleNo}:HumiAlarmEnabled"))
                any |= TrySetBit(snapshot, $"模块{moduleNo}湿度报警启用", v => station.HumiAlarmEnabled = v);

            // 实时温湿度：用于卡片显示与本地越限判定（与 PLC 状态位取“或”）
            bool hasValue = false;
            if (snapshot.TryGet($"模块{moduleNo}温度", out var tempReading))
            {
                station.Temperature = tempReading.Value;
                hasValue = true;
            }

            if (snapshot.TryGet($"模块{moduleNo}湿度", out var humiReading))
            {
                station.Humidity = humiReading.Value;
                hasValue = true;
            }

            // PLC 状态字 bit0~bit3（温度高 / 温度低 / 湿度高 / 湿度低）：PLC 主动置位时同样判定为报警
            station.ApplyPlcStatus(
                snapshot.TryGet($"模块{moduleNo}温度高", out var plcTempHigh) && plcTempHigh.IsBitOn,
                snapshot.TryGet($"模块{moduleNo}温度低", out var plcTempLow) && plcTempLow.IsBitOn,
                snapshot.TryGet($"模块{moduleNo}湿度高", out var plcHumiHigh) && plcHumiHigh.IsBitOn,
                snapshot.TryGet($"模块{moduleNo}湿度低", out var plcHumiLow) && plcHumiLow.IsBitOn);

            station.HasData = hasValue || any;
        }
    }

    private static bool TrySetValue(AcquisitionSnapshot snapshot, string name, Action<double> setter)
    {
        if (!snapshot.TryGet(name, out var reading))
        {
            return false;
        }

        setter(reading.Value);
        return true;
    }

    private static bool TrySetBit(AcquisitionSnapshot snapshot, string name, Action<bool> setter)
    {
        if (!snapshot.TryGet(name, out var reading))
        {
            return false;
        }

        setter(reading.IsBitOn);
        return true;
    }

    // ===== 站点报警参数：动态写入 PLC =====

    /// <summary>
    /// 点击站点卡片上的限值：弹出限值编辑弹窗，输入后点击「确定」才写入 PLC（卡片上不再支持直接编辑）。
    /// </summary>
    /// <param name="station">站点模型。</param>
    /// <param name="field">字段标识：TempHigh / TempLow / HumiHigh / HumiLow。</param>
    public void RequestLimitEdit(StationAlarmSetting station, string field)
    {
        if (_writing)
        {
            _toast.Info("正在写入 PLC，请稍候…");
            return;
        }

        if (!_modbusTcp.IsConnected)
        {
            _toast.Warning($"未连接 PLC，无法修改 {station.StationName} 限值");
            return;
        }

        if (!TryResolveLimit(field, out var label, out _, out var unit, out var propName))
        {
            return;
        }

        double currentValue = GetStationLimit(station, propName);

        // 值域：温度 -50.0 ~ 150.0 ℃；湿度 0.0 ~ 100.0 %
        bool isTemp = field is "TempHigh" or "TempLow";
        double minValue = isTemp ? -50d : 0d;
        double maxValue = isTemp ? 150d : 100d;

        // 另一侧限值（高/低限关系校验时实时读取，采集每秒刷新）
        bool isHigh = field is "TempHigh" or "HumiHigh";
        string otherPropName = field switch
        {
            "TempHigh" => nameof(StationAlarmSetting.TempLowLimit),
            "TempLow" => nameof(StationAlarmSetting.TempHighLimit),
            "HumiHigh" => nameof(StationAlarmSetting.HumiLowLimit),
            "HumiLow" => nameof(StationAlarmSetting.HumiHighLimit),
            _ => string.Empty
        };

        string? Validate(double value)
        {
            if (string.IsNullOrEmpty(otherPropName)) return null;

            double other = GetStationLimit(station, otherPropName);
            if (isHigh && value <= other)
            {
                return $"高限必须大于低限（当前低限 {other:0.0} {unit}）";
            }

            if (!isHigh && value >= other)
            {
                return $"低限必须小于高限（当前高限 {other:0.0} {unit}）";
            }

            return null;
        }

        var dialog = new LimitEditDialogViewModel(
            station.StationName,
            label,
            unit,
            currentValue,
            minValue,
            maxValue,
            text => CommitLimitAsync(station, field, text),
            Validate);

        DialogRequested?.Invoke(this, dialog);
    }

    /// <summary>
    /// 把弹窗中输入的限值写入 PLC（按变量表的地址 / 类型 / 比例换算后，调用 06H 预置单寄存器）。
    /// </summary>
    /// <param name="station">站点模型。</param>
    /// <param name="field">字段标识：TempHigh / TempLow / HumiHigh / HumiLow。</param>
    /// <param name="text">界面输入文本。</param>
    /// <returns>true=写入成功，false=校验失败或写入失败。</returns>
    public async Task<bool> CommitLimitAsync(StationAlarmSetting station, string field, string text)
    {
        if (_writing)
        {
            _toast.Info("正在写入 PLC，请稍候…");
            return false;
        }

        int moduleNo = Stations.IndexOf(station) + 1;
        if (moduleNo <= 0) return false;

        if (!TryResolveLimit(field, out var label, out var suffix, out var unit, out var propName))
        {
            return false;
        }

        var input = text?.Trim() ?? string.Empty;
        if (!double.TryParse(input, NumberStyles.Float, CultureInfo.InvariantCulture, out var value)
            && !double.TryParse(input, NumberStyles.Float, CultureInfo.CurrentCulture, out value))
        {
            _toast.Error($"{station.StationName}{label} 输入无效：请输入数字");
            return false;
        }

        if (double.IsNaN(value) || double.IsInfinity(value))
        {
            _toast.Error($"{station.StationName}{label} 输入无效：请输入有效数字");
            return false;
        }

        if (!_modbusTcp.IsConnected)
        {
            _toast.Warning($"未连接 PLC，无法写入 {station.StationName}{label}");
            return false;
        }

        string key = $"{moduleNo}:{propName}";
        _writing = true;
        _pendingWrites.Add(key);
        try
        {
            // 按变量名从变量表取地址 / 类型 / 比例（不写死任何寄存器地址）
            var variable = await FindVariableAsync($"模块{moduleNo}{suffix}");
            if (variable is null)
            {
                _toast.Error($"变量表中未找到「模块{moduleNo}{suffix}」，无法写入");
                await _logService.WarningAsync($"写入失败：变量表中未找到「模块{moduleNo}{suffix}」", "参数设置");
                return false;
            }

            var raw = ConvertToRaw(variable, value, out var error);
            if (raw is null)
            {
                _toast.Error($"{station.StationName}{label} 写入失败：{error}");
                await _logService.WarningAsync($"{station.StationName}{label} 写入失败：{error}", "参数设置");
                return false;
            }

            ushort rawValue = raw.Value;
            bool ok;
            await BLL.Services.PlcWriteGate.Gate.WaitAsync();
            try
            {
                ok = await Task.Run(() => _modbusTcp.WriteSingleRegister(variable.Start, rawValue));
            }
            finally
            {
                BLL.Services.PlcWriteGate.Gate.Release();
            }

            if (!ok)
            {
                _toast.Error($"{station.StationName}{label} 写入 PLC 失败：从站无响应或返回异常");
                await _logService.ErrorAsync($"{station.StationName}{label} 写入 PLC 失败（寄存器 {variable.Start}，写入值 {rawValue}）", "参数设置");
                return false;
            }

            // 写入成功：界面先按新值更新，下一轮采集快照会读回 PLC 实际值
            SetStationLimit(station, propName, value);

            _toast.Success($"{station.StationName}{label} 已写入 PLC：{value:0.0}{unit}（PLC 地址 {40001 + variable.Start}，写入值 {rawValue}）");
            await _logService.InfoAsync($"{station.StationName}{label} 写入 PLC 成功：{value:0.0}{unit}（PLC 地址 {40001 + variable.Start} / 寄存器 {variable.Start}，写入值 {rawValue}）", "参数设置");
            return true;
        }
        catch (Exception ex)
        {
            _toast.Error($"{station.StationName}{label} 写入 PLC 异常：{ex.Message}");
            await _logService.ErrorAsync($"{station.StationName}{label} 写入 PLC 异常：{ex.Message}", "参数设置");
            return false;
        }
        finally
        {
            _pendingWrites.Remove(key);
            _writing = false;
        }
    }

    /// <summary>
    /// 把温度 / 湿度报警启用勾选状态写入 PLC（Bool 变量：0=禁用，1=启用；带位偏移时按位读改写）。
    /// </summary>
    /// <param name="station">站点模型。</param>
    /// <param name="field">字段标识：TempEnable / HumiEnable。</param>
    /// <param name="value">勾选状态（true=启用）。</param>
    public async Task<bool> ToggleAlarmEnableAsync(StationAlarmSetting station, string field, bool value)
    {
        if (_writing)
        {
            _toast.Info("正在写入 PLC，请稍候…");
            return false;
        }

        int moduleNo = Stations.IndexOf(station) + 1;
        if (moduleNo <= 0) return false;

        string suffix, label, propName;
        if (field == "TempEnable")
        {
            suffix = "温度报警启用";
            label = "温度报警启用";
            propName = nameof(StationAlarmSetting.TempAlarmEnabled);
        }
        else if (field == "HumiEnable")
        {
            suffix = "湿度报警启用";
            label = "湿度报警启用";
            propName = nameof(StationAlarmSetting.HumiAlarmEnabled);
        }
        else
        {
            return false;
        }

        if (!_modbusTcp.IsConnected)
        {
            _toast.Warning($"未连接 PLC，无法写入 {station.StationName}{label}");
            return false;
        }

        string key = $"{moduleNo}:{propName}";
        _writing = true;
        _pendingWrites.Add(key);
        try
        {
            var variable = await FindVariableAsync($"模块{moduleNo}{suffix}");
            if (variable is null)
            {
                _toast.Error($"变量表中未找到「模块{moduleNo}{suffix}」，无法写入");
                await _logService.WarningAsync($"写入失败：变量表中未找到「模块{moduleNo}{suffix}」", "参数设置");
                return false;
            }

            bool ok;
            await BLL.Services.PlcWriteGate.Gate.WaitAsync();
            try
            {
                ok = await Task.Run(() => WriteBoolVariable(variable, value));
            }
            finally
            {
                BLL.Services.PlcWriteGate.Gate.Release();
            }

            if (!ok)
            {
                _toast.Error($"{station.StationName}{label} 写入 PLC 失败：从站无响应或返回异常");
                await _logService.ErrorAsync($"{station.StationName}{label} 写入 PLC 失败（寄存器 {variable.Start}）", "参数设置");
                return false;
            }

            // 写入成功：界面同步勾选状态，下一轮采集快照会读回 PLC 实际值
            if (field == "TempEnable")
                station.TempAlarmEnabled = value;
            else
                station.HumiAlarmEnabled = value;

            string stateText = value ? "启用" : "禁用";
            _toast.Success($"{station.StationName}{label} 已写入 PLC：{stateText}（PLC 地址 {40001 + variable.Start}）");
            await _logService.InfoAsync($"{station.StationName}{label} 写入 PLC 成功：{stateText}（PLC 地址 {40001 + variable.Start} / 寄存器 {variable.Start}，写入值 {(value ? 1 : 0)}）", "参数设置");
            return true;
        }
        catch (Exception ex)
        {
            _toast.Error($"{station.StationName}{label} 写入 PLC 异常：{ex.Message}");
            await _logService.ErrorAsync($"{station.StationName}{label} 写入 PLC 异常：{ex.Message}", "参数设置");
            return false;
        }
        finally
        {
            _pendingWrites.Remove(key);
            _writing = false;
        }
    }

    /// <summary>按变量名从变量表查找变量定义（每次从数据库读取，变量表修改后立即生效）。</summary>
    private async Task<VariableEntity?> FindVariableAsync(string variableName)
    {
        var variables = await _variableService.GetAllAsync();
        return variables.FirstOrDefault(v => v.VariableName == variableName);
    }

    /// <summary>把工程值按变量的比例 / 偏移换算成寄存器原始值，并校验数据类型范围。</summary>
    private static ushort? ConvertToRaw(VariableEntity variable, double engineeringValue, out string error)
    {
        error = string.Empty;

        double scale = variable.Scale == 0 ? 1d : variable.Scale;
        double raw = Math.Round((engineeringValue - variable.Offset) / scale, MidpointRounding.AwayFromZero);

        string type = variable.DataType?.Trim() ?? string.Empty;

        if (type.Equals("Short", StringComparison.OrdinalIgnoreCase)
            || type.Equals("Int16", StringComparison.OrdinalIgnoreCase))
        {
            if (raw < short.MinValue || raw > short.MaxValue)
            {
                error = $"数值超出 Short 可写范围（原始值 {short.MinValue} ~ {short.MaxValue}）";
                return null;
            }

            return unchecked((ushort)(short)raw);
        }

        if (type.Equals("UInt16", StringComparison.OrdinalIgnoreCase)
            || type.Equals("UShort", StringComparison.OrdinalIgnoreCase))
        {
            if (raw < 0 || raw > ushort.MaxValue)
            {
                error = "数值超出 UInt16 可写范围（原始值 0 ~ 65535）";
                return null;
            }

            return (ushort)raw;
        }

        if (type.Equals("Bool", StringComparison.OrdinalIgnoreCase))
        {
            return engineeringValue != 0 ? (ushort)1 : (ushort)0;
        }

        error = $"不支持的数据类型：{variable.DataType}";
        return null;
    }

    /// <summary>写入 Bool 变量：位偏移为 0 时直接写 0/1；位偏移大于 0 时读寄存器后按位改再写回。</summary>
    private bool WriteBoolVariable(VariableEntity variable, bool value)
    {
        int bit = variable.OffsetOrLength;
        if (bit <= 0)
        {
            return _modbusTcp.WriteSingleRegister(variable.Start, value ? (ushort)1 : (ushort)0);
        }

        byte[]? bytes = _modbusTcp.ReadOutputRegisters(variable.Start, 1);
        if (bytes is null || bytes.Length < 2)
        {
            return false;
        }

        ushort current = (ushort)((bytes[0] << 8) | bytes[1]);
        ushort mask = (ushort)(1 << bit);
        ushort updated = value ? (ushort)(current | mask) : (ushort)(current & ~mask);
        return _modbusTcp.WriteSingleRegister(variable.Start, updated);
    }

    /// <summary>限值字段标识 → 中文名 / 变量名后缀 / 单位 / 站点属性名。</summary>
    private static bool TryResolveLimit(string field, out string label, out string suffix, out string unit, out string propName)
    {
        switch (field)
        {
            case "TempHigh":
                label = "温度高限"; suffix = "温度高限"; unit = "℃"; propName = nameof(StationAlarmSetting.TempHighLimit); return true;
            case "TempLow":
                label = "温度低限"; suffix = "温度低限"; unit = "℃"; propName = nameof(StationAlarmSetting.TempLowLimit); return true;
            case "HumiHigh":
                label = "湿度高限"; suffix = "湿度高限"; unit = "%"; propName = nameof(StationAlarmSetting.HumiHighLimit); return true;
            case "HumiLow":
                label = "湿度低限"; suffix = "湿度低限"; unit = "%"; propName = nameof(StationAlarmSetting.HumiLowLimit); return true;
            default:
                label = suffix = unit = propName = string.Empty; return false;
        }
    }

    private static double GetStationLimit(StationAlarmSetting station, string propName) => propName switch
    {
        nameof(StationAlarmSetting.TempHighLimit) => station.TempHighLimit,
        nameof(StationAlarmSetting.TempLowLimit) => station.TempLowLimit,
        nameof(StationAlarmSetting.HumiHighLimit) => station.HumiHighLimit,
        nameof(StationAlarmSetting.HumiLowLimit) => station.HumiLowLimit,
        _ => 0d
    };

    private static void SetStationLimit(StationAlarmSetting station, string propName, double value)
    {
        switch (propName)
        {
            case nameof(StationAlarmSetting.TempHighLimit):
                station.TempHighLimit = value;
                break;
            case nameof(StationAlarmSetting.TempLowLimit):
                station.TempLowLimit = value;
                break;
            case nameof(StationAlarmSetting.HumiHighLimit):
                station.HumiHighLimit = value;
                break;
            case nameof(StationAlarmSetting.HumiLowLimit):
                station.HumiLowLimit = value;
                break;
        }
    }

    /// <summary>非 UI 线程调用时切回 UI 线程执行；页面已释放时丢弃已排队的旧回调。</summary>
    private void RunOnUi(Action action)
    {
        if (_disposed)
        {
            return;
        }

        if (_uiContext is not null && SynchronizationContext.Current != _uiContext)
        {
            _uiContext.Post(_ =>
            {
                if (!_disposed)
                {
                    action();
                }
            }, null);
        }
        else
        {
            action();
        }
    }

    /// <summary>释放事件订阅（关闭主窗口时由主视图模型调用）。</summary>
    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;

        _acquisition.DataReceived -= OnDeviceDataReceived;
        _modbusTcp.ConnectionChanged -= OnConnectionChanged;
    }
}
