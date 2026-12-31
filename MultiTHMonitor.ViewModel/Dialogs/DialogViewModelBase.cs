using CommunityToolkit.Mvvm.Input;

namespace MultiTHMonitor.ViewModel.Dialogs;

/// <summary>
/// 弹窗视图模型基类：任何作为「公用弹窗宿主」内容的 VM 继承它，
/// 即可获得统一的「请求关闭弹窗」能力，无需关心宿主如何关闭。
/// <para>主视图模型在 <c>ShowDialog</c> 时自动订阅 <see cref="CloseRequested"/>，
/// 弹窗内部调用 <see cref="CloseCommand"/> 即可关闭整个弹窗。</para>
/// </summary>
public abstract partial class DialogViewModelBase : Base.ViewModelBase
{
    /// <summary>请求关闭当前弹窗。</summary>
    public event EventHandler? CloseRequested;

    /// <summary>关闭弹窗命令（弹窗内的「取消 / ✕」按钮绑定到它）。</summary>
    [RelayCommand]
    private void Close() => CloseRequested?.Invoke(this, EventArgs.Empty);
}
