using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Globalization;
using System.IO;
using System.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using MultiTHMonitor.BLL.Interfaces;
using MultiTHMonitor.Core.Entities;
using MultiTHMonitor.Core.Models;
using MultiTHMonitor.ViewModel.Base;
using MultiTHMonitor.ViewModel.Notifications;

namespace MultiTHMonitor.ViewModel.ViewModels;

/// <summary>
/// 历史趋势页面视图模型：
/// <para>· 筛选：站点胶囊显隐、温度/湿度切换、快捷时间档位与自定义起止时间；</para>
/// <para>· 查询：调用 <see cref="IHistoryService"/> 分桶聚合，站点/指标切换仅重建图表快照，不重复查库；</para>
/// <para>· 摘要：KPI、站点统计表、报警事件列表（点击事件定位到曲线时刻）；</para>
/// <para>· 实时：订阅「设备报警」日志，异常或恢复正常后自动刷新当前实时范围，事件列表无需手动刷新；</para>
/// <para>· 导出：按当前站点与时间范围导出原始采样 CSV（由视图弹出保存对话框）。</para>
/// </summary>
public partial class TrendViewModel : ViewModelBase, IDisposable
{
    /// <summary>站点配色：正常曲线避开红色（红色仅用于报警语义）。</summary>
    private static readonly string[] StationPalette =
    {
        "#22D4E6", "#F2C94C", "#4B9BFF", "#B26BFF", "#3AE374", "#FF8A65",
    };

    /// <summary>报警事件列表最多展示条数（可滚动查看，避免大量重复异常把恢复事件挤出列表）。</summary>
    private const int MaxEventItems = 200;

    /// <summary>收到设备报警日志后的合并延迟：短时间内多条异常/恢复日志只触发一次刷新。</summary>
    private const int AutoRefreshDelayMs = 1200;

    /// <summary>判定「实时范围」的容差：结束时间距当前不超过该分钟数时，认为用户在跟看最新数据。</summary>
    private const double LiveRangeToleranceMinutes = 5;

    private readonly IHistoryService _historyService;
    private readonly IToastService _toast;
    private readonly ILogService _logService;
    private readonly SynchronizationContext? _syncContext;

    /// <summary>最近一次查询结果（站点显隐 / 指标切换基于它重建视图，不再查库）。</summary>
    private HistoryQueryResult? _result;

    /// <summary>当前查询使用的起止时间（导出与刷新使用）。</summary>
    private DateTime _currentFrom;
    private DateTime _currentTo;

    /// <summary>当前选中的快捷档位键；null 表示自定义时间。</summary>
    private string? _activeRangeKey;

    /// <summary>
    /// 是否跟随实时：快捷档位，或自定义查询的结束时间贴近当前。
    /// 为 true 时收到设备报警日志（异常 / 恢复正常）会自动重新查询并刷新事件列表；查看历史区间时不打扰用户。
    /// </summary>
    private bool _followLive = true;

    /// <summary>点击报警事件后需要高亮的时刻。</summary>
    private DateTime? _highlightTime;

    /// <summary>查询版本号：快速连续查询时丢弃过期结果。</summary>
    private int _queryVersion;

    /// <summary>自动刷新令牌：后到的日志会作废旧令牌，实现短时间内的日志合并。</summary>
    private int _autoRefreshToken;

    /// <summary>是否已释放（释放后不再响应日志事件）。</summary>
    private bool _disposed;

    /// <summary>当前是否处于历史趋势页面（由主视图模型在导航时设置；非激活页不自动查询）。</summary>
    public bool IsActive { get; set; }

    // ===== 筛选状态 =====

    /// <summary>站点筛选项（1#~6#站点）。</summary>
    public ObservableCollection<HistoryStationOption> StationOptions { get; } = new();

    /// <summary>时间范围快捷档位。</summary>
    public IReadOnlyList<HistoryRangeOption> RangeOptions { get; }

    /// <summary>查询开始时间文本（可编辑，格式 yyyy-MM-dd HH:mm）。</summary>
    [ObservableProperty]
    private string _fromText = string.Empty;

    /// <summary>查询结束时间文本（可编辑，格式 yyyy-MM-dd HH:mm）。</summary>
    [ObservableProperty]
    private string _toText = string.Empty;

