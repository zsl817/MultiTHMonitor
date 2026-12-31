using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace MultiTHMonitor.ViewModel.Dialogs;

/// <summary>
/// 报警限值编辑弹窗视图模型（参数设置页点击限值后弹出）：
/// 输入新值 → 校验（必填、数字、值域、高/低限关系）→ 回调写入 PLC，
/// 写入成功后关闭弹窗，失败则保留弹窗并显示错误提示，便于修改后重试。
/// </summary>
public partial class LimitEditDialogViewModel : DialogViewModelBase
{
    private readonly double _minValue;
    private readonly double _maxValue;

    /// <summary>提交回调：参数为输入文本，返回是否写入 PLC 成功。</summary>
    private readonly Func<string, Task<bool>> _commit;

    /// <summary>附加业务校验（如高限必须大于低限）：返回错误文本，null 表示通过。</summary>
    private readonly Func<double, string?>? _validate;

    /// <summary>弹窗标题，如「修改 1#站点 温度高限」。</summary>
    public string Title { get; }

    /// <summary>站点名称。</summary>
    public string StationName { get; }

    /// <summary>参数名称，如「温度高限」。</summary>
    public string FieldLabel { get; }

    /// <summary>单位：℃ / %。</summary>
    public string Unit { get; }

    /// <summary>当前值（只读展示），如「35.0 ℃」。</summary>
    public string CurrentValueText { get; }

    /// <summary>输入提示（值域说明）。</summary>
    public string HintText { get; }

    /// <summary>输入框文本。</summary>
    [ObservableProperty]
    private string _inputText;

    /// <summary>校验或写入错误提示（空字符串表示无错误）。</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasError))]
    private string _errorText = string.Empty;

    /// <summary>是否正在写入 PLC（期间禁用输入框与按钮，防止重复提交）。</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsIdle))]
    private bool _isBusy;

    /// <summary>是否有错误提示。</summary>
    public bool HasError => !string.IsNullOrEmpty(ErrorText);

    /// <summary>是否空闲（可输入 / 可点击）。</summary>
    public bool IsIdle => !IsBusy;

    public LimitEditDialogViewModel(
        string stationName,
        string fieldLabel,
        string unit,
        double currentValue,
        double minValue,
        double maxValue,
        Func<string, Task<bool>> commit,
        Func<double, string?>? validate = null)
    {
        StationName = stationName;
        FieldLabel = fieldLabel;
        Unit = unit;
        Title = $"修改 {stationName} {fieldLabel}";
        CurrentValueText = $"{currentValue:0.0} {unit}";
        HintText = $"可输入范围 {minValue:0.0} ~ {maxValue:0.0} {unit}";
        _minValue = minValue;
        _maxValue = maxValue;
        _commit = commit;
        _validate = validate;
        _inputText = currentValue.ToString("0.0", CultureInfo.InvariantCulture);
    }

    partial void OnInputTextChanged(string value)
    {
        // 用户修改输入后清除上一次的错误提示
        if (HasError)
        {
            ErrorText = string.Empty;
        }
    }

    /// <summary>确定：校验通过后写入 PLC，成功关闭弹窗，失败保留弹窗并提示。</summary>
    [RelayCommand]
    private async Task ConfirmAsync()
    {
        if (IsBusy) return;

        var text = InputText?.Trim() ?? string.Empty;
        if (text.Length == 0)
        {
            ErrorText = "请输入数值";
            return;
        }

        if (!double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out var value)
            && !double.TryParse(text, NumberStyles.Float, CultureInfo.CurrentCulture, out value))
        {
            ErrorText = "请输入有效的数字";
            return;
        }

        if (double.IsNaN(value) || double.IsInfinity(value))
        {
            ErrorText = "请输入有效的数字";
            return;
        }

        if (value < _minValue || value > _maxValue)
        {
            ErrorText = $"数值需在 {_minValue:0.0} ~ {_maxValue:0.0} {Unit} 之间";
            return;
        }

        var businessError = _validate?.Invoke(value);
        if (!string.IsNullOrEmpty(businessError))
        {
            ErrorText = businessError;
            return;
        }

        IsBusy = true;
        try
        {
            var ok = await _commit(text);
            if (ok)
            {
                CloseCommand.Execute(null);
            }
            else
            {
                ErrorText = "写入 PLC 失败，请检查连接后重试";
            }
        }
        catch (Exception ex)
        {
            ErrorText = $"写入失败：{ex.Message}";
        }
        finally
        {
            IsBusy = false;
        }
    }

    /// <summary>取消：关闭弹窗，不做任何写入。</summary>
    [RelayCommand]
    private void Cancel() => CloseCommand.Execute(null);
}
