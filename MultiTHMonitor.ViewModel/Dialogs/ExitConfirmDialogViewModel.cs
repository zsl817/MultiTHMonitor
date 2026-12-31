using CommunityToolkit.Mvvm.Input;
using MultiTHMonitor.ViewModel.Base;

namespace MultiTHMonitor.ViewModel.Dialogs;

/// <summary>
/// 退出确认弹窗视图模型：提供「取消」「切换账号」「退出系统」三个动作。
/// </summary>
public partial class ExitConfirmDialogViewModel : ViewModelBase
{
    /// <summary>请求关闭弹窗（取消退出）。</summary>
    public event EventHandler? CloseRequested;

    /// <summary>请求切换账号（关闭主窗口，回到登录页）。</summary>
    public event EventHandler? ExitToLoginRequested;

    /// <summary>请求退出系统（关闭整个进程）。</summary>
    public event EventHandler? ExitSystemRequested;

    /// <summary>取消/关闭弹窗。</summary>
    [RelayCommand]
    private void CloseExitDialog() => CloseRequested?.Invoke(this, EventArgs.Empty);

    /// <summary>切换账号：回到登录页面。</summary>
    [RelayCommand]
    private void ExitToLogin() => ExitToLoginRequested?.Invoke(this, EventArgs.Empty);

    /// <summary>退出系统：直接关闭整个进程。</summary>
    [RelayCommand]
    private void ExitSystem() => ExitSystemRequested?.Invoke(this, EventArgs.Empty);
}
