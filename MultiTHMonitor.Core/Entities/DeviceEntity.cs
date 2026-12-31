using MultiTHMonitor.Core.Helpers;

namespace MultiTHMonitor.Core.Entities;

/// <summary>
/// 采集设备实体：代表一台下位机 / 温湿度采集设备。
/// </summary>
public class DeviceEntity : EntityBase
{
    /// <summary>设备编号（业务标识，如 "TH-001"）。</summary>
    public string DeviceNo { get; set; } = string.Empty;

    /// <summary>设备名称。</summary>
    public string Name { get; set; } = string.Empty;

    /// <summary>通信地址（如串口号 / IP:Port）。</summary>
    public string Address { get; set; } = string.Empty;

    /// <summary>是否启用采集。</summary>
    public bool IsEnabled { get; set; } = true;

    /// <summary>是否默认。</summary>
    public bool IsDefault { get; set; } = true;

    /// <summary>备注。</summary>
    public string? Remark { get; set; }

    /// <summary>
    /// 导航属性
    /// </summary>
    public List<GroupEntity> Groups { get; set; } = new();
}
