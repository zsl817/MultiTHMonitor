using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using MultiTHMonitor.BLL.Interfaces;
using MultiTHMonitor.Communication.Modbus;
using MultiTHMonitor.Core.Entities;
using MultiTHMonitor.ViewModel.Base;
using MultiTHMonitor.ViewModel.Dialogs;
using MultiTHMonitor.ViewModel.Notifications;
using MultiTHMonitor.ViewModel.ViewModels;
using System.Linq;

namespace MultiTHMonitor.ViewModel.Main;

/// <summary>
/// 主窗口视图模型：承载上中下结构的整体状态与页面导航。
/// 保持纯 ViewModel（不依赖 WPF），时间刷新用 BCL 定时器，退出通过事件交由视图层处理。
/// </summary>
public partial class MainViewModel : ViewModelBase, IDisposable
{
    // ===== 顶部信息 =====

    /// <summary>系统标题。</summary>
    public string AppTitle => "多温湿度采集监控系统";

    /// <summary>当前登录用户名。</summary>
    [ObservableProperty]
    private string _currentUser = "Admin";

    /// <summary>当前登录用户实体。</summary>
    public UserEntity? LoginUser { get; }

    /// <summary>当前时间显示文本。</summary>
    [ObservableProperty]
    private string _currentTime = string.Empty;

    /// <summary>通信状态文本。</summary>
    [ObservableProperty]
    private string _communicationStatus = "未连接";

    /// <summary>通信状态指示色（红=异常，绿=正常）。</summary>
    [ObservableProperty]
    private string _communicationColor = "#FF5252";

    // ===== 报警字幕 =====

    /// <summary>报警滚动字幕文本（无报警时显示"无报警信息"）。</summary>
    [ObservableProperty]
    private string _alarmText = "无报警信息";

    /// <summary>是否存在报警（true=红色报警样式，false=绿色正常样式）。</summary>
    [ObservableProperty]
    private bool _hasAlarm;

    // ===== 导航状态 =====

    /// <summary>当前页面标题。</summary>
    [ObservableProperty]
    private string _currentPageTitle = "集中监控";

    /// <summary>当前页面视图模型（内容区绑定对象）。</summary>
    [ObservableProperty]
    private object? _currentPage;

    /// <summary>菜单权限是否已加载完成（加载中不显示「暂无可用菜单」占位）。</summary>
    [ObservableProperty]
    private bool _isMenuLoaded;

    // ===== 子视图模型 =====

    public NavBarViewModel NavBar { get; }

    /// <summary>全局提示服务（主窗口绑定它展示全局提示，任意页面 VM 也可注入使用）。</summary>
    public IToastService Toast { get; }

    private readonly MonitorViewModel _monitorVm;
    private readonly ConfigViewModel _configVm;
    private readonly RecipeViewModel _recipeVm;
    private readonly AlarmViewModel _alarmVm;
    private readonly TrendViewModel _trendVm;
    private readonly UserViewModel _userVm;

    private readonly System.Threading.Timer _clockTimer;
    private readonly IMenuService _menuService;
    private readonly IUserService _userService;
    private readonly IAuthService _authService;
    private readonly IModbusTcpClient _modbusTcp;
    private readonly ILogService _logService;

    // ===== 断线重连 =====
    private readonly System.Threading.Timer _reconnectTimer;
    private readonly object _reconnectLock = new();
    private ConnectionTarget? _reconnectTarget;
    private bool _autoReconnect;
    private bool _reconnectInProgress;

    /// <summary>重连失败次数（用于日志计数；0 表示尚未进入重连 / 已恢复）。</summary>
    private int _reconnectFailCount;

    /// <summary>断线重连间隔（每 5 秒尝试连接一次）。</summary>
    private static readonly TimeSpan ReconnectInterval = TimeSpan.FromSeconds(5);

    /// <summary>UI 线程上下文：后台线程的连接状态事件需要切回 UI 线程更新绑定属性。</summary>
    private readonly SynchronizationContext? _uiContext = SynchronizationContext.Current;

    /// <summary>
    /// 请求切换账号事件（登录校验通过后触发，参数为新登录用户）：
    /// 由视图层在不关闭主窗口的前提下，按新用户重建会话并刷新菜单与页面。
    /// </summary>
    public event EventHandler<UserEntity>? SwitchUserRequested;

