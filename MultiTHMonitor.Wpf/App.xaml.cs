using System.Windows;
using Microsoft.Extensions.DependencyInjection;
using MultiTHMonitor.BLL;
using MultiTHMonitor.BLL.Initializers;
using MultiTHMonitor.BLL.Interfaces;
using MultiTHMonitor.Core.Configs;
using MultiTHMonitor.Core.Entities;
using MultiTHMonitor.DAL.Repositories;
using MultiTHMonitor.ViewModel;
using MultiTHMonitor.ViewModel.Main;
using MultiTHMonitor.Wpf.Views;

namespace MultiTHMonitor.Wpf;

/// <summary>
/// 应用入口：登录窗口 → 主窗口；主窗口内可直接切换账号（不关闭窗口），
/// 退出系统后进程结束；主窗口被其他方式关闭时回到登录窗口。
/// </summary>
public partial class App : Application
{
    private ServiceProvider? _serviceProvider;

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        // 读取数据库初始化配置（appsettings.json）
        var dbConfig = AppConfiguration.Database;

        var services = new ServiceCollection();

        // 数据访问层：SQLite + 泛型仓储（是否自动建库由配置控制）
        services.AddDal(ensureCreated: dbConfig.EnsureCreated);

        // 业务层
        services.AddBll();

        // 视图模型层
        services.AddViewModels();

        // 登录视图模型与窗口
        services.AddTransient<LoginViewModel>();
        services.AddTransient<LoginWindow>();

        _serviceProvider = services.BuildServiceProvider();

        // 初始化种子数据（管理员 + 菜单），是否生成由配置控制
        if (dbConfig.SeedData)
        {
            var initializer = _serviceProvider.GetRequiredService<DatabaseInitializer>();
            initializer.InitializeAsync().GetAwaiter().GetResult();
        }

        // 启动历史趋势记录器（单例）：与登录会话解耦，应用运行期间连接成功即按采样周期持续记录
        try
        {
            _serviceProvider.GetRequiredService<IHistoryService>().Start();
        }
        catch
        {
            // 记录器启动失败不影响登录与主流程
        }

        // 启动登录流程
        ShowLoginLoop();
    }

    /// <summary>
    /// 登录 → 主窗口。主窗口内切换账号由窗口自身重建会话（不回到这里）；
    /// 主窗口退出系统时结束进程，被其他方式关闭（如 Alt+F4）时重新显示登录窗口。
    /// </summary>
    private void ShowLoginLoop()
    {
        while (true)
        {
            // 1. 显示登录窗口
            var loginWindow = _serviceProvider!.GetRequiredService<LoginWindow>();
            var result = loginWindow.ShowDialog();

            // 用户关闭/退出系统
            if (result != true || loginWindow.LoginUser is null)
            {
                Shutdown();
                return;
            }

            // 2. 登录成功，创建主窗口并显示
            var user = loginWindow.LoginUser;

            MainWindow? mainWindow = null;
            try
            {
                // 第一个会话由这里创建；窗口内切换账号时复用同一个工厂创建新会话
                var mainVm = CreateSession(user);
                mainWindow = new MainWindow(mainVm, CreateSession);
                mainWindow.ShowDialog();
            }
            catch (Exception ex)
            {
                MessageBox.Show("主窗口启动失败：\n" + ex.Message, "错误", MessageBoxButton.OK, MessageBoxImage.Error);
                ClearCurrentUser();
                continue;
            }

            // 3. 主窗口已关闭（会话由窗口在 OnClosed 中释放）：清空当前登录用户
            ClearCurrentUser();

            if (mainWindow.ExitAction == true)
            {
                Shutdown();
                return;
            }

            // 其他关闭方式（例如 Alt+F4）→ 回到循环顶部，重新显示登录窗口
        }
    }

    /// <summary>
    /// 创建一次登录会话的主视图模型：记录当前登录用户、写入登录日志，并装配新的主视图模型。
    /// 初始登录与主窗口内切换账号共用此方法。
    /// </summary>
    private MainViewModel CreateSession(UserEntity user)
    {
        // 记录当前登录用户：后续写入的日志会自动带上操作人员（用户 ID / 名称）
        _serviceProvider!.GetRequiredService<ICurrentUserService>().SetUser(user);

        // 记录登录日志（异步写入，失败不影响登录流程）
        _ = WriteLoginLogAsync(user);

        // 容器自动装配 MainViewModel 的全部依赖，仅把运行时参数（登录用户）显式传入
        return ActivatorUtilities.CreateInstance<MainViewModel>(_serviceProvider!, user);
    }

    /// <summary>写入「用户登录系统」日志，异常时静默忽略。</summary>
    private async Task WriteLoginLogAsync(UserEntity user)
    {
        try
        {
            await _serviceProvider!.GetRequiredService<ILogService>()
                .InfoAsync($"用户 {user.UserName} 登录系统", "登录");
        }
        catch
        {
            // 日志写入失败不影响登录流程
        }
    }

    /// <summary>清空当前登录用户会话。</summary>
    private void ClearCurrentUser()
    {
        try
        {
            _serviceProvider?.GetRequiredService<ICurrentUserService>().Clear();
        }
        catch
        {
            // 容器已释放时忽略
        }
    }

    protected override void OnExit(ExitEventArgs e)
    {
        // 退出前先让历史记录器停止刷盘（把内存缓冲写入数据库），再释放容器
        try
        {
            _serviceProvider?.GetService<IHistoryService>()?.Dispose();
        }
        catch
        {
            // 忽略释放异常
        }

        _serviceProvider?.Dispose();
        base.OnExit(e);
    }
}
