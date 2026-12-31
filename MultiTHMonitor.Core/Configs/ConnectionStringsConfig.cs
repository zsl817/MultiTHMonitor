namespace MultiTHMonitor.Core.Configs;

/// <summary>
/// 数据库连接配置（对应 appsettings.json 中的 "ConnectionStrings" 节点）。
/// 由 <see cref="AppConfiguration.ConnectionStrings"/> 统一加载。
/// <para>
/// 说明：SQLite 为嵌入式数据库，标准版不校验账号密码，此处预留 UserId/Password 字段，
/// 便于将来切换到 SQLCipher 等加密方案时直接生效。
/// </para>
/// </summary>
public class ConnectionStringsConfig
{
    /// <summary>数据库文件路径（为空时使用应用目录下的默认文件名）。</summary>
    public string DataSource { get; set; } = string.Empty;

    /// <summary>数据库连接账号（SQLite 标准版预留）。</summary>
    public string UserId { get; set; } = string.Empty;

    /// <summary>数据库连接密码（SQLite 标准版预留）。</summary>
    public string Password { get; set; } = string.Empty;
}
