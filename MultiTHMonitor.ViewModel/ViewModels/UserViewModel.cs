using System.Collections.ObjectModel;
using System.ComponentModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using MultiTHMonitor.BLL.Interfaces;
using MultiTHMonitor.Core.Entities;
using MultiTHMonitor.Core.Enums;
using MultiTHMonitor.ViewModel.Base;
using MultiTHMonitor.ViewModel.Dialogs;
using MultiTHMonitor.ViewModel.Factories;
using MultiTHMonitor.ViewModel.Notifications;

namespace MultiTHMonitor.ViewModel.ViewModels;

/// <summary>
/// 用户管理页面视图模型：
/// <para>· 左侧用户列表：关键字搜索、新增 / 编辑 / 启用禁用 / 删除（仅超级管理员可操作）；</para>
/// <para>· 右侧详情与菜单权限：展示所选账号信息，勾选该账号可见的菜单，保存后重新登录生效；</para>
/// <para>· 顶部「日志查看」入口：打开系统日志弹窗（复用 <see cref="LogDialogViewModel"/>）。</para>
/// </summary>
public partial class UserViewModel : ViewModelBase, IDisposable
{
    /// <summary>写入系统日志时的来源标识。</summary>
    private const string LogSource = "用户管理";

    private readonly IUserService _userService;
    private readonly IMenuService _menuService;
    private readonly ICurrentUserService _currentUser;
    private readonly IToastService _toast;
    private readonly ILogService _logService;
    private readonly IDialogViewModelFactory _dialogFactory;

    /// <summary>创建 VM 时的 UI 同步上下文（后台线程回调时切回 UI 线程）。</summary>
    private readonly SynchronizationContext? _syncContext;

    /// <summary>当前数据库中的全部菜单（刷新时更新）。</summary>
    private IReadOnlyList<MenuEntity> _menus = Array.Empty<MenuEntity>();

    /// <summary>全量用户行缓存（搜索 / 统计基于它）。</summary>
    private List<UserRowViewModel> _allUsers = new();

    /// <summary>所选用户当前已保存的菜单主键集合（用于判断权限是否有未保存修改）。</summary>
    private HashSet<long> _savedGrantedIds = new();

    /// <summary>权限加载版本号：切换选中用户时丢弃过期的异步结果。</summary>
    private int _permissionLoadVersion;

    /// <summary>等待确认删除的目标用户。</summary>
    private UserRowViewModel? _pendingDelete;

    // ===== 页面基本信息 =====

    /// <summary>页面标题。</summary>
    public string Title => "用户管理";

    /// <summary>当前登录账号是否为超级管理员（仅超级管理员可管理用户与权限）。</summary>
    public bool CanManage => _currentUser.User?.UserType == UserType.SuperAdmin;

    /// <summary>只读提示（非超级管理员可见）。</summary>
    public string ReadOnlyHint => "当前账号仅可查看用户列表与菜单权限；新增、编辑、删除用户及调整权限需超级管理员操作";

    /// <summary>请求打开弹窗事件（由主视图模型统一承载到公用弹窗宿主）。</summary>
    public event EventHandler<object?>? DialogRequested;

    // ===== 列表与选择 =====

    /// <summary>当前显示的用户列表（已应用搜索过滤）。</summary>
    public ObservableCollection<UserRowViewModel> Users { get; } = new();

    /// <summary>当前选中的用户。</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasSelection))]
    [NotifyPropertyChangedFor(nameof(IsPermissionEditable))]
    private UserRowViewModel? _selectedUser;

    /// <summary>搜索关键字（匹配用户名 / 显示名称）。</summary>
    [ObservableProperty]
    private string _searchText = string.Empty;

    /// <summary>是否正在加载数据。</summary>
    [ObservableProperty]
    private bool _isLoading;

    // ===== 统计 =====

    /// <summary>用户总数。</summary>
    [ObservableProperty]
    private int _totalCount;

    /// <summary>启用中的用户数。</summary>
    [ObservableProperty]
    private int _enabledCount;

    /// <summary>超级管理员数量。</summary>
    [ObservableProperty]
    private int _adminCount;

