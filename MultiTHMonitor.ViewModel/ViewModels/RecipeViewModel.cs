using System.Collections.ObjectModel;
using System.ComponentModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using MultiTHMonitor.BLL.Interfaces;
using MultiTHMonitor.Core.Entities;
using MultiTHMonitor.ViewModel.Base;
using MultiTHMonitor.ViewModel.Notifications;

namespace MultiTHMonitor.ViewModel.ViewModels;

/// <summary>
/// 配方管理页面视图模型：
/// <para>· 左侧配方列表：新建 / 选择 / 删除；</para>
/// <para>· 右侧配方编辑：名称、说明，以及 6 个站点（模块 1~6）的温度/湿度高低限与温湿度报警启用；</para>
/// <para>· 启用配方：把 6 个站点的参数按变量表换算后写入 PLC（06H），全部成功才把该配方标记为启用并停用其它配方；</para>
/// <para>· 已启用配方修改保存后，会自动重新写入 PLC 保持同步。</para>
/// </summary>
public partial class RecipeViewModel : ViewModelBase
{
    private const string LogSource = "配方管理";
    private const int StationCount = 6;

    private readonly IRecipeService _recipeService;
    private readonly IToastService _toast;
    private readonly ILogService _logService;

    /// <summary>正在载入编辑区数据：期间不把字段变化标记为「未保存修改」。</summary>
    private bool _loadingEditor;

    /// <summary>程序内部设置选中项时抑制选中变更事件（避免重复加载编辑区）。</summary>
    private bool _suppressSelect;

    /// <summary>当前编辑中的配方 ID（0 表示新建草稿）。</summary>
    private long _editingRecipeId;

    /// <summary>操作确认遮罩的回调。</summary>
    private Func<Task>? _confirmAction;

    /// <summary>左侧配方列表。</summary>
    public ObservableCollection<RecipeEntity> Recipes { get; } = new();

    /// <summary>当前编辑的 6 个站点参数（模块 1~6）。</summary>
    public ObservableCollection<RecipeStationEdit> Stations { get; } = new();

    /// <summary>当前选中的配方（左侧列表 SelectedItem 绑定）。</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasEditor))]
    [NotifyPropertyChangedFor(nameof(IsExisting))]
    [NotifyPropertyChangedFor(nameof(IsSelectedEnabled))]
    [NotifyPropertyChangedFor(nameof(EnableButtonText))]
    [NotifyPropertyChangedFor(nameof(EditorModeText))]
    [NotifyPropertyChangedFor(nameof(EditorModeColor))]
    private RecipeEntity? _selectedRecipe;

    /// <summary>是否正在编辑一个尚未保存的新配方草稿。</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasEditor))]
    [NotifyPropertyChangedFor(nameof(IsExisting))]
    [NotifyPropertyChangedFor(nameof(IsSelectedEnabled))]
    [NotifyPropertyChangedFor(nameof(EnableButtonText))]
    [NotifyPropertyChangedFor(nameof(EditorModeText))]
    [NotifyPropertyChangedFor(nameof(EditorModeColor))]
    private bool _isDraftNew;

    /// <summary>配方名称编辑文本。</summary>
    [ObservableProperty]
    private string _editorName = string.Empty;

    /// <summary>配方说明编辑文本。</summary>
    [ObservableProperty]
    private string _editorDescription = string.Empty;

    /// <summary>校验 / 操作错误提示（空字符串表示无错误）。</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasError))]
    private string _errorText = string.Empty;

    /// <summary>是否正在保存 / 启用 / 删除等操作（期间禁用按钮，防止重复提交）。</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsIdle))]
    private bool _isBusy;

    /// <summary>当前配方是否有未保存的修改。</summary>
    [ObservableProperty]
    private bool _isDirty;

    /// <summary>顶部「当前启用配方」文字。</summary>
    [ObservableProperty]
    private string _activeRecipeText = "未启用任何配方";

    /// <summary>顶部是否已有启用中的配方（决定文字颜色）。</summary>
    [ObservableProperty]
    private bool _hasActiveRecipe;

    /// <summary>确认遮罩是否可见（删除等操作前确认）。</summary>
    [ObservableProperty]
    private bool _isConfirmVisible;

    /// <summary>确认弹窗标题。</summary>
    [ObservableProperty]
    private string _confirmTitle = "确认操作";

    /// <summary>确认弹窗提示内容。</summary>
    [ObservableProperty]
    private string _confirmMessage = string.Empty;

    /// <summary>确认弹窗确认按钮文字。</summary>
    [ObservableProperty]
    private string _confirmButtonText = "确认";

