using System.Windows.Controls;

namespace MultiTHMonitor.Wpf.Views.Pages.Config
{
    /// <summary>
    /// 变量配置弹窗（从「参数设置」页面的「变量配置」按钮弹出）。
    /// 界面交互逻辑全部由 <c>VariableConfigViewModel</c> 通过绑定处理。
    /// </summary>
    public partial class VariableConfig : UserControl
    {
        public VariableConfig()
        {
            InitializeComponent();
        }
    }
}