    /// <summary>请求退出系统事件（由视图层订阅并关闭整个进程）。</summary>
    public event EventHandler? ExitSystemRequested;

    /// <summary>退出确认弹窗视图模型。</summary>
    public ExitConfirmDialogViewModel ExitDialog { get; }

    /// <summary>
    /// 当前弹窗内容（null 表示无弹窗）。无论是退出确认、通信组配置还是未来任意弹窗，
    /// 都通过 <see cref="ShowDialog"/> 塞进同一个 <c>DialogHost</c>，由宿主统一承载遮罩。
    /// </summary>
    [ObservableProperty]
    private object? _currentDialog;

    /// <summary>是否有弹窗正在显示（供宿主显隐绑定）。</summary>
    [ObservableProperty]
    private bool _isDialogOpen;

    public MainViewModel(IMenuService menuService, IUserService userService, IAuthService authService,
        IToastService toastService,
        NavBarViewModel navBar, MonitorViewModel monitorVm, ConfigViewModel configVm,
        RecipeViewModel recipeVm, AlarmViewModel alarmVm, TrendViewModel trendVm, UserViewModel userVm,
        IModbusTcpClient modbusTcp, ILogService logService,
        UserEntity? loginUser = null)
    {
        _menuService = menuService;
        _userService = userService;
        _authService = authService;
        _modbusTcp = modbusTcp;
        _logService = logService;
        Toast = toastService;
        NavBar = navBar;
        _monitorVm = monitorVm;
        _configVm = configVm;
        _recipeVm = recipeVm;
        _alarmVm = alarmVm;
        _trendVm = trendVm;
        _userVm = userVm;

        // 退出确认弹窗：订阅三个动作，转发到主视图模型。
        ExitDialog = new ExitConfirmDialogViewModel();
        ExitDialog.CloseRequested += (_, _) => CloseDialog();
        ExitDialog.ExitToLoginRequested += (_, _) =>
        {
            // 不关闭主窗口：改为在当前窗口内弹出切换账号登录框
            CloseDialog();
            OpenSwitchUserDialog();
        };
        ExitDialog.ExitSystemRequested += (_, _) =>
        {
            CloseDialog();
            ExitSystemRequested?.Invoke(this, EventArgs.Empty);
        };

        LoginUser = loginUser;
        if (loginUser is not null)
        {
            CurrentUser = string.IsNullOrWhiteSpace(loginUser.DisplayName)
                ? loginUser.UserName
                : loginUser.DisplayName;
        }

        NavBar.Navigated += OnNavigated;

        // 配置页请求打开弹窗 → 统一走 ShowDialog 由窗口层 DialogHost 承载
        _configVm.DialogRequested += (_, dialog) => ShowDialog(dialog);

        // 用户管理页请求打开弹窗（系统日志）→ 同样走统一弹窗宿主
        _userVm.DialogRequested += (_, dialog) => ShowDialog(dialog);

        // 集中监控页报警数量变化 → 更新顶部报警字幕
        _monitorVm.AlarmCountChanged += OnAlarmCountChanged;

        // 通信连接状态变化（连接成功 / 失败 / 断开）→ 更新顶部通信状态指示
        _modbusTcp.ConnectionChanged += OnModbusConnectionChanged;
        ApplyCommunicationState(_modbusTcp.IsConnected);

        // 配置页请求开启 / 停止自动重连（保存配置后开启，取消配置后停止）
        _configVm.AutoReconnectRequested += (_, target) => StartAutoReconnect(target);
        _configVm.AutoReconnectStopped += (_, _) => StopAutoReconnect();

        // 加载配置页（读取唯一设备地址显示在界面上）
        _ = _configVm.LoadAsync();

        // 加载配方管理页（读取配方列表并默认选中第一条）
        _ = _recipeVm.LoadAsync();

        // 断线重连定时器：点击保存配置连接成功后开启，每 5 秒检查一次，掉线则自动重连
        _reconnectTimer = new System.Threading.Timer(
            _ => OnReconnectTick(),
            null,
            ReconnectInterval,
            ReconnectInterval);

        // 默认页面由菜单权限加载完成后决定（按当前登录用户可见的第一个菜单进入）

        // 初始报警状态
        OnAlarmCountChanged(this, _monitorVm.AlarmCount);

        // 启动时钟，每秒刷新顶部时间
        CurrentTime = FormatTime(DateTime.Now);
        _clockTimer = new System.Threading.Timer(
            _ => CurrentTime = FormatTime(DateTime.Now),
            null,
            TimeSpan.FromSeconds(1),
            TimeSpan.FromSeconds(1));

        // 异步加载数据库菜单
        _ = LoadMenusAsync();
    }

