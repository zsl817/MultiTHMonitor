using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using MultiTHMonitor.BLL.Interfaces;
using MultiTHMonitor.Core.Entities;
using MultiTHMonitor.Core.Enums;
using MultiTHMonitor.ViewModel.Dialogs;
using MultiTHMonitor.ViewModel.Notifications;

namespace MultiTHMonitor.ViewModel.ViewModels;

/// <summary>
/// 系统日志弹窗视图模型（由用户管理页面打开）：
/// 只展示系统日志，不包含「设备报警」来源的报警信息（报警信息在「报警查询」页面单独展示）；
/// 负责日志列表展示、按等级 / 关键字筛选、删除 / 清空，并订阅 <see cref="ILogService.LogAdded"/>
/// 实现新日志实时插入（无需轮询）。
/// </summary>
public partial class LogDialogViewModel : DialogViewModelBase
{
    /// <summary>弹窗最多展示的日志条数（与数据库查询上限一致）。</summary>
    private const int MaxLogs = 500;

    private readonly ILogService _logService;
    private readonly IToastService _toast;

    /// <summary>创建 VM 时的 UI 同步上下文，用于把后台线程写入的日志切回 UI 线程。</summary>
    private readonly SynchronizationContext? _syncContext;

    /// <summary>全量日志缓存（最新在前），筛选时从这里过滤到 <see cref="_filtered"/>。</summary>
    private readonly List<LogEntity> _allLogs = new();

    /// <summary>当前筛选结果缓存（最新在前），分页时从这里截取当前页。</summary>
    private readonly List<LogEntity> _filtered = new();

    /// <summary>当前页显示的日志（已应用等级 / 关键字筛选与分页，最新在前）。</summary>
    public ObservableCollection<LogEntity> Logs { get; } = new();

    /// <summary>分页可选每页条数。</summary>
    public IReadOnlyList<int> PageSizeOptions { get; } = new[] { 10, 20, 50, 100 };

    /// <summary>当前选中的每页条数（修改后回到第 1 页）。</summary>
    [ObservableProperty]
    private int _selectedPageSize = 20;

    /// <summary>当前页码（从 1 开始）。</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(PageInfoText))]
    [NotifyPropertyChangedFor(nameof(CanGoFirst))]
    [NotifyPropertyChangedFor(nameof(CanGoPrev))]
    [NotifyPropertyChangedFor(nameof(CanGoNext))]
    [NotifyPropertyChangedFor(nameof(CanGoLast))]
    private int _currentPage = 1;

    /// <summary>筛选结果总页数（至少为 1）。</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(PageInfoText))]
    [NotifyPropertyChangedFor(nameof(CanGoNext))]
    [NotifyPropertyChangedFor(nameof(CanGoLast))]
    private int _totalPages = 1;

    /// <summary>当前筛选结果总条数。</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(PageInfoText))]
    private int _filteredCount;

    /// <summary>页码提示文本：第 x / y 页 · 共 n 条。</summary>
    public string PageInfoText => $"第 {CurrentPage} / {TotalPages} 页 · 共 {FilteredCount} 条";

    /// <summary>是否可跳到首页。</summary>
    public bool CanGoFirst => CurrentPage > 1;

    /// <summary>是否可上一页。</summary>
    public bool CanGoPrev => CurrentPage > 1;

    /// <summary>是否可下一页。</summary>
    public bool CanGoNext => CurrentPage < TotalPages;

    /// <summary>是否可跳到末页。</summary>
    public bool CanGoLast => CurrentPage < TotalPages;

    /// <summary>等级筛选可选项。</summary>
    public IReadOnlyList<string> FilterOptions { get; } = new[]
    {
        "全部", "正常", "警告", "错误", "异常"
    };

    /// <summary>当前选中的等级筛选。</summary>
    [ObservableProperty]
    private string _selectedFilter = "全部";

    /// <summary>关键字搜索文本（匹配日志内容、来源与操作人员）。</summary>
    [ObservableProperty]
    private string _searchText = string.Empty;

    /// <summary>列表中当前选中的日志。</summary>
    [ObservableProperty]
    private LogEntity? _selectedLog;

