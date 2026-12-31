using CommunityToolkit.Mvvm.ComponentModel;

namespace MultiTHMonitor.ViewModel.ViewModels;

/// <summary>
/// 历史趋势页的站点筛选项（胶囊）：负责显隐对应站点曲线。
/// </summary>
public partial class HistoryStationOption : ObservableObject
{
    /// <summary>站点编号（1~6）。</summary>
    public int ModuleNo { get; }

    /// <summary>站点名称（如「1#站点」）。</summary>
    public string Name { get; }

    /// <summary>站点曲线颜色（十六进制）。</summary>
    public string ColorHex { get; }

    /// <summary>是否选中显示。</summary>
    [ObservableProperty]
    private bool _isSelected;

    public HistoryStationOption(int moduleNo, string name, string colorHex, bool isSelected)
    {
        ModuleNo = moduleNo;
        Name = name;
        ColorHex = colorHex;
        _isSelected = isSelected;
    }
}

/// <summary>
/// 历史趋势页的时间范围快捷档位。
/// </summary>
public partial class HistoryRangeOption : ObservableObject
{
    /// <summary>档位键（1h / 6h / 24h / 7d / 30d）。</summary>
    public string Key { get; }

    /// <summary>按钮显示文本。</summary>
    public string Label { get; }

    /// <summary>时间跨度。</summary>
    public TimeSpan Span { get; }

    /// <summary>是否为当前选中档位。</summary>
    [ObservableProperty]
    private bool _isSelected;

    public HistoryRangeOption(string key, string label, TimeSpan span)
    {
        Key = key;
        Label = label;
        Span = span;
    }
}

/// <summary>
/// 站点统计表的一行：最高 / 最低 / 平均、报警次数与状态。
/// </summary>
public sealed class HistoryStatRow
{
    /// <summary>站点名称。</summary>
    public string StationName { get; }

    /// <summary>站点颜色。</summary>
    public string ColorHex { get; }

    /// <summary>最高值文本（带单位）。</summary>
    public string MaxText { get; }

    /// <summary>最低值文本（带单位）。</summary>
    public string MinText { get; }

    /// <summary>平均文本（带单位）。</summary>
    public string AvgText { get; }

    /// <summary>报警次数。</summary>
    public int AlarmCount { get; }

    /// <summary>状态文本（正常 / 超限 N 次 / 无数据）。</summary>
    public string StatusText { get; }

    /// <summary>状态样式：alarm / normal / none。</summary>
    public string StatusKind { get; }

    public HistoryStatRow(string stationName, string colorHex, string maxText, string minText, string avgText,
        int alarmCount, string statusText, string statusKind)
    {
        StationName = stationName;
        ColorHex = colorHex;
        MaxText = maxText;
        MinText = minText;
        AvgText = avgText;
        AlarmCount = alarmCount;
        StatusText = statusText;
        StatusKind = statusKind;
    }
}

/// <summary>
/// 报警事件列表的一条记录（由 Logs 设备报警日志整理而来）。
/// </summary>
public sealed class HistoryEventItem
{
    /// <summary>事件时间（用于点击定位）。</summary>
    public DateTime Time { get; init; }

    /// <summary>时间显示文本（MM-dd HH:mm）。</summary>
    public string TimeText { get; init; } = string.Empty;

    /// <summary>是否为异常（true=异常，false=已恢复）。</summary>
    public bool IsAlarm { get; init; }

    /// <summary>徽标文本（异常 / 已恢复）。</summary>
    public string BadgeText { get; init; } = string.Empty;

    /// <summary>标题（如「6#站点 · 温度」）。</summary>
    public string Title { get; init; } = string.Empty;

    /// <summary>描述（当前值、方向与限值，或恢复说明）。</summary>
    public string Description { get; init; } = string.Empty;
}
