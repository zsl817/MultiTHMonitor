using System.Windows;
using MultiTHMonitor.Core.Entities;
using MultiTHMonitor.ViewModel.Main;

namespace MultiTHMonitor.Wpf.Views;

/// <summary>
/// 主窗口：上（HeaderBar）中（内容区）下（日志）结构，仅负责界面装配。
/// <para>
/// 切换账号采用「窗口内切换」：不关闭主窗口，也不重新弹出登录窗口，
/// 仅释放旧会话的视图模型并按新登录用户重建一套会话（DataContext 替换），
/// 新会话会按新账号权限重新加载导航菜单与页面数据。
/// </para>
/// </summary>
public partial class MainWindow : Window
{
    /// <summary>按登录用户创建新会话视图模型的工厂（由应用入口提供，负责写入当前用户与登录日志）。</summary>
    private readonly Func<UserEntity, MainViewModel> _sessionFactory;

    /// <summary>当前窗口承载的会话视图模型（切换账号后会被替换为新会话）。</summary>
    private MainViewModel _viewModel;

    /// <summary>窗口关闭后的退出动作：true=退出系统；false / null=窗口被其他方式关闭（回到登录窗口）。</summary>
    public bool? ExitAction { get; private set; }

    public MainWindow(MainViewModel viewModel, Func<UserEntity, MainViewModel> sessionFactory)
    {
        InitializeComponent();
        _sessionFactory = sessionFactory;
        _viewModel = viewModel;
        AttachSession(viewModel);

        // 点击遮罩空白处关闭弹窗 → 转交当前会话视图模型统一关闭，保持状态同步
        RootDialogHost.CloseRequested += (_, _) => _viewModel.CloseDialogCommand.Execute(null);
    }

    /// <summary>绑定一个会话视图模型：设为 DataContext 并订阅其退出 / 切换账号请求。</summary>
    private void AttachSession(MainViewModel vm)
    {
        _viewModel = vm;
        DataContext = vm;
        vm.SwitchUserRequested += OnSwitchUserRequested;
        vm.ExitSystemRequested += OnExitSystemRequested;
    }

    /// <summary>解绑会话视图模型的事件订阅。</summary>
    private void DetachSession(MainViewModel vm)
    {
        vm.SwitchUserRequested -= OnSwitchUserRequested;
        vm.ExitSystemRequested -= OnExitSystemRequested;
    }

    /// <summary>
    /// 切换账号：弹窗内已通过用户名密码校验，这里不关闭主窗口，
    /// 先释放旧会话（停止定时器 / 采集订阅），再按新用户创建新会话替换 DataContext。
    /// </summary>
    private void OnSwitchUserRequested(object? sender, UserEntity user)
    {
        try
        {
            var oldVm = _viewModel;
            DetachSession(oldVm);
            oldVm.Dispose();

            // 新会话：按新用户权限加载菜单与页面（复用应用入口的会话创建逻辑）
            var newVm = _sessionFactory(user);
            AttachSession(newVm);
        }
        catch (Exception ex)
        {
            MessageBox.Show("切换账号失败：\n" + ex.Message, "错误", MessageBoxButton.OK, MessageBoxImage.Error);
            // 新会话创建失败：按「回到登录窗口」处理，避免停留在不可用状态
            ExitAction = false;
            Close();
        }
    }

    /// <summary>退出系统：记录退出动作并关闭主窗口，由应用入口结束进程。</summary>
    private void OnExitSystemRequested(object? sender, EventArgs e)
    {
        ExitAction = true;
        Close();
    }

    /// <summary>窗口关闭时释放当前会话（可能是切换后的新会话），避免定时器与采集订阅残留。</summary>
    protected override void OnClosed(EventArgs e)
    {
        DetachSession(_viewModel);
        _viewModel.Dispose();
        base.OnClosed(e);
    }
}