    /// <summary>统计摘要文本：共 N 条 · 正常 x · 警告 x · 错误 x · 异常 x。</summary>
    [ObservableProperty]
    private string _summaryText = "共 0 条 · 正常 0 · 警告 0 · 错误 0 · 异常 0";

    /// <summary>列表是否为空（供视图显示占位提示）。</summary>
    [ObservableProperty]
    private bool _isEmpty = true;

    public LogDialogViewModel(ILogService logService, IToastService toastService)
    {
        _logService = logService;
        _toast = toastService;
        _syncContext = SynchronizationContext.Current;

        // 订阅日志写入事件：任何地方写入日志后这里立刻收到，实现实时更新
        _logService.LogAdded += OnLogAdded;

        // 弹窗关闭时取消订阅，避免反复打开弹窗造成事件重复订阅 / 内存泄漏
        CloseRequested += (_, _) => _logService.LogAdded -= OnLogAdded;

        _ = LoadAsync();
    }

    partial void OnSelectedFilterChanged(string value) => ApplyFilter();

    partial void OnSearchTextChanged(string value) => ApplyFilter();

    partial void OnSelectedPageSizeChanged(int value)
    {
        CurrentPage = 1;
        RefreshPage();
    }

    // ===== 命令 =====

    /// <summary>重新从数据库加载日志。</summary>
    [RelayCommand]
    private async Task RefreshAsync()
    {
        await LoadAsync();
    }

    /// <summary>跳到第一页。</summary>
    [RelayCommand]
    private void FirstPage()
    {
        if (CurrentPage <= 1) return;
        CurrentPage = 1;
        RefreshPage();
    }

    /// <summary>上一页。</summary>
    [RelayCommand]
    private void PrevPage()
    {
        if (CurrentPage <= 1) return;
        CurrentPage--;
        RefreshPage();
    }

    /// <summary>下一页。</summary>
    [RelayCommand]
    private void NextPage()
    {
        if (CurrentPage >= TotalPages) return;
        CurrentPage++;
        RefreshPage();
    }

    /// <summary>跳到最后一页。</summary>
    [RelayCommand]
    private void LastPage()
    {
        if (CurrentPage >= TotalPages) return;
        CurrentPage = TotalPages;
        RefreshPage();
    }

    /// <summary>删除选中的一条日志。</summary>
    [RelayCommand]
    private async Task DeleteSelectedAsync()
    {
        if (SelectedLog is null)
        {
            _toast.Warning("请先选择要删除的日志");
            return;
        }

        var target = SelectedLog;
        try
        {
            await _logService.DeleteAsync(target.Id);
            _allLogs.Remove(target);
            SelectedLog = null;
            RebuildFiltered();
            RefreshPage();
            UpdateSummary();
            _toast.Success("删除成功");
        }
        catch (Exception ex)
        {
            _toast.Error($"删除失败：{ex.Message}");
        }
    }

    /// <summary>清空全部系统日志（「设备报警」来源的报警记录保留，仍在报警查询页展示）。</summary>
    [RelayCommand]
    private async Task ClearAsync()
    {
        if (_allLogs.Count == 0)
        {
            _toast.Warning("当前没有日志");
            return;
        }

        try
        {
            await _logService.ClearExcludingSourceAsync(IAlarmLogService.Source);
            _allLogs.Clear();
            SelectedLog = null;
            ApplyFilter();
            _toast.Success("日志已清空");
        }
        catch (Exception ex)
        {
            _toast.Error($"清空失败：{ex.Message}");
        }
    }

    // ===== 内部方法 =====

    /// <summary>从数据库加载最近系统日志（排除设备报警，按时间倒序）。</summary>
    private async Task LoadAsync()
    {
        try
        {
            var logs = await _logService.GetRecentExcludingSourceAsync(IAlarmLogService.Source, MaxLogs);
            var currentSync = SynchronizationContext.Current;
            if (currentSync is not null && currentSync != _syncContext)
            {
                currentSync.Post(_ => ReplaceLogs(logs), null);
            }
            else
            {
                ReplaceLogs(logs);
            }
        }
        catch (Exception ex)
        {
            _toast.Error($"加载日志失败：{ex.Message}");
        }
    }

    private void ReplaceLogs(IReadOnlyList<LogEntity> logs)
    {
        _allLogs.Clear();
        _allLogs.AddRange(logs);
        ApplyFilter();
    }

