namespace MultiTHMonitor.Core.Entities;

/// <summary>
/// 历史采样实体：一个站点在一个采样时间点对应一行。
/// 时间以 UTC Unix 秒（整数）存储，便于 SQLite 按整数桶快速分组聚合。
/// </summary>
public class HistorySampleEntity
{
    /// <summary>主键。</summary>
    public long Id { get; set; }

    /// <summary>采样时间：UTC Unix 秒（已按采样周期对齐到整秒边界）。</summary>
    public long SampleTime { get; set; }

    /// <summary>站点编号（模块号 1~6）。</summary>
    public int ModuleNo { get; set; }

    /// <summary>温度（℃）。</summary>
    public double Temperature { get; set; }

    /// <summary>湿度（%RH）。</summary>
    public double Humidity { get; set; }
}
