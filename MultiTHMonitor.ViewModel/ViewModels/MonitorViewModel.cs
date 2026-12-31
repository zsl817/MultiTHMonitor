using MultiTHMonitor.BLL.Interfaces;
using MultiTHMonitor.Communication.Modbus;
using MultiTHMonitor.Core.Entities;
using MultiTHMonitor.Core.Models;
using MultiTHMonitor.ViewModel.Base;
using System.Collections.ObjectModel;

namespace MultiTHMonitor.ViewModel.ViewModels;

/// <summary>
/// 集中监控页面视图模型（首页）。
/// 实时数据来源：<see cref="IModbusAcquisitionService"/> 轮询 ModbusTCP 保持寄存器解析出的快照，
/// 通过 <see cref="PushDeviceData"/> 统一写入仪表盘、趋势曲线与报警统计。
/// </summary>
public partial class MonitorViewModel : ViewModelBase, IDisposable
{
    /// <summary>首页日志区最多展示的条数（去掉滚动条，超出后把最早的顶掉）。</summary>
    private const int MaxLogs = 8;

    /// <summary>页面标题。</summary>
    public string Title => "集中监控";

    /// <summary>6 个站点仪表盘数据集合。</summary>
    public ObservableCollection<StationData> Stations { get; } = new();

    /// <summary>首页展示的系统日志（最新在前，实时更新）。</summary>
    public ObservableCollection<LogEntity> Logs { get; } = new();

    private readonly ILogService _logService;
    private readonly IAlarmLogService _alarmLogService;
    private readonly IModbusAcquisitionService _acquisition;
    private readonly IModbusTcpClient _modbusTcp;

    /// <summary>各站点上一次的温度 / 湿度报警状态，用于识别「正常→异常」「异常→恢复」的翻转并写报警日志。</summary>
    private readonly bool[] _prevTempAlarm = new bool[6];
    private readonly bool[] _prevHumiAlarm = new bool[6];

    /// <summary>
    /// 实时趋势曲线序列集合（每个站点温度+湿度各一条，共 12 条）。
    /// 同时作为趋势图数据源和图例数据源（IsVisible 即勾选状态）。
    /// </summary>
    public ObservableCollection<TrendSeries> TrendSeries { get; } = new();

    /// <summary>报警状态变化事件：参数为当前处于报警状态的站点数量。</summary>
    public event EventHandler<int>? AlarmCountChanged;

    /// <summary>当前处于报警状态的站点数量。</summary>
    public int AlarmCount => Stations.Count(s => s.IsAlarm);

    /// <summary>
    /// UI 线程的同步上下文（构造时捕获，通常为 WPF 的 DispatcherSynchronizationContext）。
    /// 用于把后台采集线程的数据回调切换到 UI 线程，保证界面联动安全。
    /// </summary>
    private readonly SynchronizationContext? _uiContext;

    private volatile bool _disposed;

    public MonitorViewModel(ILogService logService, IAlarmLogService alarmLogService,
        IModbusAcquisitionService acquisition, IModbusTcpClient modbusTcp)
    {
        _logService = logService;
        _alarmLogService = alarmLogService;
        _acquisition = acquisition;
        _modbusTcp = modbusTcp;
        _uiContext = SynchronizationContext.Current;

        // 订阅日志写入事件：有新日志立刻置顶显示，同时加载最近的历史日志
        _logService.LogAdded += OnLogAdded;
        _ = LoadLogsAsync();

        // 订阅实时采集：连接建立后采集服务每 1 秒推送一次解析好的变量快照
        _acquisition.DataReceived += OnDeviceDataReceived;

        // 连接断开时复位仪表数据（退出报警状态，等待重连后刷新）
        _modbusTcp.ConnectionChanged += OnModbusConnectionChanged;

        // 6 个站点（对应设备模块 1~6）；未连接时初始值 0、无报警限值；
        // 连接后温度/湿度、高/低限值、报警启用全部来自 PLC 变量表实时数据
        for (int i = 1; i <= 6; i++)
        {
            Stations.Add(new StationData { StationName = $"{i}#站点" });
        }

        // 构建趋势序列：每个站点温度 + 湿度各一条，默认勾选 1#、2# 站点
        string[] palette = { "#22D4E6", "#F24B4B", "#F2C94C", "#2E8FFF", "#B26BFF", "#3AE374" };
        for (int i = 0; i < Stations.Count; i++)
        {
            bool visible = i < 2; // 默认勾选前 2 个站点
            TrendSeries.Add(new TrendSeries
            {
                Title = $"{i + 1}#站点温度",
                ColorHex = palette[i % palette.Length],
                IsVisible = visible
            });
            TrendSeries.Add(new TrendSeries
            {
                Title = $"{i + 1}#站点湿度",
                ColorHex = palette[(i + 1) % palette.Length],
                IsVisible = visible
            });
        }

        // 订阅各站点报警状态变化，统计报警数量
        foreach (var station in Stations)
        {
            station.AlarmStateChanged += (_, _) => RaiseAlarmCount();
        }
    }

