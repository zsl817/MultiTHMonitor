using MultiTHMonitor.Core.Enums;
using MultiTHMonitor.Core.Helpers;

namespace MultiTHMonitor.Core.Entities
{
    /// <summary>
    /// 系统日志实体：记录系统运行过程中的正常 / 警告 / 错误 / 异常信息。
    /// </summary>
    public class LogEntity : EntityBase
    {
        /// <summary>
        /// 日志等级（正常 / 警告 / 错误 / 异常）
        /// </summary>
        public LogLevel Level { get; set; } = LogLevel.Normal;

        /// <summary>
        /// 日志内容
        /// </summary>
        public string Message { get; set; } = string.Empty;

        /// <summary>
        /// 日志来源（模块名，如「登录」「参数设置」「变量配置」）
        /// </summary>
        public string Source { get; set; } = string.Empty;

        /// <summary>
        /// 操作人员 ID（当前登录用户主键；系统自动产生、无登录用户时为空）
        /// </summary>
        public long? OperatorId { get; set; }

        /// <summary>
        /// 操作人员名称（当前登录用户的显示名 / 用户名；系统自动产生时显示「系统」）
        /// </summary>
        public string OperatorName { get; set; } = string.Empty;

        /// <summary>
        /// 记录时间
        /// </summary>
        public DateTime CreatedAt { get; set; } = DateTime.Now;
    }
}
