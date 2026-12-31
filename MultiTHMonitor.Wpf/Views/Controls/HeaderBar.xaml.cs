using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Threading;

namespace MultiTHMonitor.Wpf.Views.Controls;

/// <summary>
/// 顶部公共控件：整合标题栏、导航菜单与信息条，可复用。
/// 通过 DataContext 绑定主视图模型（需暴露 NavBar 与顶部信息属性）。
/// </summary>
public partial class HeaderBar : UserControl
{
    /// <summary>当前已订阅 PropertyChanged 的主视图模型（切换账号替换 DataContext 时同步换绑）。</summary>
    private ViewModel.Main.MainViewModel? _subscribedVm;

    public HeaderBar()
    {
        InitializeComponent();
        Loaded += OnLoaded;
        Unloaded += OnUnloaded;
        DataContextChanged += OnDataContextChanged;
    }

    private void OnLoaded(object sender, RoutedEventArgs e) => AttachViewModel();

    private void OnUnloaded(object sender, RoutedEventArgs e) => DetachViewModel();

    /// <summary>DataContext 被替换（例如切换账号后新会话接管）时重新绑定并重启滚动字幕。</summary>
    private void OnDataContextChanged(object sender, DependencyPropertyChangedEventArgs e)
    {
        if (!IsLoaded) return;
        DetachViewModel();
        AttachViewModel();
    }

    /// <summary>订阅当前 DataContext 的报警文本变化并启动滚动动画。</summary>
    private void AttachViewModel()
    {
        _subscribedVm = DataContext as ViewModel.Main.MainViewModel;
        if (_subscribedVm is not null)
        {
            _subscribedVm.PropertyChanged += OnVmPropertyChanged;
        }

        StartMarquee();
    }

    /// <summary>取消对旧会话视图模型的订阅。</summary>
    private void DetachViewModel()
    {
        if (_subscribedVm is not null)
        {
            _subscribedVm.PropertyChanged -= OnVmPropertyChanged;
            _subscribedVm = null;
        }
    }

    private void OnVmPropertyChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(ViewModel.Main.MainViewModel.AlarmText))
            StartMarquee();
    }

    /// <summary>启动/重置报警字幕滚动：无论有无报警、文本长短，始终从右到左循环滚动。</summary>
    private void StartMarquee()
    {
        if (AlarmMarquee == null) return;

        // 先清除旧动画和变换，确保每次都是干净状态
        AlarmMarquee.BeginAnimation(TranslateTransform.XProperty, null);
        AlarmMarquee.RenderTransform = null;

        string text = AlarmMarquee.Text ?? string.Empty;
        var typeface = new Typeface(AlarmMarquee.FontFamily, AlarmMarquee.FontStyle,
                                    AlarmMarquee.FontWeight, AlarmMarquee.FontStretch);
        double textWidth = MeasureTextWidth(text, typeface, AlarmMarquee.FontSize);

        // 字幕条实际可用宽度（去掉 Border 内边距），拿不到时回退到 256
        double viewportWidth = 256;
        if (AlarmMarquee.Parent is Canvas canvas && canvas.ActualWidth > 0)
            viewportWidth = canvas.ActualWidth;

        // 文本较短时在末尾补空白，保证与字幕条等宽，使滚动更自然、始终循环
        double rollWidth = Math.Max(textWidth, viewportWidth) + 40;

        var translate = new TranslateTransform();
        AlarmMarquee.RenderTransform = translate;

        // 从右到左循环滚动
        var anim = new DoubleAnimation
        {
            From = viewportWidth,
            To = -rollWidth,
            Duration = TimeSpan.FromSeconds(Math.Max(6, rollWidth / 40)),
            RepeatBehavior = RepeatBehavior.Forever
        };
        translate.BeginAnimation(TranslateTransform.XProperty, anim);
    }

    /// <summary>用 FormattedText 精确测量文本像素宽度（避免依赖布局时序）。</summary>
    private static double MeasureTextWidth(string text, Typeface typeface, double fontSize)
    {
        if (string.IsNullOrEmpty(text)) return 0;
        var formatted = new FormattedText(text, System.Globalization.CultureInfo.CurrentUICulture,
            FlowDirection.LeftToRight, typeface, fontSize, Brushes.White, 1.0);
        return formatted.WidthIncludingTrailingWhitespace;
    }
}
