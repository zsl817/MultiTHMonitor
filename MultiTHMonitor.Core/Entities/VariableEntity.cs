using MultiTHMonitor.Core.Helpers;

namespace MultiTHMonitor.Core.Entities
{
    public class VariableEntity: EntityBase
    {
        /// <summary>
        /// 变量组名称
        /// </summary>
        public string VariableName { get; set; } = string.Empty;

        /// <summary>
        /// 起始索引
        /// </summary>
        public ushort Start { get; set; }

        /// <summary>
        /// 数据类型
        /// </summary>
        public string DataType { get; set; } = string.Empty;

        /// <summary>
        /// 位偏移或长度
        /// </summary>
        public int OffsetOrLength { get; set; }

        /// <summary>
        /// 所属通信组名称
        /// </summary>
        public string GroupName { get; set; } = string.Empty;

        /// <summary>
        /// 所属通信组ID
        /// </summary>
        public long GroupId { get; set; }

        /// <summary>
        /// 备注说明
        /// </summary>
        public string Remark { get; set; } = string.Empty;

        /// <summary>
        /// 是否上升沿报警
        /// </summary>
        public bool PosAlarm { get; set; }

        /// <summary>
        /// 是否下降沿报警
        /// </summary>
        public bool NegAlarm { get; set; }

        /// <summary>
        /// 线性系数
        /// </summary>
        public  float Scale { get; set; } = 1.0f;

        /// <summary>
        /// 偏移值
        /// </summary>
        public  float Offset { get; set; } = 0.0f;


        /// <summary>所属分组导航属性（多对一）。</summary>
        public GroupEntity? Group { get; set; }
    }
}
