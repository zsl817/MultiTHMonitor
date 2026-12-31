namespace MultiTHMonitor.Core.Enums;

/// <summary>
/// 系统日志等级：正常、警告、错误、异常。
/// </summary>
public enum LogLevel
{
    /// <summary>正常：常规操作 / 业务成功记录。</summary>
    Normal = 0,

    /// <summary>警告：校验不通过、接近阈值等需关注但未出错的情况。</summary>
    Warning = 1,

    /// <summary>错误：业务执行失败、可预期的错误。</summary>
    Error = 2,

    /// <summary>异常：未预期的系统级异常。</summary>
    Exception = 3,
}
