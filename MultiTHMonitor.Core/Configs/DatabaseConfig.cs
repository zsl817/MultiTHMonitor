namespace MultiTHMonitor.Core.Configs;

/// <summary>
/// 数据库初始化配置（对应 appsettings.json 中的 "Database" 节点）。
/// 由 <see cref="AppConfiguration.Database"/> 统一加载。
/// </summary>
public class DatabaseConfig
{
    /// <summary>是否在启动时生成初始化数据库（建库 + 建表）。</summary>
    public bool EnsureCreated { get; set; } = true;

    /// <summary>是否生成种子数据（默认管理员 + 菜单）。</summary>
    public bool SeedData { get; set; } = true;
}
