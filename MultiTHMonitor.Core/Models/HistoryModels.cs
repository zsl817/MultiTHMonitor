namespace MultiTHMonitor.Core.Models;

/// <summary>
/// 历史趋势查询条件（时间均为本地时间）。
/// </summary>
public sealed class HistoryQuery
{
    /// <summary>查询开始时间（含）。</summary>
    public DateTime From { get; init; }

    /// <summary>查询结束时间（含，内部按 +1 秒转为开区间）。</summary>
    public DateTime To { get; init; }

    /// <summary>要查询的站点编号集合（1~6，默认全部）。</summary>
    public IReadOnlyList<int> ModuleNos { get; init; } = new[] { 1, 2, 3, 4, 5, 6 };
}

/// <summary>
/// 某个时间桶内某站点的温湿度聚合结果。
/// </summary>
public sealed class HistoryPoint
{
    /// <summary>该桶起始时间（本地时间）。</summary>
    public DateTime Time { get; init; }

    /// <summary>温度平均值（℃）。</summary>
    public double AvgTemp { get; init; }

    /// <summary>温度最小值（℃）。</summary>
    public double MinTemp { get; init; }

    /// <summary>温度最大值（℃）。</summary>
    public double MaxTemp { get; init; }

    /// <summary>湿度平均值（%RH）。</summary>
    public double AvgHumi { get; init; }

    /// <summary>湿度最小值（%RH）。</summary>
    public double MinHumi { get; init; }

    /// <summary>湿度最大值（%RH）。</summary>
    public double MaxHumi { get; init; }

    /// <summary>该桶内的原始采样点数。</summary>
    public int Samples { get; init; }
}

/// <summary>
/// 单个站点的历史趋势序列。
/// </summary>
public sealed class HistorySeries
{
    /// <summary>站点编号（1~6）。</summary>
    public int ModuleNo { get; init; }

    /// <summary>站点名称（如「1#站点」）。</summary>
    public string StationName { get; init; } = string.Empty;

    /// <summary>按时间升序排列的聚合点。</summary>
    public IReadOnlyList<HistoryPoint> Points { get; init; } = Array.Empty<HistoryPoint>();
}

/// <summary>
/// 站点当前生效的报警限值与报警启用标志（来自实时采集快照，供历史图参考线与导出状态判断）。
/// </summary>
public sealed class HistoryStationLimit
{
    /// <summary>站点编号。</summary>
    public int ModuleNo { get; init; }

    /// <summary>温度高限（℃）。</summary>
    public double TempHighLimit { get; init; }

    /// <summary>温度低限（℃）。</summary>
    public double TempLowLimit { get; init; }

    /// <summary>湿度高限（%RH）。</summary>
    public double HumiHighLimit { get; init; }

    /// <summary>湿度低限（%RH）。</summary>
    public double HumiLowLimit { get; init; }

    /// <summary>温度报警是否启用。</summary>
    public bool TempAlarmEnabled { get; init; }

    /// <summary>湿度报警是否启用。</summary>
    public bool HumiAlarmEnabled { get; init; }
}

/// <summary>
/// 历史趋势区间内的一条设备报警事件（由 Logs 表「设备报警」来源解析而来，不单独建表）。
/// </summary>
public sealed class HistoryAlarmEvent
{
    /// <summary>日志主键。</summary>
    public long LogId { get; init; }

    /// <summary>发生时间（本地时间）。</summary>
    public DateTime Time { get; init; }

    /// <summary>是否为异常（true=异常触发，false=恢复正常）。</summary>
    public bool IsAlarm { get; init; }

    /// <summary>站点编号（无法解析时为 0）。</summary>
    public int ModuleNo { get; init; }

    /// <summary>站点名称。</summary>
    public string StationName { get; init; } = string.Empty;

    /// <summary>指标类型：temp / humi（无法解析时为空字符串）。</summary>
    public string Metric { get; init; } = string.Empty;

    /// <summary>指标中文名（温度 / 湿度）。</summary>
    public string MetricLabel { get; init; } = string.Empty;

    /// <summary>触发时的测量值（无法解析时为 null）。</summary>
    public double? Value { get; init; }

    /// <summary>触发的限值（异常事件才有）。</summary>
    public double? Limit { get; init; }

    /// <summary>越限方向：高于高限 / 低于低限。</summary>
    public string? Direction { get; init; }

    /// <summary>原始日志文本（解析失败时的兜底展示）。</summary>
    public string RawMessage { get; init; } = string.Empty;
}

/// <summary>
/// 历史趋势查询结果：序列聚合点、限值快照与报警事件。
/// </summary>
public sealed class HistoryQueryResult
{
    /// <summary>查询开始时间。</summary>
    public DateTime From { get; init; }

    /// <summary>查询结束时间。</summary>
    public DateTime To { get; init; }

    /// <summary>分桶粒度（秒）。</summary>
    public int BucketSeconds { get; init; }

    /// <summary>分桶说明文本（如「5 分钟聚合」）。</summary>
    public string BucketText { get; init; } = string.Empty;

