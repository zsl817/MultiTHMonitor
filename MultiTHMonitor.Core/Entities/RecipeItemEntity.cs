using MultiTHMonitor.Core.Helpers;

namespace MultiTHMonitor.Core.Entities;

/// <summary>
/// 配方子表实体：记录某个站点（采集模块）在配方中的温度/湿度高低限值以及报警启用状态。
/// </summary>
public class RecipeItemEntity : EntityBase
{
    /// <summary>所属配方 ID。</summary>
    public long RecipeId { get; set; }

    /// <summary>站点（采集模块）编号：1~6。</summary>
    public int ModuleNo { get; set; }

    /// <summary>站点名称，如“1#站点”。</summary>
    public string StationName { get; set; } = string.Empty;

    /// <summary>温度高限（℃）。</summary>
    public double TempHighLimit { get; set; }

    /// <summary>温度低限（℃）。</summary>
    public double TempLowLimit { get; set; }

    /// <summary>湿度高限（%RH）。</summary>
    public double HumiHighLimit { get; set; }

    /// <summary>湿度低限（%RH）。</summary>
    public double HumiLowLimit { get; set; }

    /// <summary>温度报警是否启用。</summary>
    public bool TempAlarmEnabled { get; set; }

    /// <summary>湿度报警是否启用。</summary>
    public bool HumiAlarmEnabled { get; set; }

    /// <summary>所属配方（多对一）。</summary>
    public RecipeEntity? Recipe { get; set; }
}