    public string Title => "配方管理";

    // ===== 派生状态 =====

    /// <summary>是否显示右侧编辑区（选中了已有配方或正在新建草稿）。</summary>
    public bool HasEditor => SelectedRecipe is not null || IsDraftNew;

    /// <summary>是否正在编辑一个已保存的配方（可启用 / 停用 / 删除）。</summary>
    public bool IsExisting => !IsDraftNew && SelectedRecipe is not null;

    /// <summary>当前编辑的配方是否处于启用状态。</summary>
    public bool IsSelectedEnabled => IsExisting && SelectedRecipe?.IsEnabled == true;

    /// <summary>主按钮文字：已启用时显示「重新写入 PLC」，否则「启用并写入 PLC」。</summary>
    public string EnableButtonText => IsSelectedEnabled ? "重新写入 PLC" : "启用并写入 PLC";

    /// <summary>编辑区模式文字：新建配方 / 编辑配方。</summary>
    public string EditorModeText => IsDraftNew ? "新建配方" : "编辑配方";

    /// <summary>编辑区模式徽标颜色：新建橙色，编辑蓝色。</summary>
    public string EditorModeColor => IsDraftNew ? "#FFB547" : "#5DA5FF";

    /// <summary>是否有错误提示。</summary>
    public bool HasError => !string.IsNullOrEmpty(ErrorText);

    /// <summary>是否空闲（可点击操作按钮）。</summary>
    public bool IsIdle => !IsBusy;

    public RecipeViewModel(IRecipeService recipeService, IToastService toast, ILogService logService)
    {
        _recipeService = recipeService;
        _toast = toast;
        _logService = logService;

        // 6 个站点参数编辑模型（1#~6# 对应模块 1~6）
        for (int i = 1; i <= StationCount; i++)
        {
            var station = new RecipeStationEdit(i);
            station.PropertyChanged += OnStationPropertyChanged;
            Stations.Add(station);
        }
    }

    // ===== 加载 =====

    /// <summary>首次加载：读取配方列表，默认选中第一个配方并载入编辑区。</summary>
    public async Task LoadAsync()
    {
        try
        {
            var recipes = await _recipeService.GetRecipesAsync();
            long keepId = SelectedRecipe?.Id ?? 0;
            FillRecipes(recipes);
            var target = keepId > 0
                ? Recipes.FirstOrDefault(r => r.Id == keepId)
                : Recipes.FirstOrDefault();
            SetSelectionSilently(target);
            UpdateActiveSummary();

            if (target is not null && !IsDraftNew)
            {
                await LoadEditorAsync(target.Id);
            }
            else if (target is null && !IsDraftNew)
            {
                ClearEditor();
            }
        }
        catch (Exception ex)
        {
            _toast.Error($"加载配方失败：{ex.Message}");
        }
    }

    /// <summary>仅刷新左侧列表（导航回页面时调用），保持当前编辑内容与未保存修改不被打断。</summary>
    public async Task RefreshListAsync()
    {
        try
        {
            var recipes = await _recipeService.GetRecipesAsync();
            long keepId = SelectedRecipe?.Id ?? 0;
            FillRecipes(recipes);
            if (!IsDraftNew)
            {
                SetSelectionSilently(keepId > 0 ? Recipes.FirstOrDefault(r => r.Id == keepId) : null);
            }

            UpdateActiveSummary();
        }
        catch (Exception ex)
        {
            _toast.Error($"刷新配方列表失败：{ex.Message}");
        }
    }

    private void FillRecipes(IReadOnlyList<RecipeEntity> recipes)
    {
        _suppressSelect = true;
        try
        {
            Recipes.Clear();
            foreach (var recipe in recipes)
            {
                Recipes.Add(recipe);
            }

            SelectedRecipe = null;
        }
        finally
        {
            _suppressSelect = false;
        }
    }

    private void SetSelectionSilently(RecipeEntity? recipe)
    {
        _suppressSelect = true;
        try
        {
            SelectedRecipe = recipe;
        }
        finally
        {
            _suppressSelect = false;
        }
    }

    private void UpdateActiveSummary()
    {
        var active = Recipes.FirstOrDefault(r => r.IsEnabled);
        HasActiveRecipe = active is not null;
        ActiveRecipeText = active is null ? "未启用任何配方" : $"当前启用：{active.Name}";
    }