    /// <summary>当前指标：temp / humi。</summary>
    [ObservableProperty]
    private string _selectedMetric = "temp";

    /// <summary>温度按钮是否选中。</summary>
    [ObservableProperty]
    private bool _isTempSelected = true;

    /// <summary>湿度按钮是否选中。</summary>
    [ObservableProperty]
    private bool _isHumiSelected;

    // ===== 加载 / 图表状态 =====

    /// <summary>是否正在查询。</summary>
    [ObservableProperty]
    private bool _isLoading;

    /// <summary>是否有可展示的历史数据。</summary>
    [ObservableProperty]
    private bool _hasData;

    /// <summary>当前视图是否为空态。</summary>
    [ObservableProperty]
    private bool _isEmpty = true;

    /// <summary>空态提示文本。</summary>
    [ObservableProperty]
    private string _emptyText = "连接设备采集后，历史数据将自动记录并在此展示";

    /// <summary>图表绘制快照（赋值给 HistoryTrendChart）。</summary>
    [ObservableProperty]
    private HistoryChartSnapshot? _chartSnapshot;

    /// <summary>图表标题。</summary>
    [ObservableProperty]
    private string _chartTitle = "站点温度趋势";

    /// <summary>图表副标题（范围 · 分桶 · 桶数）。</summary>
    [ObservableProperty]
    private string _chartSubtitle = "近24小时 · 5 分钟聚合";

    /// <summary>当前指标中文名。</summary>
    [ObservableProperty]
    private string _metricLabel = "温度";

    /// <summary>当前指标单位。</summary>
    [ObservableProperty]
    private string _metricUnit = "℃";

    /// <summary>当前是否有可用的参考限值（未连接设备时为空）。</summary>
    [ObservableProperty]
    private bool _hasReferenceLimit;

    /// <summary>高限图例文本。</summary>
    [ObservableProperty]
    private string _highLimitText = string.Empty;

    /// <summary>低限图例文本。</summary>
    [ObservableProperty]
    private string _lowLimitText = string.Empty;

    // ===== KPI 摘要 =====

    [ObservableProperty]
    private string _avgLabel = "平均温度";

    [ObservableProperty]
    private string _avgValue = "—";

    [ObservableProperty]
    private string _maxLabel = "最高温度";

    [ObservableProperty]
    private string _maxValue = "—";

    [ObservableProperty]
    private string _maxNote = "—";

    [ObservableProperty]
    private string _minLabel = "最低温度";

    [ObservableProperty]
    private string _minValue = "—";

    [ObservableProperty]
    private string _minNote = "—";

    [ObservableProperty]
    private int _alarmCount;

    [ObservableProperty]
    private bool _hasAlarmCount;

    // ===== 站点统计表与报警事件 =====

    /// <summary>站点统计行。</summary>
    public ObservableCollection<HistoryStatRow> StationStats { get; } = new();

    /// <summary>站点统计表副标题。</summary>
    [ObservableProperty]
    private string _statSubTitle = "所选站点 · 温度";

    /// <summary>报警事件列表。</summary>
    public ObservableCollection<HistoryEventItem> AlarmEvents { get; } = new();

    /// <summary>是否有报警事件。</summary>
    [ObservableProperty]
    private bool _hasAlarmEvents;

    /// <summary>请求导出 CSV（由视图弹出保存文件对话框后回调 <see cref="ExportToFileAsync"/>）。</summary>
    public event EventHandler? ExportRequested;

    /// <summary>导出文件默认名称提示。</summary>
    public string ExportFileNameHint => $"趋势_{_currentFrom:yyyyMMdd_HHmm}_{_currentTo:yyyyMMdd_HHmm}";