    /// <summary>
    /// 按当前登录用户的菜单权限加载导航栏：超级管理员拥有全部菜单，普通用户只显示已授权的菜单；
    /// 加载完成后默认打开第一个有权限的菜单对应页面，无任何权限时显示占位提示。
    /// </summary>
    private async Task LoadMenusAsync()
    {
        IReadOnlyList<MenuEntity> menus;
        try
        {
            menus = LoginUser is null
                ? await _menuService.GetAllAsync()
                : await _userService.GetMenusAsync(LoginUser.Id);
        }
        catch (Exception ex)
        {
            menus = Array.Empty<MenuEntity>();
            _ = _logService.ErrorAsync($"加载菜单权限失败：{ex.Message}", "菜单");
        }

        if (_uiContext is not null && SynchronizationContext.Current != _uiContext)
        {
            _uiContext.Post(_ => ApplyMenus(menus), null);
        }
        else
        {
            ApplyMenus(menus);
        }
    }

    /// <summary>把有权限的菜单填充到导航栏，并默认进入第一个菜单对应的页面。</summary>
    private void ApplyMenus(IReadOnlyList<MenuEntity> menus)
    {
        NavBar.LoadMenus(menus);
        IsMenuLoaded = true;

        if (NavBar.MenuItems.Count > 0)
        {
            OnNavigated(this, NavBar.MenuItems[0].Key);
        }
        else
        {
            _trendVm.IsActive = false;
            CurrentPage = null;
            CurrentPageTitle = "暂无可用菜单";
        }
    }

    private static string FormatTime(DateTime t) => t.ToString("yyyy-MM-dd HH:mm:ss dddd");

    private void OnNavigated(object? sender, string key)
    {
        // 历史趋势页是否前台激活：仅激活时响应报警日志自动刷新，避免后台页重复查询
        _trendVm.IsActive = key == "Trend";

        // 进入配方管理 / 用户管理页时刷新数据（保持当前编辑内容不被打断）
        if (key == "Recipe")
        {
            _ = _recipeVm.RefreshListAsync();
        }
        else if (key == "User")
        {
            _ = _userVm.RefreshAsync();
        }
        else if (key == "Trend")
        {
            // 进入历史趋势页：按当前时间档位重新查询（重新对齐到当前时间）
            _ = _trendVm.RefreshAsync();
        }

        CurrentPage = key switch
        {
            "Monitor" => _monitorVm,
            "Config" => _configVm,
            "Recipe" => _recipeVm,
            "Alarm" => _alarmVm,
            "Trend" => _trendVm,
            "User" => _userVm,
            _ => _monitorVm,
        };

        CurrentPageTitle = key switch
        {
            "Monitor" => "集中监控",
            "Config" => "参数设置",
            "Recipe" => "配方管理",
            "Alarm" => "报警查询",
            "Trend" => "历史趋势",
            "User" => "用户管理",
            _ => "集中监控",
        };
    }

    /// <summary>退出命令：弹出退出确认弹窗，由用户选择「切换账号」或「退出系统」。</summary>
    [RelayCommand]
    private void Exit() => ShowDialog(ExitDialog);

    /// <summary>
    /// 打开「切换账号」登录弹窗：在主窗口内以浮层方式校验新账号，不关闭主窗口；
    /// 校验通过后关闭弹窗并抛出 <see cref="SwitchUserRequested"/>，由窗口层重建会话。
    /// </summary>
    private void OpenSwitchUserDialog()
    {
        var current = string.IsNullOrWhiteSpace(CurrentUser) ? "未登录" : CurrentUser;
        var currentAccount = LoginUser is null ? current : $"{current}（{LoginUser.UserName}）";

        var dialog = new SwitchUserDialogViewModel(_authService, currentAccount);
        dialog.SwitchUserRequested += (_, user) =>
        {
            CloseDialog();
            SwitchUserRequested?.Invoke(this, user);
        };
        ShowDialog(dialog);
    }