    /// <summary>
    /// 实时采集回调（后台线程）：把一次快照里的实时温湿度、高/低限值、报警启用分发给 6 个站点。
    /// 站点索引 0~5 对应模块 1~6，与仪表盘 1#~6#站点一一对应。
    /// </summary>
    private void OnDeviceDataReceived(object? sender, AcquisitionSnapshot snapshot)
    {
        RunOnUi(() => ApplySnapshot(snapshot));
    }

    /// <summary>把一次采集快照按变量名写入各站点（UI 线程执行）。</summary>
    private void ApplySnapshot(AcquisitionSnapshot snapshot)
    {
        for (int i = 0; i < Stations.Count; i++)
        {
            int moduleNo = i + 1;
            if (!snapshot.TryGet($"模块{moduleNo}温度", out var temperature)
                || !snapshot.TryGet($"模块{moduleNo}湿度", out var humidity))
            {
                continue;
            }

            var station = Stations[i];

            // ① 先写入 PLC 的报警限值与报警启用标志（保证随后的数值变化按新限值判定）
            if (snapshot.TryGet($"模块{moduleNo}温度高限", out var tempHigh)) station.TempHighLimit = tempHigh.Value;
            if (snapshot.TryGet($"模块{moduleNo}温度低限", out var tempLow)) station.TempLowLimit = tempLow.Value;
            if (snapshot.TryGet($"模块{moduleNo}湿度高限", out var humiHigh)) station.HumiHighLimit = humiHigh.Value;
            if (snapshot.TryGet($"模块{moduleNo}湿度低限", out var humiLow)) station.HumiLowLimit = humiLow.Value;
            if (snapshot.TryGet($"模块{moduleNo}温度报警启用", out var tempEnable)) station.TempAlarmEnabled = tempEnable.IsBitOn;
            if (snapshot.TryGet($"模块{moduleNo}湿度报警启用", out var humiEnable)) station.HumiAlarmEnabled = humiEnable.IsBitOn;

            // ② 写入实时温湿度（触发仪表颜色 / 报警统计联动），最后标记已收到数据
            PushDeviceDataCore(i, temperature.Value, humidity.Value, snapshot.Timestamp);
            station.HasData = true;

            // ③ 识别本测点报警状态翻转，写入报警信息日志（高/低限超限统一一个异常状态码）
            TrackAlarmTransitions(i, station);
        }
    }

    /// <summary>
    /// 比较某站点本次与上一次的温度/湿度报警状态：
    /// 正常 → 异常 写入一条异常记录；异常 → 恢复 把活动异常记录标记为已恢复。
    /// </summary>
    private void TrackAlarmTransitions(int stationIndex, StationData station)
    {
        bool tempAlarm = station.IsTempAlarm;
        if (tempAlarm != _prevTempAlarm[stationIndex])
        {
            _prevTempAlarm[stationIndex] = tempAlarm;
            _ = HandleAlarmTransitionAsync(station, stationIndex + 1, "温度", tempAlarm,
                station.Temperature, station.TempHighLimit, station.TempLowLimit);
        }

        bool humiAlarm = station.IsHumiAlarm;
        if (humiAlarm != _prevHumiAlarm[stationIndex])
        {
            _prevHumiAlarm[stationIndex] = humiAlarm;
            _ = HandleAlarmTransitionAsync(station, stationIndex + 1, "湿度", humiAlarm,
                station.Humidity, station.HumiHighLimit, station.HumiLowLimit);
        }
    }