    /// <summary>普通用户数量。</summary>
    [ObservableProperty]
    private int _normalCount;

    // ===== 空态 =====

    /// <summary>当前列表是否为空。</summary>
    [ObservableProperty]
    private bool _isEmpty;

    /// <summary>空列表提示文本。</summary>
    [ObservableProperty]
    private string _emptyText = "暂无用户，点击「新增用户」创建账号";

    // ===== 右侧面板状态 =====

    /// <summary>是否选中了用户。</summary>
    public bool HasSelection => SelectedUser is not null;

    /// <summary>是否可编辑所选用户的菜单权限（非超级管理员账号、且当前登录者为超级管理员）。</summary>
    public bool IsPermissionEditable => CanManage && SelectedUser is not null && !SelectedUser.IsSuperAdmin;

    /// <summary>是否可删除所选用户：超级管理员账号与当前登录账号均不可删除。</summary>
    public bool CanDeleteSelected => CanManage && SelectedUser is not null
                                     && !SelectedUser.IsSuperAdmin && !SelectedUser.IsSelf;

    /// <summary>菜单权限是否有未保存修改。</summary>
    [ObservableProperty]
    private bool _isPermissionDirty;

    /// <summary>所选用户的可勾选菜单权限项。</summary>
    public ObservableCollection<MenuPermissionItem> MenuPermissions { get; } = new();

    // ===== 删除确认遮罩 =====

    /// <summary>是否显示删除确认遮罩。</summary>
    [ObservableProperty]
    private bool _isConfirmVisible;

    /// <summary>确认遮罩标题。</summary>
    [ObservableProperty]
    private string _confirmTitle = "删除用户";

    /// <summary>确认遮罩正文。</summary>
    [ObservableProperty]
    private string _confirmMessage = string.Empty;

    /// <summary>确认遮罩按钮文本。</summary>
    [ObservableProperty]
    private string _confirmButtonText = "确定删除";

    public UserViewModel(
        IUserService userService,
        IMenuService menuService,
        ICurrentUserService currentUser,
        IToastService toastService,
        ILogService logService,
        IDialogViewModelFactory dialogFactory)
    {
        _userService = userService;
        _menuService = menuService;
        _currentUser = currentUser;
        _toast = toastService;
        _logService = logService;
        _dialogFactory = dialogFactory;
        _syncContext = SynchronizationContext.Current;
    }

    partial void OnSearchTextChanged(string value) => RebuildUserList(SelectedUser?.Id);

    partial void OnSelectedUserChanged(UserRowViewModel? value)
    {
        OnPropertyChanged(nameof(CanDeleteSelected));
        // 切换选中用户：重新加载该用户的菜单权限（异步结果用版本号防乱序）
        _ = LoadPermissionsAsync(value);
    }

    // ===== 命令 =====

    /// <summary>刷新用户列表与菜单列表（导航进入页面 / 点击刷新按钮时调用）。</summary>
    [RelayCommand]
    private void Refresh() => _ = RefreshAsync();

    /// <summary>打开系统日志弹窗。</summary>
    [RelayCommand]
    private void OpenLog()
    {
        DialogRequested?.Invoke(this, _dialogFactory.Create<LogDialogViewModel>());
    }

    /// <summary>新增用户：打开编辑弹窗（默认普通用户、启用状态）。</summary>
    [RelayCommand]
    private void AddUser()
    {
        if (!EnsureCanManage()) return;

        // 新增草稿：用户名 / 显示名称 / 密码留空，默认普通用户 + 启用
        OpenEditDialog(new UserEditModel
        {
            Id = null,
            UserName = string.Empty,
            DisplayName = string.Empty,
            UserType = UserType.Normal,
            IsEnabled = true,
        });
    }

    /// <summary>编辑用户：打开编辑弹窗并回填当前信息（密码留空表示不修改）。</summary>
    [RelayCommand]
    private void EditUser(UserRowViewModel? user)
    {
        if (!EnsureCanManage()) return;

        user ??= SelectedUser;
        if (user is null)
        {
            _toast.Warning("请先选择要编辑的用户");
            return;
        }

        OpenEditDialog(new UserEditModel
        {
            Id = user.Id,
            UserName = user.UserName,
            DisplayName = user.DisplayName,
            UserType = user.UserType,
            IsEnabled = user.IsEnabled,
            Remark = user.Remark ?? string.Empty,
        });
    }

