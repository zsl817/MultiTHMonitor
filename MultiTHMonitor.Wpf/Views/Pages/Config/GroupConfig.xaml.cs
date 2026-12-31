using System.Windows.Controls;

namespace MultiTHMonitor.Wpf.Views.Pages.Config
{
    /// <summary>
    /// 分组配置弹窗（从「参数设置」页面的「通信组配置」按钮弹出）。
    /// 界面交互逻辑全部由 <c>GroupConfigViewModel</c> 通过绑定处理。
    /// </summary>
    public partial class GroupConfig : UserControl
    {
        public GroupConfig()
        {
            InitializeComponent();
        }
    }
}