    /// <summary>写报警日志（后台线程执行，失败不影响监控主流程）。</summary>
    private async Task HandleAlarmTransitionAsync(StationData station, int moduleNo, string alarmItem,
        bool alarm, double value, double highLimit, double lowLimit)
    {
        try
        {
            if (alarm)
            {
                await _alarmLogService.AlarmAsync(moduleNo, station.StationName, alarmItem, value, highLimit, lowLimit)
                    .ConfigureAwait(false);
            }
            else
            {
                await _alarmLogService.RecoverAsync(moduleNo, station.StationName, alarmItem, value).ConfigureAwait(false);
            }
        }
        catch
        {
            // 报警日志写入失败不影响采集与界面刷新
        }
    }

    /// <summary>连接状态变化（后台线程）：断开后复位 6 个站点，清除实时值与报警状态。</summary>
    private void OnModbusConnectionChanged(object? sender, bool connected)
    {
        if (connected) return;

        RunOnUi(() =>
        {
            foreach (var station in Stations)
            {
                station.Reset();
            }

            // 清空报警状态记忆：重连后若仍超限重新判定，报警日志服务按测点标记去重，不会重复写日志
            Array.Clear(_prevTempAlarm);
            Array.Clear(_prevHumiAlarm);
        });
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

    /// <summary>
    /// 【统一数据入口】写入某站点的最新温湿度。
    /// 一处调用，三处同步：① 仪表盘实时值 ② 趋势曲线采样点 ③ 报警状态统计。
    /// 本方法线程安全：无论从采集线程还是 UI 线程调用，都会自动切回 UI 线程执行。
    /// </summary>
    /// <param name="stationIndex">站点索引（0 起，对应 Stations 集合顺序）。</param>
    /// <param name="temperature">温度值（℃）。</param>
    /// <param name="humidity">湿度值（%RH）。</param>
    /// <param name="timestamp">采样时间，可省略（默认当前时间）。</param>
    public void PushDeviceData(int stationIndex, double temperature, double humidity, DateTime? timestamp = null)
    {
        RunOnUi(() =>
        {
            if (stationIndex >= 0 && stationIndex < Stations.Count)
            {
                Stations[stationIndex].HasData = true;
            }
            PushDeviceDataCore(stationIndex, temperature, humidity, timestamp);
        });
    }

    private void PushDeviceDataCore(int stationIndex, double temperature, double humidity, DateTime? timestamp)
    {
        if (stationIndex < 0 || stationIndex >= Stations.Count) return;

        var now = timestamp ?? DateTime.Now;

        // ① 更新仪表盘实时值（StationData 的 setter 会触发报警状态变化通知）
        Stations[stationIndex].Temperature = temperature;
        Stations[stationIndex].Humidity = humidity;

        // ② 推入趋势曲线采样点
        TrendSeries[stationIndex * 2].AddPoint(now, temperature);
        TrendSeries[stationIndex * 2 + 1].AddPoint(now, humidity);
    }

    /// <summary>重新统计报警站点数量并广播。</summary>
    private void RaiseAlarmCount() => AlarmCountChanged?.Invoke(this, AlarmCount);

    /// <summary>加载最近日志到首页日志区（切回 UI 线程执行）。</summary>
    private async Task LoadLogsAsync()
    {
        try
        {
            var logs = await _logService.GetRecentAsync(MaxLogs);
            void Replace()
            {
                Logs.Clear();
                foreach (var log in logs)
                {
                    Logs.Add(log);
                }
            }

            if (_uiContext is not null && SynchronizationContext.Current != _uiContext)
            {
                _uiContext.Post(_ => Replace(), null);
            }
            else
            {
                Replace();
            }
        }
        catch
        {
            // 首页日志加载失败不影响监控主流程
        }
    }

    /// <summary>收到新日志：插入首页日志区顶部并保持数量上限。</summary>
    private void OnLogAdded(object? sender, LogEntity log)
    {
        void Insert()
        {
            Logs.Insert(0, log);
            while (Logs.Count > MaxLogs)
            {
                Logs.RemoveAt(Logs.Count - 1);
            }
        }

        if (_uiContext is not null && SynchronizationContext.Current != _uiContext)
        {
            _uiContext.Post(_ => Insert(), null);
        }
        else
        {
            Insert();
        }
    }

    /// <summary>释放事件订阅（切换账号 / 退出时由主视图模型调用，避免旧页面继续接收采集回调）。</summary>
    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;

        _logService.LogAdded -= OnLogAdded;
        _acquisition.DataReceived -= OnDeviceDataReceived;
        _modbusTcp.ConnectionChanged -= OnModbusConnectionChanged;
    }
}
