using MultiTHMonitor.ViewModel.Dialogs;

namespace MultiTHMonitor.ViewModel.Factories;

/// <summary>
/// 通用弹窗视图模型工厂：所有弹窗共用这一个工厂，按「弹窗 VM 类型」创建实例。
/// <para>新增弹窗时<b>无需再新增工厂接口或实现，也无需注册</b>：
/// 直接写好弹窗 VM（构造函数正常注入服务），在页面 VM 里注入本工厂并调用
/// <see cref="Create{TViewModel}"/> 即可。</para>
/// </summary>
public interface IDialogViewModelFactory
{
    /// <summary>
    /// 创建一个弹窗视图模型实例，其构造函数依赖由容器自动解析。
    /// </summary>
    /// <typeparam name="TViewModel">弹窗视图模型类型（须继承 <see cref="DialogViewModelBase"/>）。</typeparam>
    TViewModel Create<TViewModel>() where TViewModel : DialogViewModelBase;

    /// <summary>
    /// 创建弹窗视图模型实例，并显式传入运行时参数（如当前选中项的 ID）。
    /// 显式参数会优先匹配对应类型的构造函数参数，其余依赖仍由容器解析。
    /// </summary>
    /// <typeparam name="TViewModel">弹窗视图模型类型（须继承 <see cref="DialogViewModelBase"/>）。</typeparam>
    /// <param name="parameters">运行时参数，按类型匹配构造函数参数。</param>
    TViewModel Create<TViewModel>(params object[] parameters) where TViewModel : DialogViewModelBase;
}