    /// <summary>把配方子表数据载入编辑区。</summary>
    private async Task LoadEditorAsync(long id)
    {
        try
        {
            var recipe = await _recipeService.GetRecipeAsync(id);
            if (recipe is null)
            {
                ClearEditor();
                return;
            }

            _loadingEditor = true;
            try
            {
                _editingRecipeId = recipe.Id;
                EditorName = recipe.Name;
                EditorDescription = recipe.Description ?? string.Empty;

                foreach (var station in Stations)
                {
                    var item = recipe.Items.FirstOrDefault(x => x.ModuleNo == station.ModuleNo);
                    if (item is not null)
                    {
                        station.Load(item.TempHighLimit, item.TempLowLimit,
                            item.HumiHighLimit, item.HumiLowLimit,
                            item.TempAlarmEnabled, item.HumiAlarmEnabled);
                    }
                    else
                    {
                        station.ResetToDefault();
                    }
                }

                ErrorText = string.Empty;
                IsDirty = false;
            }
            finally
            {
                _loadingEditor = false;
            }
        }
        catch (Exception ex)
        {
            _toast.Error($"加载配方失败：{ex.Message}");
        }
    }

    /// <summary>清空编辑区（无选中配方时）。</summary>
    private void ClearEditor()
    {
        _loadingEditor = true;
        try
        {
            _editingRecipeId = 0;
            EditorName = string.Empty;
            EditorDescription = string.Empty;
            foreach (var station in Stations)
            {
                station.ResetToDefault();
            }

            ErrorText = string.Empty;
            IsDirty = false;
        }
        finally
        {
            _loadingEditor = false;
        }
    }