    /// <summary>重置密码：打开重置密码弹窗（输入新密码并二次确认，支持一键填入默认密码）。</summary>
    [RelayCommand]
    private void ResetPassword(UserRowViewModel? user)
    {
        if (!EnsureCanManage()) return;

        user ??= SelectedUser;
        if (user is null)
        {
            _toast.Warning("请先选择要重置密码的用户");
            return;
        }

        var dialog = new ResetPasswordDialogViewModel(
            user.Id, user.UserName, user.DisplayNameOrUserName, ResetUserPasswordAsync);
        DialogRequested?.Invoke(this, dialog);
    }

    /// <summary>重置密码弹窗提交回调：调用业务层重置密码并写入操作日志；返回 null 成功，否则返回失败原因。</summary>
    private async Task<string?> ResetUserPasswordAsync(ResetPasswordModel model)
    {
        try
        {
            await _userService.ResetPasswordAsync(model.UserId, model.Password);
            await _logService.InfoAsync($"重置用户「{model.UserName}」登录密码", LogSource);
            _toast.Success($"用户「{model.UserName}」密码已重置");
            return null;
        }
        catch (Exception ex)
        {
            return ex.Message;
        }
    }

    /// <summary>启用 / 禁用用户（不能操作当前登录账号，且至少保留一个启用中的超级管理员）。</summary>
    [RelayCommand]
    private async Task ToggleEnableAsync(UserRowViewModel? user)
    {
        if (!EnsureCanManage()) return;

        user ??= SelectedUser;
        if (user is null)
        {
            _toast.Warning("请先选择用户");
            return;
        }

        if (user.IsSelf)
        {
            _toast.Warning("不能禁用当前登录的账号");
            return;
        }

        var enable = !user.IsEnabled;
        if (!enable && user.IsSuperAdmin && !HasOtherEnabledSuperAdmin(user.Id))
        {
            _toast.Warning("至少保留一个启用中的超级管理员账号");
            return;
        }

        try
        {
            await _userService.UpdateAsync(new UserEntity
            {
                Id = user.Id,
                UserName = user.UserName,
                DisplayName = user.DisplayName,
                UserType = user.UserType,
                IsEnabled = enable,
                Remark = user.Remark,
                Password = string.Empty,
            });

            await _logService.InfoAsync($"{(enable ? "启用" : "禁用")}用户「{user.UserName}」", LogSource);
            _toast.Success(enable ? $"已启用用户「{user.UserName}」" : $"已禁用用户「{user.UserName}」");
            await RefreshAsync(user.Id);
        }
        catch (Exception ex)
        {
            _toast.Error($"操作失败：{ex.Message}");
        }
    }

    /// <summary>删除用户：先校验（不能删自己 / 不能删超级管理员），再弹出确认遮罩。</summary>
    [RelayCommand]
    private void DeleteUser(UserRowViewModel? user)
    {
        if (!EnsureCanManage()) return;

        user ??= SelectedUser;
        if (user is null)
        {
            _toast.Warning("请先选择要删除的用户");
            return;
        }

        if (user.IsSelf)
        {
            _toast.Warning("不能删除当前登录的账号");
            return;
        }

        if (user.IsSuperAdmin)
        {
            _toast.Warning("超级管理员账号不可删除，如需取消其管理权限请先编辑为普通用户");
            return;
        }

        _pendingDelete = user;
        ConfirmTitle = "删除用户";
        ConfirmMessage = $"确定要删除用户「{user.DisplayNameOrUserName}（{user.UserName}）」吗？删除后该账号将无法登录，其菜单权限也会一并移除。";
        ConfirmButtonText = "确定删除";
        IsConfirmVisible = true;
    }

