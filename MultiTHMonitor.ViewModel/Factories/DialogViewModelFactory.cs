using Microsoft.Extensions.DependencyInjection;
using MultiTHMonitor.ViewModel.Dialogs;

namespace MultiTHMonitor.ViewModel.Factories;

/// <summary>
/// <see cref="IDialogViewModelFactory"/> 的实现：基于 <see cref="ActivatorUtilities"/> 按类型激活弹窗 VM。
/// <para>使用 ActivatorUtilities 而非 <c>GetRequiredService</c>，是为了让弹窗 VM
/// 无需在容器中逐个注册——新增弹窗零配置。</para>
/// </summary>
public sealed class DialogViewModelFactory : IDialogViewModelFactory
{
    private readonly IServiceProvider _serviceProvider;

    public DialogViewModelFactory(IServiceProvider serviceProvider)
    {
        _serviceProvider = serviceProvider;
    }

    /// <inheritdoc />
    public TViewModel Create<TViewModel>() where TViewModel : DialogViewModelBase
        => ActivatorUtilities.CreateInstance<TViewModel>(_serviceProvider);

    /// <inheritdoc />
    public TViewModel Create<TViewModel>(params object[] parameters) where TViewModel : DialogViewModelBase
        => ActivatorUtilities.CreateInstance<TViewModel>(_serviceProvider, parameters);
}
