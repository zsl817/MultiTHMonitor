namespace MultiTHMonitor.ViewModel.Notifications;

/// <summary>
/// 全局提示服务接口：在任意 ViewModel 中调用即可在窗口顶部弹出提示，
/// 无需每个页面自行维护提示属性与自动隐藏逻辑。
/// </summary>
public interface IToastService
{
    /// <summary>是否显示提示。</summary>
    bool IsVisible { get; }

    /// <summary>提示文本。</summary>
    string Message { get; }

    /// <summary>提示主色（成功绿 / 失败红 / 警告橙 / 信息蓝）。</summary>
    string MessageColor { get; }

    /// <summary>提示图标。</summary>
    string Icon { get; }

    /// <summary>显示提示（默认 2.5 秒后自动消失）。</summary>
    void Show(string message, ToastType type = ToastType.Info, int durationMs = 2500);

    /// <summary>显示成功提示。</summary>
    void Success(string message, int durationMs = 2500);

    /// <summary>显示失败提示。</summary>
    void Error(string message, int durationMs = 2500);

    /// <summary>显示警告提示。</summary>
    void Warning(string message, int durationMs = 2500);

    /// <summary>显示普通信息提示。</summary>
    void Info(string message, int durationMs = 2500);

    /// <summary>立即隐藏提示。</summary>
    void Hide();
}