    /// <summary>删除确认：执行删除并刷新列表。</summary>
    [RelayCommand]
    private async Task ConfirmOkAsync()
    {
        var target = _pendingDelete;
        _pendingDelete = null;
        IsConfirmVisible = false;
        if (target is null) return;

        try
        {
            await _userService.DeleteAsync(target.Id);
            await _logService.InfoAsync($"删除用户「{target.UserName}」", LogSource);
            _toast.Success($"用户「{target.UserName}」已删除");
            await RefreshAsync();
        }
        catch (Exception ex)
        {
            _toast.Error($"删除失败：{ex.Message}");
        }
    }

    /// <summary>取消删除。</summary>
    [RelayCommand]
    private void ConfirmCancel()
    {
        _pendingDelete = null;
        IsConfirmVisible = false;
    }

    /// <summary>权限快捷：全部勾选。</summary>
    [RelayCommand]
    private void SelectAllPermissions()
    {
        if (!IsPermissionEditable) return;
        foreach (var item in MenuPermissions)
        {
            item.IsGranted = true;
        }
    }

    /// <summary>权限快捷：全部清空。</summary>
    [RelayCommand]
    private void ClearPermissions()
    {
        if (!IsPermissionEditable) return;
        foreach (var item in MenuPermissions)
        {
            item.IsGranted = false;
        }
    }

    /// <summary>保存所选用户的菜单权限（覆盖式，重新登录后该用户看到的导航菜单随之变化）。</summary>
    [RelayCommand]
    private async Task SavePermissionsAsync()
    {
        if (!EnsureCanManage()) return;

        var user = SelectedUser;
        if (user is null)
        {
            _toast.Warning("请先选择要配置权限的用户");
            return;
        }

        if (user.IsSuperAdmin)
        {
            _toast.Info("超级管理员默认拥有全部菜单权限，无需单独配置");
            return;
        }

        var granted = MenuPermissions.Where(m => m.IsGranted).ToList();

        try
        {
            await _userService.GrantPermissionsAsync(user.Id, granted.Select(m => m.MenuId).ToList());
            _savedGrantedIds = granted.Select(m => m.MenuId).ToHashSet();
            UpdatePermissionDirty();

            var names = granted.Count == 0 ? "（无）" : string.Join("、", granted.Select(m => m.Name));
            await _logService.InfoAsync($"更新用户「{user.UserName}」菜单权限：{names}", LogSource);
            _toast.Success($"权限已保存（{granted.Count} 个菜单），该用户重新登录后生效");
        }
        catch (Exception ex)
        {
            _toast.Error($"保存权限失败：{ex.Message}");
        }
    }

    // ===== 数据加载 =====

    /// <summary>
    /// 从数据库重新加载菜单与用户列表，并尽量保持原选中用户（或选中指定用户）。
    /// </summary>
    /// <param name="selectId">要选中的用户主键（不传则保持当前选中项）。</param>
    public async Task RefreshAsync(long? selectId = null)
    {
        if (IsLoading) return;
        IsLoading = true;
        try
        {
            var menus = await _menuService.GetAllAsync();
            var users = await _userService.GetAllAsync();
            var keepId = selectId ?? SelectedUser?.Id;
            await InvokeOnUiAsync(() => ApplyUsers(menus, users, keepId));
        }
        catch (Exception ex)
        {
            _toast.Error($"加载用户失败：{ex.Message}");
        }
        finally
        {
            IsLoading = false;
        }
    }

    /// <summary>在 UI 线程应用用户与菜单数据，刷新统计并重建列表。</summary>
    private void ApplyUsers(IReadOnlyList<MenuEntity> menus, IReadOnlyList<UserEntity> users, long? keepId)
    {
        _menus = menus;

        var currentId = _currentUser.UserId ?? -1;
        _allUsers = users
            .Select(u => new UserRowViewModel(u, u.Id == currentId))
            .OrderByDescending(u => u.IsSuperAdmin) // 超级管理员置顶
            .ThenBy(u => u.Id)
            .ToList();

        TotalCount = _allUsers.Count;
        EnabledCount = _allUsers.Count(u => u.IsEnabled);
        AdminCount = _allUsers.Count(u => u.IsSuperAdmin);
        NormalCount = _allUsers.Count(u => !u.IsSuperAdmin);

        RebuildUserList(keepId);
    }