    private void OnStationPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (!_loadingEditor && e.PropertyName is nameof(RecipeStationEdit.TempHighText)
                or nameof(RecipeStationEdit.TempLowText)
                or nameof(RecipeStationEdit.HumiHighText)
                or nameof(RecipeStationEdit.HumiLowText)
                or nameof(RecipeStationEdit.TempAlarmEnabled)
                or nameof(RecipeStationEdit.HumiAlarmEnabled))
        {
            MarkDirty();
        }
    }

    partial void OnEditorNameChanged(string value) => MarkDirty();

    partial void OnEditorDescriptionChanged(string value) => MarkDirty();

    partial void OnSelectedRecipeChanged(RecipeEntity? value)
    {
        if (_suppressSelect || value is null)
        {
            return;
        }

        // 用户点击左侧列表切换配方：载入该配方编辑区
        _ = SelectAndLoadAsync(value.Id);
    }

    private async Task SelectAndLoadAsync(long id)
    {
        IsDraftNew = false;
        await LoadEditorAsync(id);
    }

    private void MarkDirty()
    {
        if (_loadingEditor)
        {
            return;
        }

        IsDirty = true;
        if (HasError)
        {
            ErrorText = string.Empty;
        }
    }

    private void ShowError(string message)
    {
        ErrorText = message;
        _toast.Error(message);
    }

    // ===== 命令：新建 =====

    /// <summary>新建配方草稿：名称默认「新配方 N」，站点参数恢复默认值（35/5℃、80/20%，报警均启用）。</summary>
    [RelayCommand]
    private void NewRecipe()
    {
        if (IsBusy)
        {
            return;
        }

        // 生成不重复的默认名称
        int index = Recipes.Count + 1;
        string name;
        do
        {
            name = $"新配方 {index}";
            index++;
        }
        while (Recipes.Any(r => string.Equals(r.Name, name, StringComparison.OrdinalIgnoreCase)));

        SetSelectionSilently(null);
        _editingRecipeId = 0;
        IsDraftNew = true;

        _loadingEditor = true;
        try
        {
            EditorName = name;
            EditorDescription = string.Empty;
            foreach (var station in Stations)
            {
                station.ResetToDefault();
            }

            ErrorText = string.Empty;
            IsDirty = false;
        }
        finally
        {
            _loadingEditor = false;
        }
    }

    // ===== 命令：保存 =====

    /// <summary>保存配方（新建即插入，编辑即更新）；若该配方处于启用状态，保存后自动重新写入 PLC。</summary>
    [RelayCommand]
    private async Task SaveAsync()
    {
        if (IsBusy || !HasEditor)
        {
            return;
        }

        ErrorText = string.Empty;

        var name = (EditorName ?? string.Empty).Trim();
        if (name.Length == 0)
        {
            ShowError("请输入配方名称");
            return;
        }

        if (name.Length > 50)
        {
            ShowError("配方名称不能超过 50 个字符");
            return;
        }

        var description = (EditorDescription ?? string.Empty).Trim();
        if (description.Length > 200)
        {
            ShowError("配方说明不能超过 200 个字符");
            return;
        }

        var items = new List<RecipeItemEntity>();
        foreach (var station in Stations)
        {
            if (!station.TryGetValues(out var tempHigh, out var tempLow, out var humiHigh, out var humiLow, out var error))
            {
                ShowError($"{station.StationName}：{error}");
                return;
            }

            items.Add(new RecipeItemEntity
            {
                ModuleNo = station.ModuleNo,
                StationName = station.StationName,
                TempHighLimit = tempHigh,
                TempLowLimit = tempLow,
                HumiHighLimit = humiHigh,
                HumiLowLimit = humiLow,
                TempAlarmEnabled = station.TempAlarmEnabled,
                HumiAlarmEnabled = station.HumiAlarmEnabled,
            });
        }

        bool isNew = IsDraftNew || _editingRecipeId <= 0;
        bool wasEnabled = !isNew && SelectedRecipe?.IsEnabled == true;

        IsBusy = true;
        try
        {
            var saved = await _recipeService.SaveAsync(
                new RecipeEntity { Id = _editingRecipeId, Name = name, Description = description },
                items);

            IsDraftNew = false;
            _editingRecipeId = saved.Id;

            // 刷新左侧列表并重新载入编辑区（数值格式按 0.0 规范化）
            await ReloadAfterChangeAsync(saved.Id);

            if (isNew)
            {
                // 新配方：仅保存为未启用，提示用户点击启用写入 PLC
                _toast.Success($"配方「{saved.Name}」已创建，点击「启用并写入 PLC」使其生效");
                await _logService.InfoAsync($"新建配方「{saved.Name}」（含 {items.Count} 个站点参数）", LogSource);
                return;
            }

            if (wasEnabled)
            {
                // 已启用配方被修改：重新写入 PLC，保持寄存器与配方一致
                var apply = await _recipeService.ApplyToPlcAsync(saved.Id);
                if (apply.Success)
                {
                    string msg = $"配方「{saved.Name}」已保存并重新写入 PLC（{apply.WrittenCount} 个参数）";
                    _toast.Success(msg);
                    await _logService.InfoAsync(msg, LogSource);
                }
                else
                {
                    string msg = $"配方「{saved.Name}」已保存，但写入 PLC 失败：{apply.Message}";
                    ErrorText = $"配方已保存，但写入 PLC 失败：{apply.Message}";
                    _toast.Warning(msg);
                    await _logService.WarningAsync(msg, LogSource);
                }

                return;
            }

            string savedMsg = $"配方「{saved.Name}」已保存";
            _toast.Success(savedMsg);
            await _logService.InfoAsync(savedMsg, LogSource);
        }
        catch (InvalidOperationException ex)
        {
            ShowError(ex.Message);
        }
        catch (Exception ex)
        {
            ShowError($"保存配方失败：{ex.Message}");
        }
        finally
        {
            IsBusy = false;
        }
    }

    // ===== 命令：启用 / 重新写入 / 停用 =====

    /// <summary>启用配方：把各站点参数写入 PLC，全部成功后标记为启用（其它配方自动停用）。</summary>
    [RelayCommand]
    private async Task EnableAsync()
    {
        if (IsBusy || !IsExisting || _editingRecipeId <= 0)
        {
            return;
        }

        if (IsDirty)
        {
            ShowError("当前配方有未保存的修改，请先点击「保存修改」后再启用写入 PLC");
            return;
        }

        long id = _editingRecipeId;
        string name = SelectedRecipe?.Name ?? EditorName;
        bool reapply = SelectedRecipe?.IsEnabled == true;
        string? previousName = Recipes.FirstOrDefault(r => r.IsEnabled && r.Id != id)?.Name;

        IsBusy = true;
        try
        {
            var result = await _recipeService.EnableAsync(id);
            if (result.Success)
            {
                string msg;
                if (reapply)
                {
                    msg = $"配方「{name}」已重新写入 PLC（{result.WrittenCount} 个参数）";
                }
                else if (previousName is not null)
                {
                    msg = $"配方「{name}」已启用并写入 PLC（{result.WrittenCount} 个参数），原配方「{previousName}」已自动停用";
                }
                else
                {
                    msg = $"配方「{name}」已启用并写入 PLC（{result.WrittenCount} 个参数）";
                }

                _toast.Success(msg);
                await _logService.InfoAsync(msg, LogSource);
            }
            else
            {
                string msg = $"启用配方「{name}」失败：{result.Message}";
                ErrorText = msg;
                _toast.Error(msg);
                await _logService.WarningAsync(
                    $"启用配方「{name}」失败：{result.Message}（已写入 {result.WrittenCount}/{result.TotalCount} 个参数）",
                    LogSource);
            }

            // 刷新列表中的启用标记（按数据库实际状态）
            await ReloadAfterChangeAsync(id);
        }
        catch (Exception ex)
        {
            string msg = $"启用配方「{name}」异常：{ex.Message}";
            ErrorText = msg;
            _toast.Error(msg);
            await _logService.ErrorAsync(msg, LogSource);
        }
        finally
        {
            IsBusy = false;
        }
    }

    /// <summary>停用配方：仅取消启用标记，PLC 中当前参数保持不变。</summary>
    [RelayCommand]
    private async Task DisableAsync()
    {
        if (IsBusy || !IsExisting || _editingRecipeId <= 0)
        {
            return;
        }

        long id = _editingRecipeId;
        string name = SelectedRecipe?.Name ?? EditorName;

        IsBusy = true;
        try
        {
            await _recipeService.DisableAsync(id);
            _toast.Success($"配方「{name}」已停用，PLC 中当前参数保持不变");
            await _logService.InfoAsync($"停用配方「{name}」", LogSource);
            await ReloadAfterChangeAsync(id);
        }
        catch (Exception ex)
        {
            string msg = $"停用配方「{name}」失败：{ex.Message}";
            ErrorText = msg;
            _toast.Error(msg);
            await _logService.ErrorAsync(msg, LogSource);
        }
        finally
        {
            IsBusy = false;
        }
    }

    // ===== 命令：删除 =====

    /// <summary>删除配方（先弹出确认遮罩）。</summary>
    [RelayCommand]
    private void Delete()
    {
        if (IsBusy || !IsExisting || _editingRecipeId <= 0 || SelectedRecipe is null)
        {
            return;
        }

        long id = _editingRecipeId;
        string name = SelectedRecipe.Name;
        string extra = SelectedRecipe.IsEnabled
            ? "\n该配方当前处于启用状态，删除后列表将显示「未启用任何配方」（PLC 中当前参数保持不变）。"
            : string.Empty;
        long nextId = Recipes.FirstOrDefault(r => r.Id != id)?.Id ?? 0;

        ShowConfirm(
            "删除配方",
            $"确定要删除配方「{name}」吗？删除后无法恢复。{extra}",
            "确认删除",
            () => ExecuteDeleteAsync(id, name, nextId));
    }

    private async Task ExecuteDeleteAsync(long id, string name, long nextId)
    {
        IsBusy = true;
        try
        {
            await _recipeService.DeleteAsync(id);
            _toast.Success($"配方「{name}」已删除");
            await _logService.InfoAsync($"删除配方「{name}」", LogSource);

            _editingRecipeId = 0;
            IsDraftNew = false;
            ClearEditor();
            await ReloadAfterChangeAsync(nextId);
        }
        catch (Exception ex)
        {
            string msg = $"删除配方「{name}」失败：{ex.Message}";
            ErrorText = msg;
            _toast.Error(msg);
            await _logService.ErrorAsync(msg, LogSource);
        }
        finally
        {
            IsBusy = false;
        }
    }

    // ===== 确认遮罩 =====

    private void ShowConfirm(string title, string message, string buttonText, Func<Task> action)
    {
        ConfirmTitle = title;
        ConfirmMessage = message;
        ConfirmButtonText = buttonText;
        _confirmAction = action;
        IsConfirmVisible = true;
    }

    /// <summary>确认遮罩：确认按钮。</summary>
    [RelayCommand]
    private async Task ConfirmOkAsync()
    {
        var action = _confirmAction;
        _confirmAction = null;
        IsConfirmVisible = false;
        if (action is not null)
        {
            await action();
        }
    }

    /// <summary>确认遮罩：取消按钮。</summary>
    [RelayCommand]
    private void ConfirmCancel()
    {
        _confirmAction = null;
        IsConfirmVisible = false;
    }

    // ===== 内部：保存 / 启用 / 删除后刷新列表并载入指定配方 =====

    private async Task ReloadAfterChangeAsync(long selectId)
    {
        var recipes = await _recipeService.GetRecipesAsync();
        FillRecipes(recipes);
        UpdateActiveSummary();

        if (selectId > 0)
        {
            var target = Recipes.FirstOrDefault(r => r.Id == selectId);
            SetSelectionSilently(target);
            if (target is not null)
            {
                await LoadEditorAsync(target.Id);
            }
            else
            {
                IsDraftNew = false;
                ClearEditor();
            }
        }
        else
        {
            IsDraftNew = false;
            SetSelectionSilently(null);
            ClearEditor();
        }
    }
}