    /// <summary>是否为原始采样粒度（未聚合）。</summary>
    public bool IsRaw { get; init; }

    /// <summary>各站点的序列（按站点编号升序）。</summary>
    public IReadOnlyList<HistorySeries> Series { get; init; } = Array.Empty<HistorySeries>();

    /// <summary>区间内的设备报警事件（按时间升序）。</summary>
    public IReadOnlyList<HistoryAlarmEvent> AlarmEvents { get; init; } = Array.Empty<HistoryAlarmEvent>();

    /// <summary>站点编号 → 当前生效限值（未连接时为空的字典）。</summary>
    public IReadOnlyDictionary<int, HistoryStationLimit> LimitsByModule { get; init; }
        = new Dictionary<int, HistoryStationLimit>();

    /// <summary>区间内原始采样点总数。</summary>
    public int SampleCount { get; init; }
}

/// <summary>分桶聚合查询的数据库行。</summary>
public sealed record HistoryBucketRow(
    int ModuleNo,
    long BucketUnix,
    double AvgTemp,
    double MinTemp,
    double MaxTemp,
    double AvgHumi,
    double MinHumi,
    double MaxHumi,
    int Samples);

/// <summary>原始采样导出查询的数据库行。</summary>
public sealed record HistoryRawRow(
    long SampleTime,
    int ModuleNo,
    double Temperature,
    double Humidity);

/// <summary>报警日志查询的数据库行。</summary>
public sealed record HistoryAlarmLogRow(
    long Id,
    int Level,
    string Message,
    DateTime CreatedAt);

/// <summary>图表中一条站点曲线（含可见性）。</summary>
public sealed class HistoryChartSeries
{
    /// <summary>站点编号。</summary>
    public int ModuleNo { get; init; }

    /// <summary>图例标题（如「1#站点」）。</summary>
    public string Title { get; init; } = string.Empty;

    /// <summary>曲线颜色（十六进制，如 #22D4E6）。</summary>
    public string ColorHex { get; init; } = "#22D4E6";

    /// <summary>是否显示该曲线。</summary>
    public bool IsVisible { get; init; } = true;

    /// <summary>聚合点（按时间升序）。</summary>
    public IReadOnlyList<HistoryPoint> Points { get; init; } = Array.Empty<HistoryPoint>();
}

/// <summary>图表报警时段阴影（由异常/恢复日志配对产生）。</summary>
public sealed class HistoryAlarmBand
{
    /// <summary>站点编号。</summary>
    public int ModuleNo { get; init; }

    /// <summary>报警开始时间。</summary>
    public DateTime Start { get; init; }

    /// <summary>报警结束时间（未恢复时取查询结束时间）。</summary>
    public DateTime End { get; init; }
}

/// <summary>
/// 历史趋势图表的完整绘制快照：ViewModel 在查询结果 / 筛选 / 指标变化时重建并赋给控件。
/// </summary>
public sealed class HistoryChartSnapshot
{
    /// <summary>X 轴起始时间。</summary>
    public DateTime From { get; init; }

    /// <summary>X 轴结束时间。</summary>
    public DateTime To { get; init; }

    /// <summary>指标类型：temp / humi。</summary>
    public string Metric { get; init; } = "temp";

    /// <summary>指标中文名（温度 / 湿度）。</summary>
    public string MetricLabel { get; init; } = "温度";

    /// <summary>指标单位（℃ / %RH）。</summary>
    public string Unit { get; init; } = "℃";

    /// <summary>分桶粒度（秒），用于悬停最近点判定与断线间隙判定。</summary>
    public int BucketSeconds { get; init; } = 10;

    /// <summary>是否为原始采样粒度（原始粒度不绘制包络带）。</summary>
    public bool IsRaw { get; init; }

    /// <summary>全部站点曲线（含不可见的，由控件按 IsVisible 过滤）。</summary>
    public IReadOnlyList<HistoryChartSeries> Series { get; init; } = Array.Empty<HistoryChartSeries>();

    /// <summary>参考限值（取首个可见且有快照的站点；null 表示不画限值线）。</summary>
    public HistoryStationLimit? ReferenceLimit { get; init; }

    /// <summary>参考限值所属站点名称。</summary>
    public string ReferenceLimitStation { get; init; } = string.Empty;

    /// <summary>站点编号 → 当前限值（用于悬停超限判定与导出状态）。</summary>
    public IReadOnlyDictionary<int, HistoryStationLimit> LimitsByModule { get; init; }
        = new Dictionary<int, HistoryStationLimit>();

    /// <summary>报警时段阴影（仅当前指标与可见站点）。</summary>
    public IReadOnlyList<HistoryAlarmBand> AlarmBands { get; init; } = Array.Empty<HistoryAlarmBand>();

    /// <summary>需要高亮的时刻（点击报警事件定位用）。</summary>
    public DateTime? HighlightTime { get; init; }

    /// <summary>没有可绘制数据时的提示文本。</summary>
    public string EmptyText { get; init; } = "暂无历史数据";
}
