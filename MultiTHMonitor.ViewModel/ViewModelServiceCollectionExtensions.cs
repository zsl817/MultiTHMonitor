using Microsoft.Extensions.DependencyInjection;
using MultiTHMonitor.ViewModel.Factories;
using MultiTHMonitor.ViewModel.Main;
using MultiTHMonitor.ViewModel.Notifications;
using MultiTHMonitor.ViewModel.ViewModels;

namespace MultiTHMonitor.ViewModel;

/// <summary>
/// ViewModel 层依赖注入注册扩展。
/// <para>所有 ViewModel 统一在此注册，依赖关系由图（构造函数注入）自动装配：
/// 主视图模型只依赖「页面 VM」，不关心各页面 VM 内部依赖了哪些服务。</para>
/// </summary>
public static class ViewModelServiceCollectionExtensions
{
    public static IServiceCollection AddViewModels(this IServiceCollection services)
    {
        // 全局提示服务（单例，供任意 ViewModel 注入使用）
        services.AddSingleton<IToastService, ToastService>();

        // 页面视图模型：每次登录会话创建一套（Transient，由 MainViewModel 持有至窗口关闭）
        services.AddTransient<NavBarViewModel>();
        services.AddTransient<MonitorViewModel>();
        services.AddTransient<ConfigViewModel>();
        services.AddTransient<RecipeViewModel>();
        services.AddTransient<AlarmViewModel>();
        services.AddTransient<TrendViewModel>();
        services.AddTransient<UserViewModel>();

        // 通用弹窗工厂：所有弹窗共用，弹窗 VM 无需逐个注册（由 ActivatorUtilities 按类型激活）
        services.AddSingleton<IDialogViewModelFactory, DialogViewModelFactory>();

        // MainViewModel 需要携带登录用户（运行时参数），在 App 中用 ActivatorUtilities 创建，此处不注册。
        return services;
    }
}