    /// <summary>按搜索关键字重建可见用户列表，并恢复 / 默认选中用户。</summary>
    private void RebuildUserList(long? keepId)
    {
        var keyword = SearchText?.Trim() ?? string.Empty;
        IEnumerable<UserRowViewModel> query = _allUsers;
        if (keyword.Length > 0)
        {
            query = query.Where(u =>
                u.UserName.Contains(keyword, StringComparison.OrdinalIgnoreCase)
                || u.DisplayName.Contains(keyword, StringComparison.OrdinalIgnoreCase));
        }

        var filtered = query.ToList();

        Users.Clear();
        foreach (var user in filtered)
        {
            Users.Add(user);
        }

        IsEmpty = filtered.Count == 0;
        EmptyText = _allUsers.Count == 0
            ? "暂无用户，点击「新增用户」创建账号"
            : "没有匹配的用户，请调整搜索关键字";

        var target = keepId is null ? null : filtered.FirstOrDefault(u => u.Id == keepId.Value);
        target ??= filtered.FirstOrDefault();
        SelectedUser = target;
    }

    /// <summary>加载所选用户的菜单权限（异步结果带版本号，快速切换用户时丢弃过期结果）。</summary>
    private async Task LoadPermissionsAsync(UserRowViewModel? user)
    {
        var version = ++_permissionLoadVersion;

        var enabledMenus = _menus.Where(m => m.IsEnabled).ToList();
        var enabledIds = enabledMenus.Select(m => m.Id).ToHashSet();

        HashSet<long> granted;
        if (user is null)
        {
            granted = new HashSet<long>();
        }
        else if (user.IsSuperAdmin)
        {
            granted = new HashSet<long>(enabledIds);
        }
        else
        {
            try
            {
                var permitted = await _userService.GetMenusAsync(user.Id);
                granted = permitted.Select(m => m.Id).Where(enabledIds.Contains).ToHashSet();
            }
            catch
            {
                granted = new HashSet<long>();
            }
        }

        if (version != _permissionLoadVersion) return;

        await InvokeOnUiAsync(() =>
        {
            if (version != _permissionLoadVersion) return;

            foreach (var old in MenuPermissions)
            {
                old.PropertyChanged -= OnPermissionItemChanged;
            }

            MenuPermissions.Clear();

            if (user is not null)
            {
                foreach (var menu in enabledMenus)
                {
                    var item = new MenuPermissionItem(
                        menu.Id,
                        menu.MenuCode,
                        menu.Name,
                        DescribeMenu(menu.MenuCode),
                        GlyphForMenu(menu.MenuCode),
                        granted.Contains(menu.Id));
                    item.PropertyChanged += OnPermissionItemChanged;
                    MenuPermissions.Add(item);
                }
            }

            _savedGrantedIds = granted;
            UpdatePermissionDirty();
        });
    }

