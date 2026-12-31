namespace MultiTHMonitor.Core.Constants;

/// <summary>
/// 应用常量：数据库路径等全局约定。
/// </summary>
public static class AppConst
{
    /// <summary>SQLite 数据库文件名。</summary>
    public const string DatabaseFileName = "multithmonitor.db";

    /// <summary>
    /// 默认数据库文件完整路径（位于应用目录下）。
    /// </summary>
    public static string DefaultDatabasePath =>
        Path.Combine(AppContext.BaseDirectory, DatabaseFileName);
}