    public TrendViewModel(IHistoryService historyService, IToastService toastService, ILogService logService)
    {
        _historyService = historyService;
        _toast = toastService;
        _logService = logService;
        _syncContext = SynchronizationContext.Current;

        // 设备报警日志（异常 / 恢复正常）写入后自动刷新页面，事件列表与报警时段阴影实时更新
        _logService.LogAdded += OnAlarmLogAdded;

        for (int i = 0; i < 6; i++)
        {
            var option = new HistoryStationOption(i + 1, $"{i + 1}#站点", StationPalette[i], true);
            option.PropertyChanged += OnStationOptionChanged;
            StationOptions.Add(option);
        }

        RangeOptions = new List<HistoryRangeOption>
        {
            new("1h", "近1小时", TimeSpan.FromHours(1)),
            new("6h", "近6小时", TimeSpan.FromHours(6)),
            new("24h", "近24小时", TimeSpan.FromHours(24)) { IsSelected = true },
            new("7d", "近7天", TimeSpan.FromDays(7)),
            new("30d", "近30天", TimeSpan.FromDays(30)),
        };

        var now = DateTime.Now;
        _currentTo = now;
        _currentFrom = now - TimeSpan.FromHours(24);
        _activeRangeKey = "24h";
        _followLive = true;
        FromText = FormatTime(_currentFrom);
        ToText = FormatTime(_currentTo);
    }

    partial void OnSelectedMetricChanged(string value)
    {
        IsTempSelected = value == "temp";
        IsHumiSelected = value == "humi";
        if (_result is not null)
        {
            RebuildViewData();
        }
    }