    /// <summary>
    /// 显示弹窗：把要弹出的组件塞进公用弹窗宿主。
    /// 任何页面只需调用 <see cref="ShowDialog"/> 即可弹出带遮罩的组件，无需关心遮罩细节。
    /// 若内容继承自 <see cref="DialogViewModelBase"/>，则自动挂接其关闭请求。
    /// </summary>
    public void ShowDialog(object? content)
    {
        CurrentDialog = content;
        IsDialogOpen = content is not null;

        // 若弹窗内容继承 DialogViewModelBase，则其「关闭」请求统一由这里处理。
        if (content is DialogViewModelBase dialogVm)
        {
            dialogVm.CloseRequested -= OnDialogCloseRequested;
            dialogVm.CloseRequested += OnDialogCloseRequested;
        }
    }

    /// <summary>弹窗内容请求关闭时回调。</summary>
    private void OnDialogCloseRequested(object? sender, EventArgs e) => CloseDialog();

    /// <summary>关闭当前弹窗。</summary>
    [RelayCommand]
    private void CloseDialog()
    {
        CurrentDialog = null;
        IsDialogOpen = false;
    }

    /// <summary>集中监控页报警数量变化时更新顶部滚动字幕。</summary>
    private void OnAlarmCountChanged(object? sender, int alarmCount)
    {
        if (alarmCount <= 0)
        {
            UpdateAlarm(null);
            return;
        }

        var stations = _monitorVm.Stations.Where(s => s.IsAlarm).ToList();
        var names = string.Join("、", stations.Select(s => s.StationName));
        UpdateAlarm($"报警信息：共 {alarmCount} 个站点发生报警（{names}），请及时处理！");
    }

    /// <summary>开启自动重连：记录目标地址，定时器每 5 秒检查一次，掉线则重连。</summary>
    private void StartAutoReconnect(ConnectionTarget target)
    {
        lock (_reconnectLock)
        {
            _reconnectTarget = target;
            _autoReconnect = true;
            _reconnectFailCount = 0;
        }
    }

    /// <summary>停止自动重连（取消配置时调用）。</summary>
    private void StopAutoReconnect()
    {
        lock (_reconnectLock)
        {
            _autoReconnect = false;
            _reconnectTarget = null;
            _reconnectFailCount = 0;
        }
    }

    /// <summary>
    /// 定时器回调（后台线程）：开启自动重连且当前未连接时，尝试连接目标地址。
    /// 检测到掉线 → 顶部显示黄色「重连中」，每 5 秒重连一次并记录日志，恢复后写「重连成功」日志并变绿。
    /// </summary>
    private void OnReconnectTick()
    {
        ConnectionTarget? target;
        int attempt;
        bool firstDetect;
        lock (_reconnectLock)
        {
            if (!_autoReconnect || _reconnectTarget is null || _reconnectInProgress)
            {
                return;
            }

            if (_modbusTcp.IsConnected)
            {
                return;
            }

            _reconnectInProgress = true;
            target = _reconnectTarget;
            firstDetect = _reconnectFailCount == 0;
            attempt = _reconnectFailCount + 1;
        }

        // 已开启自动重连但检测到连接断开：顶部状态显示黄色「重连中」
        if (_uiContext is not null)
        {
            _uiContext.Post(_ => ApplyCommunicationState(false), null);
        }
        else
        {
            ApplyCommunicationState(false);
        }

        // 首次检测到掉线：记录断开日志
        if (firstDetect)
        {
            _ = _logService.WarningAsync(
                $"检测到 ModbusTCP 连接断开：{target.Ip}:{target.Port}，开始每 5 秒自动重连", "通信");
        }

        Task.Run(async () =>
        {
            try
            {
                var recovered = false;
                if (!_modbusTcp.IsConnected)
                {
                    recovered = _modbusTcp.Connect(target.Ip, target.Port);
                }

                // 重连过程中用户恰好点了取消配置：把刚建立的连接断开，不写重连日志
                bool cancelled;
                lock (_reconnectLock)
                {
                    cancelled = !_autoReconnect;
                }

                if (cancelled)
                {
                    _modbusTcp.Disconnect();
                    lock (_reconnectLock)
                    {
                        _reconnectFailCount = 0;
                    }
                }
                else if (recovered)
                {
                    lock (_reconnectLock)
                    {
                        _reconnectFailCount = 0;
                    }

                    await _logService.InfoAsync(
                        $"ModbusTCP 重连成功：{target.Ip}:{target.Port}", "通信");
                }
                else
                {
                    lock (_reconnectLock)
                    {
                        _reconnectFailCount = attempt;
                    }

                    await _logService.WarningAsync(
                        $"ModbusTCP 重连失败（第 {attempt} 次）：{target.Ip}:{target.Port}，5 秒后继续重试", "通信");
                }
            }
            catch (Exception ex)
            {
                lock (_reconnectLock)
                {
                    _reconnectFailCount = attempt;
                }

                await _logService.WarningAsync(
                    $"ModbusTCP 重连异常（第 {attempt} 次）：{target.Ip}:{target.Port}（{ex.Message}），5 秒后继续重试", "通信");
            }
            finally
            {
                lock (_reconnectLock)
                {
                    _reconnectInProgress = false;
                }
            }
        });
    }

