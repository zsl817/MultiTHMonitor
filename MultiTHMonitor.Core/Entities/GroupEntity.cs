using MultiTHMonitor.Core.Helpers;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace MultiTHMonitor.Core.Entities
{
    public class GroupEntity: EntityBase
    {
        /// <summary>
        /// 通信组名称
        /// </summary>
        public string GroupName { get; set; } = string.Empty;

        /// <summary>
        /// 设备ID
        /// </summary>
        public long DeviceId { get; set; }

        /// <summary>
        /// 设备名称
        /// </summary>
        public string DeviceName { get; set; } = string.Empty;

        /// <summary>
        /// 起始地址
        /// </summary>
        public ushort Start { get; set; }

        /// <summary>
        /// 长度
        /// </summary>
        public ushort Length { get; set; }

        /// <summary>
        /// 存储区名称
        /// </summary>
        public string StoreArea { get; set; } = string.Empty;

        /// <summary>
        /// 备注
        /// </summary>
        public string Remark { get; set; } = string.Empty;


        /// <summary>所属设备导航属性（多对一）。</summary>
        public DeviceEntity? Device { get; set; }

        /// <summary>该分组下的多个变量（1 对多）。</summary>
        public List<VariableEntity> Variables { get; set; } = new();
    }
}
