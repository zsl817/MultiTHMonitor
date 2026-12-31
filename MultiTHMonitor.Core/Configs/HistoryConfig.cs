namespace MultiTHMonitor.Core.Configs;

/// <summary>
/// 历史趋势记录配置（appsettings.json 的 History 节点）：
/// 控制是否记录、采样周期、批量落盘周期与原始数据保留天数。
/// </summary>
public class HistoryConfig
{
    /// <summary>是否启用历史数据记录（关闭后不记录、不查询）。</summary>
    public bool Enabled { get; set; } = true;

    /// <summary>采样周期（秒），默认 10 秒，服务内限制 1~3600。</summary>
    public int SampleIntervalSeconds { get; set; } = 10;

    /// <summary>批量写入周期（秒），默认 5 秒，服务内限制 1~60。</summary>
    public int WriteBatchSeconds { get; set; } = 5;

    /// <summary>原始采样保留天数，默认 30 天，服务内限制 1~3650。</summary>
    public int RetentionDays { get; set; } = 30;
}