    /// <summary>
    /// ModbusTCP 连接状态变化回调（可能在后台线程触发）：切回 UI 线程更新顶部通信状态指示。
    /// </summary>
    private void OnModbusConnectionChanged(object? sender, bool connected)
    {
        if (_uiContext is null)
        {
            ApplyCommunicationState(connected);
            return;
        }

        _uiContext.Post(_ => ApplyCommunicationState(connected), null);
    }

    /// <summary>
    /// 应用通信状态到顶部指示：
    /// 已连接 → 绿色「已连接 ip:port」；自动重连开启且未连接 → 黄色「重连中」；其余 → 红色「未连接」。
    /// </summary>
    private void ApplyCommunicationState(bool connected)
    {
        if (connected)
        {
            var ip = _modbusTcp.ConnectedIp;
            var port = _modbusTcp.ConnectedPort;
            CommunicationStatus = string.IsNullOrWhiteSpace(ip)
                ? "已连接"
                : $"已连接 {ip}:{port}";
            CommunicationColor = "#3AE374";
        }
        else
        {
            bool reconnecting;
            lock (_reconnectLock)
            {
                reconnecting = _autoReconnect;
            }

            if (reconnecting)
            {
                CommunicationStatus = "重连中";
                CommunicationColor = "#FFB020";
            }
            else
            {
                CommunicationStatus = "未连接";
                CommunicationColor = "#FF5252";
            }
        }
    }

    /// <summary>
    /// 更新报警字幕。传入 null 或空串表示无报警。
    /// 有报警时可传多条信息，用换行或空格分隔，滚动字幕会循环展示。
    /// </summary>
    public void UpdateAlarm(string? alarmText)
    {
        if (string.IsNullOrWhiteSpace(alarmText))
        {
            AlarmText = "无报警信息";
            HasAlarm = false;
        }
        else
        {
            AlarmText = alarmText;
            HasAlarm = true;
        }
    }

    /// <summary>
    /// 释放主视图模型：停止时钟 / 重连定时器，并取消集中监控页的事件订阅。
    /// 退出系统关闭主窗口或切换账号替换会话时调用（重复调用安全）。
    /// </summary>
    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;

        _clockTimer.Dispose();
        _reconnectTimer.Dispose();
        _modbusTcp.ConnectionChanged -= OnModbusConnectionChanged;
        _monitorVm.AlarmCountChanged -= OnAlarmCountChanged;
        NavBar.Navigated -= OnNavigated;
        _monitorVm.Dispose();
        _configVm.Dispose();
        _alarmVm.Dispose();
        _trendVm.Dispose();
        _userVm.Dispose();
    }

    /// <summary>是否已释放（避免窗口关闭与切换账号路径重复释放）。</summary>
    private bool _disposed;
}
