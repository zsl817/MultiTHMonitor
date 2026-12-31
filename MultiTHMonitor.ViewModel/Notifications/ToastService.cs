using CommunityToolkit.Mvvm.ComponentModel;

namespace MultiTHMonitor.ViewModel.Notifications;

/// <summary>
/// 全局提示服务实现（单例）：统一维护提示的显示状态与自动隐藏。
/// <para>视图层只需在主窗口绑定 <see cref="IsVisible"/> / <see cref="Message"/> /
/// <see cref="MessageColor"/> / <see cref="Icon"/> 即可展示全局提示。</para>
/// </summary>
public partial class ToastService : ObservableObject, IToastService
{
    private CancellationTokenSource? _hideCts;

    /// <summary>是否显示提示。</summary>
    [ObservableProperty]
    private bool _isVisible;

    /// <summary>提示文本。</summary>
    [ObservableProperty]
    private string _message = string.Empty;

    /// <summary>提示主色。</summary>
    [ObservableProperty]
    private string _messageColor = "#4B9BFF";

    /// <summary>提示图标。</summary>
    [ObservableProperty]
    private string _icon = "ℹ";

    /// <summary>显示提示（默认 2.5 秒后自动消失）。</summary>
    public void Show(string message, ToastType type = ToastType.Info, int durationMs = 2500)
    {
        (MessageColor, Icon) = type switch
        {
            ToastType.Success => ("#3AE374", "✓"),
            ToastType.Error => ("#FF6B6B", "✕"),
            ToastType.Warning => ("#FFB020", "⚠"),
            _ => ("#4B9BFF", "ℹ"),
        };

        Message = message;
        IsVisible = true;

        // 新提示替换旧提示：取消上一次的自动隐藏计时
        _hideCts?.Cancel();
        _hideCts = new CancellationTokenSource();
        _ = HideAfterDelayAsync(durationMs, _hideCts.Token);
    }

    /// <summary>显示成功提示。</summary>
    public void Success(string message, int durationMs = 2500) => Show(message, ToastType.Success, durationMs);

    /// <summary>显示失败提示。</summary>
    public void Error(string message, int durationMs = 2500) => Show(message, ToastType.Error, durationMs);

    /// <summary>显示警告提示。</summary>
    public void Warning(string message, int durationMs = 2500) => Show(message, ToastType.Warning, durationMs);

    /// <summary>显示普通信息提示。</summary>
    public void Info(string message, int durationMs = 2500) => Show(message, ToastType.Info, durationMs);

    /// <summary>立即隐藏提示。</summary>
    public void Hide()
    {
        _hideCts?.Cancel();
        IsVisible = false;
    }

    /// <summary>延时自动隐藏。</summary>
    private async Task HideAfterDelayAsync(int durationMs, CancellationToken token)
    {
        try
        {
            await Task.Delay(durationMs, token);
            IsVisible = false;
        }
        catch (TaskCanceledException)
        {
            // 被新提示替换，忽略
        }
    }
}