    /// <summary>站点勾选变化：仅重建图表快照与摘要，不重新查询数据库。</summary>
    private void OnStationOptionChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(HistoryStationOption.IsSelected) && _result is not null)
        {
            RebuildViewData();
        }
    }

    // ===== 命令 =====

    /// <summary>切换指标：温度 / 湿度。</summary>
    [RelayCommand]
    private void SelectMetric(string? metric)
    {
        if (metric != "temp" && metric != "humi")
        {
            return;
        }

        SelectedMetric = metric;
    }

    /// <summary>切换站点显隐。</summary>
    [RelayCommand]
    private void ToggleStation(HistoryStationOption? option)
    {
        if (option is null)
        {
            return;
        }

        option.IsSelected = !option.IsSelected;
    }

    /// <summary>选择快捷时间档位：以当前时间为终点重新计算范围并查询。</summary>
    [RelayCommand]
    private async Task SelectRangeAsync(HistoryRangeOption? option)
    {
        if (option is null)
        {
            return;
        }

        foreach (var item in RangeOptions)
        {
            item.IsSelected = ReferenceEquals(item, option);
        }

        _activeRangeKey = option.Key;
        var now = DateTime.Now;
        var from = now - option.Span;
        FromText = FormatTime(from);
        ToText = FormatTime(now);
        await QueryCoreAsync(from, now);
    }

    /// <summary>查询：按自定义起止时间查询（格式无效时提示）。</summary>
    [RelayCommand]
    private async Task QueryAsync()
    {
        if (!TryParseCustomRange(out var from, out var to))
        {
            _toast.Warning("时间格式无效，请按 yyyy-MM-dd HH:mm 填写开始与结束时间");
            return;
        }

        foreach (var item in RangeOptions)
        {
            item.IsSelected = false;
        }

        _activeRangeKey = null;
        await QueryCoreAsync(from, to);
    }

    /// <summary>刷新：按当前档位（重新对齐到当前时间）或自定义时间重新查询。</summary>
    [RelayCommand]
    private void Refresh() => _ = RefreshAsync();

    /// <summary>
    /// 页面激活 / 点击刷新时调用：快捷档位按当前时间重新对齐；自定义时间按输入框内容查询。
    /// </summary>
    public async Task RefreshAsync()
    {
        if (_activeRangeKey is not null)
        {
            var option = RangeOptions.FirstOrDefault(r => r.Key == _activeRangeKey);
            if (option is not null)
            {
                var now = DateTime.Now;
                var from = now - option.Span;
                FromText = FormatTime(from);
                ToText = FormatTime(now);
                await QueryCoreAsync(from, now);
                return;
            }
        }

        if (TryParseCustomRange(out var customFrom, out var customTo))
        {
            await QueryCoreAsync(customFrom, customTo);
        }
        else
        {
            _toast.Warning("时间格式无效，请按 yyyy-MM-dd HH:mm 填写开始与结束时间");
        }
    }

    /// <summary>点击报警事件：在图表上高亮该事件时刻。</summary>
    [RelayCommand]
    private void LocateEvent(HistoryEventItem? item)
    {
        if (item is null || _result is null)
        {
            return;
        }

        _highlightTime = item.Time;
        RebuildViewData();
    }

    /// <summary>导出 CSV：校验范围后请求视图弹出保存对话框。</summary>
    [RelayCommand]
    private void ExportCsv()
    {
        if (_result is null || IsEmpty)
        {
            _toast.Warning("当前没有可导出的历史数据");
            return;
        }

        if (!StationOptions.Any(s => s.IsSelected))
        {
            _toast.Warning("请至少选择一个站点后再导出");
            return;
        }

        if ((_currentTo - _currentFrom).TotalDays > 7.0)
        {
            _toast.Warning("导出原始采样数据请将时间范围控制在 7 天以内");
            return;
        }

        ExportRequested?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>
    /// 由视图在保存对话框确认路径后调用：导出当前站点与时间范围的原始采样 CSV。
    /// </summary>
    public async Task ExportToFileAsync(string filePath)
    {
        try
        {
            var modules = StationOptions.Where(s => s.IsSelected).Select(s => s.ModuleNo).ToList();
            var bytes = await _historyService.ExportCsvAsync(new HistoryQuery
            {
                From = _currentFrom,
                To = _currentTo,
                ModuleNos = modules,
            });

            var directory = Path.GetDirectoryName(filePath);
            if (!string.IsNullOrEmpty(directory) && !Directory.Exists(directory))
            {
                Directory.CreateDirectory(directory);
            }

            await File.WriteAllBytesAsync(filePath, bytes);
            _toast.Success($"已导出历史数据：{Path.GetFileName(filePath)}");
        }
        catch (Exception ex)
        {
            _toast.Error($"导出失败：{ex.Message}");
        }
    }

    // ===== 查询核心 =====

    /// <summary>执行查询：校验并夹紧时间范围，成功后缓存结果并刷新视图。</summary>
    private async Task QueryCoreAsync(DateTime from, DateTime to, bool keepHighlight = false)
    {
        var now = DateTime.Now;
        if (to > now)
        {
            to = now;
        }

        // 手动查询时记录是否在跟看最新数据：结束时间贴近当前才算实时范围（拖看历史区间不自动刷新）
        bool liveQuery = (now - to).TotalMinutes <= LiveRangeToleranceMinutes;

        if (from >= to)
        {
            _toast.Warning("开始时间必须早于结束时间");
            return;
        }

        int retentionDays = Math.Max(1, _historyService.RetentionDays);
        var earliest = now.AddDays(-retentionDays);
        if (from < earliest)
        {
            from = earliest;
            _toast.Info($"已按保留期调整为最近 {retentionDays} 天内的数据");
        }

        if (from >= to)
        {
            _toast.Warning("所选时间范围内没有可查询的数据");
            return;
        }

        int version = ++_queryVersion;
        IsLoading = true;
        try
        {
            var result = await _historyService.QueryAsync(new HistoryQuery { From = from, To = to });
            if (version != _queryVersion)
            {
                return;
            }

            _result = result;
            _currentFrom = result.From;
            _currentTo = result.To;
            if (!keepHighlight)
            {
                _followLive = _activeRangeKey is not null || liveQuery;
            }

            if (!keepHighlight || _highlightTime is null
                || _highlightTime < result.From || _highlightTime > result.To)
            {
                _highlightTime = null;
            }

            FromText = FormatTime(result.From);
            ToText = FormatTime(result.To);
            RebuildViewData();
        }
        catch (Exception ex)
        {
            if (version == _queryVersion)
            {
                _toast.Error($"查询历史趋势失败：{ex.Message}");
            }
        }
        finally
        {
            if (version == _queryVersion)
            {
                IsLoading = false;
            }
        }
    }

    // ===== 报警日志实时刷新 =====

    /// <summary>收到新日志：仅「设备报警」来源（异常或恢复正常）需要刷新事件列表与报警时段。</summary>
    private void OnAlarmLogAdded(object? sender, LogEntity log)
    {
        if (_disposed || log.Source != IAlarmLogService.Source)
        {
            return;
        }

        QueueAutoRefresh();
    }

    /// <summary>合并短时间内的多条报警/恢复日志，延迟后触发一次自动刷新。</summary>
    private void QueueAutoRefresh()
    {
        int token = Interlocked.Increment(ref _autoRefreshToken);
        _ = Task.Run(async () =>
        {
            await Task.Delay(AutoRefreshDelayMs).ConfigureAwait(false);
            if (_disposed || Volatile.Read(ref _autoRefreshToken) != token)
            {
                return;
            }

            void Run() => _ = AutoRefreshAsync();
            if (_syncContext is not null && SynchronizationContext.Current != _syncContext)
            {
                _syncContext.Post(_ => Run(), null);
            }
            else
            {
                Run();
            }
        });
    }

    /// <summary>
    /// 自动刷新：仅当页面激活且正在查看「实时范围」（快捷档位，或自定义结束时间贴近当前）时重新查询，
    /// 跟看历史区间时不打扰用户的查询结果与定位线。
    /// </summary>
    private async Task AutoRefreshAsync()
    {
        if (_disposed || !IsActive || !_followLive)
        {
            return;
        }

        var now = DateTime.Now;
        if (_activeRangeKey is not null)
        {
            var option = RangeOptions.FirstOrDefault(r => r.Key == _activeRangeKey);
            if (option is not null)
            {
                var from = now - option.Span;
                FromText = FormatTime(from);
                ToText = FormatTime(now);
                await QueryCoreAsync(from, now, keepHighlight: true);
                return;
            }
        }

        // 自定义时间但处于实时范围：起点不变，结束时间跟到最新时刻
        await QueryCoreAsync(_currentFrom, now, keepHighlight: true);
    }

    /// <inheritdoc />
    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        _logService.LogAdded -= OnAlarmLogAdded;
    }

    // ===== 视图重建（缓存结果 → 图表快照 + 摘要） =====

    private void RebuildViewData()
    {
        var result = _result;
        if (result is null)
        {
            return;
        }

        string metric = SelectedMetric == "humi" ? "humi" : "temp";
        string metricLabel = metric == "humi" ? "湿度" : "温度";
        string unit = metric == "humi" ? "%RH" : "℃";
        var visible = StationOptions.Where(s => s.IsSelected).ToList();

        MetricLabel = metricLabel;
        MetricUnit = unit;
        ChartTitle = $"站点{metricLabel}趋势";

        string rangeText = RangeOptions.FirstOrDefault(r => r.IsSelected)?.Label ?? "自定义";
        int bucketCount = (int)Math.Ceiling((result.To - result.From).TotalSeconds / Math.Max(1, result.BucketSeconds));
        ChartSubtitle = result.SampleCount == 0
            ? $"{rangeText} · {result.BucketText} · 暂无采样数据"
            : $"{rangeText} · {result.BucketText} · 约 {bucketCount} 个时间桶";

        var seriesByModule = result.Series.ToDictionary(s => s.ModuleNo);

        // 参考限值：取首个可见且有当前限值快照的站点
        HistoryStationLimit? reference = null;
        string referenceStation = string.Empty;
        foreach (var option in visible)
        {
            if (result.LimitsByModule.TryGetValue(option.ModuleNo, out var limit))
            {
                reference = limit;
                referenceStation = option.Name;
                break;
            }
        }

        HasReferenceLimit = reference is not null;
        if (reference is not null)
        {
            HighLimitText = $"高限 {(metric == "humi" ? reference.HumiHighLimit : reference.TempHighLimit):0.0}{unit}";
            LowLimitText = $"低限 {(metric == "humi" ? reference.HumiLowLimit : reference.TempLowLimit):0.0}{unit}";
        }
        else
        {
            HighLimitText = string.Empty;
            LowLimitText = string.Empty;
        }

        // 图表序列：包含全部 6 个站点（不可见的由控件按 IsVisible 过滤）
        var chartSeries = new List<HistoryChartSeries>(6);
        foreach (var option in StationOptions)
        {
            seriesByModule.TryGetValue(option.ModuleNo, out var series);
            chartSeries.Add(new HistoryChartSeries
            {
                ModuleNo = option.ModuleNo,
                Title = option.Name,
                ColorHex = option.ColorHex,
                IsVisible = option.IsSelected,
                Points = series?.Points ?? Array.Empty<HistoryPoint>(),
            });
        }

        // 报警时段：当前指标 + 可见站点（异常→恢复 配对）
        var visibleIds = visible.Select(v => v.ModuleNo).ToHashSet();
        var bands = BuildAlarmBands(result, metric, visibleIds);

        bool anyVisiblePoints = visible.Any(v =>
            seriesByModule.TryGetValue(v.ModuleNo, out var s) && s.Points.Count > 0);

        EmptyText = visible.Count == 0
            ? "请至少选择一个站点查看趋势"
            : result.SampleCount == 0
                ? "该时间范围内暂无历史数据，连接设备采集后将自动记录"
                : !anyVisiblePoints
                    ? "所选站点在该时间范围内暂无历史数据"
                    : string.Empty;

        IsEmpty = EmptyText.Length > 0;
        HasData = !IsEmpty;

        ChartSnapshot = new HistoryChartSnapshot
        {
            From = result.From,
            To = result.To,
            Metric = metric,
            MetricLabel = metricLabel,
            Unit = unit,
            BucketSeconds = result.BucketSeconds,
            IsRaw = result.IsRaw,
            Series = chartSeries,
            ReferenceLimit = reference,
            ReferenceLimitStation = referenceStation,
            LimitsByModule = result.LimitsByModule,
            AlarmBands = bands,
            HighlightTime = _highlightTime,
            EmptyText = EmptyText,
        };

        UpdateSummary(result, metric, metricLabel, unit, visible, seriesByModule, visibleIds);
    }

    /// <summary>把异常/恢复日志按站点配对成报警时段（仅当前指标与可见站点）。</summary>
    private static List<HistoryAlarmBand> BuildAlarmBands(HistoryQueryResult result, string metric, HashSet<int> modules)
    {
        var bands = new List<HistoryAlarmBand>();
        var open = new Dictionary<int, DateTime>();

        foreach (var item in result.AlarmEvents)
        {
            if (item.Metric != metric || !modules.Contains(item.ModuleNo))
            {
                continue;
            }

            if (item.IsAlarm)
            {
                if (!open.ContainsKey(item.ModuleNo))
                {
                    open[item.ModuleNo] = item.Time;
                }
            }
            else if (open.TryGetValue(item.ModuleNo, out var start))
            {
                open.Remove(item.ModuleNo);
                var end = item.Time > result.To ? result.To : item.Time;
                if (end >= start)
                {
                    bands.Add(new HistoryAlarmBand { ModuleNo = item.ModuleNo, Start = start, End = end });
                }
            }
        }

        foreach (var pair in open)
        {
            bands.Add(new HistoryAlarmBand { ModuleNo = pair.Key, Start = pair.Value, End = result.To });
        }

        bands.Sort((a, b) => a.Start.CompareTo(b.Start));
        return bands;
    }

    /// <summary>根据查询结果与筛选项计算 KPI、站点统计表与报警事件列表。</summary>
    private void UpdateSummary(
        HistoryQueryResult result, string metric, string metricLabel, string unit,
        List<HistoryStationOption> visible, Dictionary<int, HistorySeries> seriesByModule, HashSet<int> visibleIds)
    {
        AvgLabel = $"平均{metricLabel}";
        MaxLabel = $"最高{metricLabel}";
        MinLabel = $"最低{metricLabel}";
        StatSubTitle = $"所选站点 · {metricLabel}";

        var metricAlarms = result.AlarmEvents
            .Where(e => e.Metric == metric && visibleIds.Contains(e.ModuleNo))
            .ToList();

        int alarmCount = metricAlarms.Count(e => e.IsAlarm);
        AlarmCount = alarmCount;
        HasAlarmCount = alarmCount > 0;

        StationStats.Clear();

        if (visible.Count == 0)
        {
            AvgValue = MaxValue = MinValue = "—";
            MaxNote = MinNote = "未选择站点";
            AlarmEvents.Clear();
            HasAlarmEvents = false;
            return;
        }

        double sumWeighted = 0;
        long totalWeight = 0;
        double maxValue = double.MinValue;
        double minValue = double.MaxValue;
        int maxModule = 0, minModule = 0;
        bool anyPoint = false;

        foreach (var option in visible)
        {
            seriesByModule.TryGetValue(option.ModuleNo, out var series);
            int stationAlarms = metricAlarms.Count(e => e.IsAlarm && e.ModuleNo == option.ModuleNo);

            if (series is null || series.Points.Count == 0)
            {
                StationStats.Add(new HistoryStatRow(option.Name, option.ColorHex, "—", "—", "—",
                    stationAlarms, "无数据", "none"));
                continue;
            }

            double stationMax = double.MinValue;
            double stationMin = double.MaxValue;
            double stationWeighted = 0;
            long stationWeight = 0;

            foreach (var point in series.Points)
            {
                double avg, min, max;
                if (metric == "humi")
                {
                    avg = point.AvgHumi;
                    min = point.MinHumi;
                    max = point.MaxHumi;
                }
                else
                {
                    avg = point.AvgTemp;
                    min = point.MinTemp;
                    max = point.MaxTemp;
                }

                int samples = Math.Max(1, point.Samples);
                stationMax = Math.Max(stationMax, max);
                stationMin = Math.Min(stationMin, min);
                stationWeighted += avg * samples;
                stationWeight += samples;
            }

            anyPoint = true;
            double stationAvg = stationWeight > 0 ? stationWeighted / stationWeight : 0;
            sumWeighted += stationWeighted;
            totalWeight += stationWeight;

            if (stationMax > maxValue)
            {
                maxValue = stationMax;
                maxModule = option.ModuleNo;
            }

            if (stationMin < minValue)
            {
                minValue = stationMin;
                minModule = option.ModuleNo;
            }

            bool isAlarm = stationAlarms > 0;
            StationStats.Add(new HistoryStatRow(
                option.Name,
                option.ColorHex,
                $"{stationMax:0.0}{unit}",
                $"{stationMin:0.0}{unit}",
                $"{stationAvg:0.0}{unit}",
                stationAlarms,
                isAlarm ? $"超限 {stationAlarms} 次" : "正常",
                isAlarm ? "alarm" : "normal"));
        }

        if (anyPoint)
        {
            AvgValue = $"{(totalWeight > 0 ? sumWeighted / totalWeight : 0):0.0}";
            MaxValue = $"{maxValue:0.0}";
            MinValue = $"{minValue:0.0}";

            string maxName = StationOptions.FirstOrDefault(o => o.ModuleNo == maxModule)?.Name ?? $"{maxModule}#站点";
            string minName = StationOptions.FirstOrDefault(o => o.ModuleNo == minModule)?.Name ?? $"{minModule}#站点";
            MaxNote = $"来自 {maxName}{ExceedNote(result, metric, maxModule, maxValue, true)}";
            MinNote = $"来自 {minName}{ExceedNote(result, metric, minModule, minValue, false)}";
        }
        else
        {
            AvgValue = MaxValue = MinValue = "—";
            MaxNote = MinNote = "暂无数据";
        }

        // 报警事件列表：按时间倒序（异常与恢复正常均展示），最多展示 MaxEventItems 条
        AlarmEvents.Clear();
        foreach (var item in metricAlarms
                     .OrderByDescending(e => e.Time)
                     .ThenByDescending(e => e.LogId)
                     .Take(MaxEventItems))
        {
            AlarmEvents.Add(BuildEventItem(item, unit));
        }

        HasAlarmEvents = AlarmEvents.Count > 0;
    }

    /// <summary>最高/最低值是否超过对应站点的限值，用于 KPI 注释。</summary>
    private static string ExceedNote(HistoryQueryResult result, string metric, int moduleNo, double value, bool isMax)
    {
        if (!result.LimitsByModule.TryGetValue(moduleNo, out var limit))
        {
            return string.Empty;
        }

        if (metric == "humi")
        {
            if (limit.HumiAlarmEnabled && isMax && value >= limit.HumiHighLimit) return " · 超过高限";
            if (limit.HumiAlarmEnabled && !isMax && value <= limit.HumiLowLimit) return " · 低于低限";
        }
        else
        {
            if (limit.TempAlarmEnabled && isMax && value >= limit.TempHighLimit) return " · 超过高限";
            if (limit.TempAlarmEnabled && !isMax && value <= limit.TempLowLimit) return " · 低于低限";
        }

        return string.Empty;
    }

    /// <summary>把解析后的报警事件转为列表项文本。</summary>
    private static HistoryEventItem BuildEventItem(HistoryAlarmEvent item, string unit)
    {
        string timeText = item.Time.ToString("MM-dd HH:mm", CultureInfo.InvariantCulture);

        // 解析失败的兜底记录：直接展示原始日志文本
        if (string.IsNullOrEmpty(item.Metric))
        {
            return new HistoryEventItem
            {
                Time = item.Time,
                TimeText = timeText,
                IsAlarm = item.IsAlarm,
                BadgeText = item.IsAlarm ? "异常" : "已恢复",
                Title = "设备报警",
                Description = item.RawMessage,
            };
        }

        string title = $"{item.StationName} · {item.MetricLabel}";
        string description;
        if (item.Value is null)
        {
            description = item.RawMessage;
        }
        else if (item.IsAlarm)
        {
            string direction = string.IsNullOrEmpty(item.Direction) ? "越限" : item.Direction;
            string limitText = item.Limit.HasValue
                ? " " + item.Limit.Value.ToString("0.0", CultureInfo.InvariantCulture) + unit
                : string.Empty;
            description = $"{item.Value.Value:0.0}{unit} {direction}{limitText}";
        }
        else
        {
            description = $"当前值 {item.Value.Value:0.0}{unit}，回到限值范围";
        }

        return new HistoryEventItem
        {
            Time = item.Time,
            TimeText = timeText,
            IsAlarm = item.IsAlarm,
            BadgeText = item.IsAlarm ? "异常" : "已恢复",
            Title = title,
            Description = description,
        };
    }

    // ===== 时间解析辅助 =====

    private static string FormatTime(DateTime time) => time.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture);

    /// <summary>分钟精度输入格式（无秒字段）。</summary>
    private static readonly string[] MinuteFormats =
    {
        "yyyy-MM-dd HH:mm",
        "yyyy/MM/dd HH:mm",
        "yyyy/M/d H:mm",
        "yyyy-M-d H:mm",
        "yyyy-MM-dd",
    };

    /// <summary>秒精度输入格式。</summary>
    private static readonly string[] SecondFormats =
    {
        "yyyy-MM-dd HH:mm:ss",
        "yyyy/MM/dd HH:mm:ss",
        "yyyy-MM-dd HH:mm:ss.fff",
    };

    private bool TryParseCustomRange(out DateTime from, out DateTime to)
    {
        bool okFrom = TryParseDateTime(FromText, out from, out _);
        bool okTo = TryParseDateTime(ToText, out to, out bool toMinuteOnly);

        // 结束时间只精确到分钟时按「该分钟末」查询：否则当前分钟内刚写入的异常 / 恢复正常事件会被漏掉
        if (okTo && toMinuteOnly)
        {
            string input = (ToText ?? string.Empty).Trim();
            to = input.Contains(':')
                ? to.AddMinutes(1).AddTicks(-1)
                : to.AddDays(1).AddTicks(-1);
        }

        return okFrom & okTo;
    }

    private static bool TryParseDateTime(string? text, out DateTime value, out bool minuteOnly)
    {
        value = default;
        minuteOnly = false;
        if (string.IsNullOrWhiteSpace(text))
        {
            return false;
        }

        string input = text.Trim();
        if (DateTime.TryParseExact(input, MinuteFormats, CultureInfo.InvariantCulture, DateTimeStyles.None, out value))
        {
            minuteOnly = true;
            return true;
        }

        if (DateTime.TryParseExact(input, SecondFormats, CultureInfo.InvariantCulture, DateTimeStyles.None, out value))
        {
            return true;
        }

        if (DateTime.TryParse(input, CultureInfo.InvariantCulture, DateTimeStyles.None, out value))
        {
            // 自由解析：文本中时间部分没有秒也按分钟精度处理
            minuteOnly = input.Count(c => c == ':') <= 1;
            return true;
        }

        return false;
    }
}