    /// <summary>收到新日志：设备报警日志不属于系统日志弹窗，忽略；其余插入缓存并实时刷新列表。</summary>
    private void OnLogAdded(object? sender, LogEntity log)
    {
        if (log.Source == IAlarmLogService.Source) return;

        void Insert()
        {
            _allLogs.Insert(0, log);
            if (_allLogs.Count > MaxLogs)
            {
                _allLogs.RemoveRange(MaxLogs, _allLogs.Count - MaxLogs);
            }

            UpdateSummary();

            if (Matches(log))
            {
                // 重新筛选并保持当前页码：若正处于第 1 页，新日志立即置顶显示
                RebuildFiltered();
                RefreshPage();
            }
        }

        if (_syncContext is not null)
        {
            _syncContext.Post(_ => Insert(), null);
        }
        else
        {
            Insert();
        }
    }

    /// <summary>按当前等级与关键字重新筛选，并回到第 1 页。</summary>
    private void ApplyFilter()
    {
        RebuildFiltered();
        CurrentPage = 1;
        RefreshPage();
        UpdateSummary();
    }

    /// <summary>按当前筛选条件重新生成筛选结果缓存（最新在前）。</summary>
    private void RebuildFiltered()
    {
        _filtered.Clear();
        foreach (var log in _allLogs)
        {
            if (Matches(log))
            {
                _filtered.Add(log);
            }
        }
    }

    /// <summary>根据当前页码与每页条数截取当前页数据，并同步分页状态。</summary>
    private void RefreshPage()
    {
        var pageSize = SelectedPageSize < 1 ? 20 : SelectedPageSize;

        FilteredCount = _filtered.Count;
        TotalPages = Math.Max(1, (int)Math.Ceiling(_filtered.Count / (double)pageSize));
        if (CurrentPage < 1) CurrentPage = 1;
        if (CurrentPage > TotalPages) CurrentPage = TotalPages;

        Logs.Clear();
        SelectedLog = null;
        var start = (CurrentPage - 1) * pageSize;
        for (int i = start; i < Math.Min(start + pageSize, _filtered.Count); i++)
        {
            Logs.Add(_filtered[i]);
        }

        IsEmpty = _filtered.Count == 0;
    }

    /// <summary>判断日志是否满足当前筛选条件。</summary>
    private bool Matches(LogEntity log)
    {
        if (!TryParseFilter(SelectedFilter, out var level))
        {
            // 全部：只看关键字
        }
        else if (log.Level != level)
        {
            return false;
        }

        if (!string.IsNullOrWhiteSpace(SearchText))
        {
            var keyword = SearchText.Trim();
            var hit = (log.Message?.Contains(keyword, StringComparison.OrdinalIgnoreCase) ?? false)
                      || (log.Source?.Contains(keyword, StringComparison.OrdinalIgnoreCase) ?? false)
                      || (log.OperatorName?.Contains(keyword, StringComparison.OrdinalIgnoreCase) ?? false);
            if (!hit)
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>把筛选下拉的文本映射为日志等级；「全部」返回 false。</summary>
    private static bool TryParseFilter(string? filter, out LogLevel level)
    {
        switch (filter)
        {
            case "正常":
                level = LogLevel.Normal;
                return true;
            case "警告":
                level = LogLevel.Warning;
                return true;
            case "错误":
                level = LogLevel.Error;
                return true;
            case "异常":
                level = LogLevel.Exception;
                return true;
            default:
                level = LogLevel.Normal;
                return false;
        }
    }

    /// <summary>刷新顶部统计摘要。</summary>
    private void UpdateSummary()
    {
        var normal = 0;
        var warning = 0;
        var error = 0;
        var exception = 0;

        foreach (var log in _allLogs)
        {
            switch (log.Level)
            {
                case LogLevel.Warning:
                    warning++;
                    break;
                case LogLevel.Error:
                    error++;
                    break;
                case LogLevel.Exception:
                    exception++;
                    break;
                default:
                    normal++;
                    break;
            }
        }

        SummaryText = $"共 {_allLogs.Count} 条 · 正常 {normal} · 警告 {warning} · 错误 {error} · 异常 {exception}";
    }
}
