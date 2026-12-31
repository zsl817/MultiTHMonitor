using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using MultiTHMonitor.BLL.Interfaces;
using MultiTHMonitor.Core.Entities;
using MultiTHMonitor.Core.Enums;
using MultiTHMonitor.ViewModel.Base;
using MultiTHMonitor.ViewModel.Notifications;

namespace MultiTHMonitor.ViewModel.ViewModels;

/// <summary>
/// 报警查询页面视图模型：只展示「设备报警」来源的报警信息（温度/湿度高低限超限与恢复），
/// 不显示其他系统日志；支持按状态（异常 / 已恢复）与关键字筛选，并随日志写入实时刷新。
/// </summary>
public partial class AlarmViewModel : ViewModelBase, IDisposable
{
    /// <summary>页面最多展示的报警记录条数。</summary>
    private const int MaxAlarms = 500;

    private readonly ILogService _logService;
    private readonly IToastService _toast;

    /// <summary>创建 VM 时的 UI 同步上下文，用于把后台线程写入的报警日志切回 UI 线程。</summary>
    private readonly SynchronizationContext? _syncContext;

    /// <summary>报警记录缓存（最新在前），筛选时从这里过滤到 <see cref="_filtered"/>。</summary>
    private readonly List<LogEntity> _allAlarms = new();

    /// <summary>当前筛选结果缓存（最新在前），分页时从这里截取当前页。</summary>
    private readonly List<LogEntity> _filtered = new();

    private bool _disposed;

    /// <summary>页面标题。</summary>
    public string Title => "报警查询";

    /// <summary>当前页显示的报警记录（已应用状态 / 关键字筛选与分页，最新在前）。</summary>
    public ObservableCollection<LogEntity> Alarms { get; } = new();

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

    /// <summary>状态筛选可选项。</summary>
    public IReadOnlyList<string> FilterOptions { get; } = new[] { "全部", "异常", "已恢复" };

    /// <summary>当前选中的状态筛选。</summary>
    [ObservableProperty]
    private string _selectedFilter = "全部";

    /// <summary>关键字搜索文本（匹配报警内容与操作人员）。</summary>
    [ObservableProperty]
    private string _searchText = string.Empty;

    /// <summary>统计摘要文本：共 N 条报警记录 · 异常 x 条 · 已恢复 x 条。</summary>
    [ObservableProperty]
    private string _summaryText = "共 0 条报警记录 · 异常 0 条 · 已恢复 0 条";

    /// <summary>报警记录总数（顶部统计卡片）。</summary>
    [ObservableProperty]
    private int _totalCount;

    /// <summary>异常（设备报警）记录数。</summary>
    [ObservableProperty]
    private int _abnormalCount;

    /// <summary>已恢复记录数。</summary>
    [ObservableProperty]
    private int _recoveredCount;

    /// <summary>今日新增异常记录数。</summary>
    [ObservableProperty]
    private int _todayAbnormalCount;

    /// <summary>列表是否为空（供视图显示占位提示）。</summary>
    [ObservableProperty]
    private bool _isEmpty = true;

    public AlarmViewModel(ILogService logService, IToastService toastService)
    {
        _logService = logService;
        _toast = toastService;
        _syncContext = SynchronizationContext.Current;

        // 订阅日志写入：只有「设备报警」来源的记录会实时插入本页
        _logService.LogAdded += OnAlarmLogAdded;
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

    /// <summary>重新从数据库加载报警记录。</summary>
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

    // ===== 内部方法 =====

    /// <summary>从数据库加载最近报警记录（仅「设备报警」来源，按时间倒序）。</summary>
    private async Task LoadAsync()
    {
        try
        {
            var logs = await _logService.GetBySourceAsync(IAlarmLogService.Source, MaxAlarms);
            void Replace()
            {
                _allAlarms.Clear();
                _allAlarms.AddRange(logs);
                ApplyFilter();
            }

            if (_syncContext is not null && SynchronizationContext.Current != _syncContext)
            {
                _syncContext.Post(_ => Replace(), null);
            }
            else
            {
                Replace();
            }
        }
        catch (Exception ex)
        {
            _toast.Error($"加载报警信息失败：{ex.Message}");
        }
    }

    /// <summary>收到新日志：仅处理设备报警记录，置顶插入缓存并实时刷新列表。</summary>
    private void OnAlarmLogAdded(object? sender, LogEntity log)
    {
        if (log.Source != IAlarmLogService.Source) return;

        void Insert()
        {
            _allAlarms.Insert(0, log);
            if (_allAlarms.Count > MaxAlarms)
            {
                _allAlarms.RemoveRange(MaxAlarms, _allAlarms.Count - MaxAlarms);
            }

            UpdateSummary();

            if (Matches(log))
            {
                // 重新筛选并保持当前页码：若正处于第 1 页，新报警立即置顶显示
                RebuildFiltered();
                RefreshPage();
            }
        }

        if (_syncContext is not null && SynchronizationContext.Current != _syncContext)
        {
            _syncContext.Post(_ => Insert(), null);
        }
        else
        {
            Insert();
        }
    }

    /// <summary>按当前状态与关键字重新筛选，并回到第 1 页。</summary>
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
        foreach (var log in _allAlarms)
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

        Alarms.Clear();
        var start = (CurrentPage - 1) * pageSize;
        for (int i = start; i < Math.Min(start + pageSize, _filtered.Count); i++)
        {
            Alarms.Add(_filtered[i]);
        }

        IsEmpty = _filtered.Count == 0;
    }

    /// <summary>判断报警记录是否满足当前筛选条件。</summary>
    private bool Matches(LogEntity log)
    {
        // 设备报警来源下：异常等级 = 报警发生；正常等级 = 报警恢复
        if (SelectedFilter == "异常" && log.Level != LogLevel.Exception) return false;
        if (SelectedFilter == "已恢复" && log.Level != LogLevel.Normal) return false;

        if (!string.IsNullOrWhiteSpace(SearchText))
        {
            var keyword = SearchText.Trim();
            var hit = (log.Message?.Contains(keyword, StringComparison.OrdinalIgnoreCase) ?? false)
                      || (log.OperatorName?.Contains(keyword, StringComparison.OrdinalIgnoreCase) ?? false);
            if (!hit)
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>刷新顶部统计卡片与摘要文本。</summary>
    private void UpdateSummary()
    {
        var abnormal = 0;
        var recovered = 0;
        var todayAbnormal = 0;
        var today = DateTime.Today;

        foreach (var log in _allAlarms)
        {
            if (log.Level == LogLevel.Exception)
            {
                abnormal++;
                if (log.CreatedAt.Date == today)
                {
                    todayAbnormal++;
                }
            }
            else if (log.Level == LogLevel.Normal)
            {
                recovered++;
            }
        }

        TotalCount = _allAlarms.Count;
        AbnormalCount = abnormal;
        RecoveredCount = recovered;
        TodayAbnormalCount = todayAbnormal;
        SummaryText = $"共 {TotalCount} 条报警记录 · 异常 {abnormal} 条 · 已恢复 {recovered} 条";
    }

    /// <summary>取消日志事件订阅（退出 / 切换账号时由主视图模型调用）。</summary>
    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        _logService.LogAdded -= OnAlarmLogAdded;
    }
}
