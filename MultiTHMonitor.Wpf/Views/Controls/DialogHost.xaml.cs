using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;

namespace MultiTHMonitor.Wpf.Views.Controls;

/// <summary>
/// 通用弹窗宿主控件：提供统一的「半透明遮罩 + 居中承载任意内容」能力。
/// <para>任何需要弹出遮罩层的场景，只需把要弹出的组件塞进 <see cref="DialogContent"/> 即可，
/// 尺寸、边框、关闭按钮等均由内容自身决定，宿主完全不感知内容类型。</para>
/// </summary>
public partial class DialogHost : UserControl
{
    public DialogHost()
    {
        InitializeComponent();
    }

    /// <summary>要弹出的内容（UserControl 或 ViewModel，由 DataTemplate 自动渲染）。</summary>
    public static readonly DependencyProperty DialogContentProperty =
        DependencyProperty.Register(
            nameof(DialogContent),
            typeof(object),
            typeof(DialogHost),
            new PropertyMetadata(null));

    /// <summary>获取或设置弹窗内容。</summary>
    public object? DialogContent
    {
        get => GetValue(DialogContentProperty);
        set => SetValue(DialogContentProperty, value);
    }

    /// <summary>是否允许点击遮罩空白处关闭弹窗（默认 false：点空白不关闭，只能由弹窗内部按钮关闭）。</summary>
    public static readonly DependencyProperty IsMaskCloseEnabledProperty =
        DependencyProperty.Register(
            nameof(IsMaskCloseEnabled),
            typeof(bool),
            typeof(DialogHost),
            new PropertyMetadata(false));

    /// <summary>获取或设置是否允许点击遮罩空白处关闭弹窗。</summary>
    public bool IsMaskCloseEnabled
    {
        get => (bool)GetValue(IsMaskCloseEnabledProperty);
        set => SetValue(IsMaskCloseEnabledProperty, value);
    }

    /// <summary>请求关闭弹窗（点击遮罩空白处时触发，由外部决定如何关闭，保持状态同步）。</summary>
    public event EventHandler? CloseRequested;

    /// <summary>点击遮罩空白处关闭弹窗（仅在 IsMaskCloseEnabled 开启时生效）。</summary>
    private void Mask_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (!IsMaskCloseEnabled)
        {
            return;
        }

        // 只响应遮罩本身的点击，不拦截内容区域的点击（内容区域在其上层）。
        // 通过事件把「关闭」交由外部处理，避免本地直接改 DialogContent 导致与宿主状态不同步。
        CloseRequested?.Invoke(this, EventArgs.Empty);
    }
}