    /// <summary>某个权限勾选变化：重新计算是否有未保存修改。</summary>
    private void OnPermissionItemChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(MenuPermissionItem.IsGranted))
        {
            UpdatePermissionDirty();
        }
    }

    /// <summary>对比当前勾选与已保存权限，更新「未保存修改」标记。</summary>
    private void UpdatePermissionDirty()
    {
        if (!IsPermissionEditable)
        {
            IsPermissionDirty = false;
            return;
        }

        var current = MenuPermissions.Where(m => m.IsGranted).Select(m => m.MenuId).ToHashSet();
        IsPermissionDirty = !current.SetEquals(_savedGrantedIds);
    }

    // ===== 保存与编辑弹窗 =====

    /// <summary>打开新增 / 编辑用户弹窗。</summary>
    private void OpenEditDialog(UserEditModel model)
    {
        var dialog = new UserEditDialogViewModel(model, SaveUserAsync);
        DialogRequested?.Invoke(this, dialog);
    }

    /// <summary>
    /// 弹窗提交回调：新增或更新用户；返回 null 成功，返回错误文本失败（弹窗保留并展示）。
    /// </summary>
    private async Task<string?> SaveUserAsync(UserEditModel model)
    {
        try
        {
            if (model.Id is null)
            {
                // 新用户默认授予「集中监控」菜单权限，进入右侧权限面板后可再调整
                var defaultMenuIds = _menus
                    .Where(m => m.MenuCode == "Monitor" && m.IsEnabled)
                    .Select(m => m.Id)
                    .ToList();

                var created = await _userService.CreateAsync(new UserEntity
                {
                    UserName = model.UserName,
                    Password = model.Password,
                    DisplayName = model.DisplayName,
                    UserType = model.UserType,
                    IsEnabled = model.IsEnabled,
                    Remark = model.Remark,
                    CreatedAt = DateTime.UtcNow,
                }, defaultMenuIds);

                await _logService.InfoAsync(
                    $"新增用户「{created.UserName}」（{FormatRole(created.UserType)}）", LogSource);
                _toast.Success($"用户「{created.UserName}」创建成功");
                await RefreshAsync(created.Id);
            }
            else
            {
                // 当前登录账号不允许停用或降级（防止把自己锁在系统外）
                if (model.Id == _currentUser.UserId
                    && (model.UserType != UserType.SuperAdmin || !model.IsEnabled))
                {
                    return "不能停用或降级当前登录的账号";
                }

                await _userService.UpdateAsync(new UserEntity
                {
                    Id = model.Id.Value,
                    UserName = model.UserName,
                    DisplayName = model.DisplayName,
                    Password = model.Password,
                    UserType = model.UserType,
                    IsEnabled = model.IsEnabled,
                    Remark = model.Remark,
                });

                await _logService.InfoAsync($"修改用户「{model.UserName}」信息", LogSource);
                _toast.Success("用户信息已保存");
                await RefreshAsync(model.Id.Value);
            }

            return null;
        }
        catch (Exception ex)
        {
            return ex.Message;
        }
    }

    // ===== 辅助方法 =====

    /// <summary>非超级管理员禁止管理操作，统一提示。</summary>
    private bool EnsureCanManage()
    {
        if (CanManage)
        {
            return true;
        }

        _toast.Warning("仅超级管理员可管理用户");
        return false;
    }

    /// <summary>除指定用户外，是否还存在其他启用中的超级管理员。</summary>
    private bool HasOtherEnabledSuperAdmin(long excludeUserId)
        => _allUsers.Any(u => u.Id != excludeUserId && u.IsSuperAdmin && u.IsEnabled);

    /// <summary>把回调切回创建 VM 时的 UI 同步上下文执行（测试 / 后台线程环境直接执行）。</summary>
    private Task InvokeOnUiAsync(Action action)
    {
        if (_syncContext is null || SynchronizationContext.Current == _syncContext)
        {
            action();
            return Task.CompletedTask;
        }

        var tcs = new TaskCompletionSource();
        _syncContext.Post(_ =>
        {
            try
            {
                action();
                tcs.SetResult();
            }
            catch (Exception ex)
            {
                tcs.SetException(ex);
            }
        }, null);
        return tcs.Task;
    }

    private static string FormatRole(UserType type)
        => type == UserType.SuperAdmin ? "超级管理员" : "普通用户";

    /// <summary>菜单功能说明（权限面板展示用）。</summary>
    private static string DescribeMenu(string menuCode) => menuCode switch
    {
        "Monitor" => "首页实时监测各站点温湿度与报警状态",
        "Config" => "通信配置、站点高低限与报警启用（写入 PLC）",
        "Recipe" => "四季配方维护与一键下发 PLC",
        "Alarm" => "设备报警与恢复记录查询",
        "Trend" => "温湿度历史趋势曲线",
        "User" => "系统账户、菜单权限与系统日志",
        _ => "系统菜单",
    };

    /// <summary>菜单图标字符（权限面板展示用）。</summary>
    private static string GlyphForMenu(string menuCode) => menuCode switch
    {
        "Monitor" => "◉",
        "Config" => "⚙",
        "Recipe" => "▤",
        "Alarm" => "⚠",
        "Trend" => "◔",
        "User" => "◎",
        _ => "•",
    };

    /// <summary>释放：取消权限项事件订阅。</summary>
    public void Dispose()
    {
        foreach (var item in MenuPermissions)
        {
            item.PropertyChanged -= OnPermissionItemChanged;
        }
    }
}
