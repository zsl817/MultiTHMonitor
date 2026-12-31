using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;

namespace MultiTHMonitor.ViewModel.ViewModels;

/// <summary>
/// 配方编辑中的单个站点：温度/湿度高低限（以字符串保存，便于输入框直接编辑）与温湿度报警启用开关。
/// 保存前调用 <see cref="TryGetValues"/> 做数字解析、值域（温度 -50~150℃ / 湿度 0~100%）与高低限大小校验。
/// </summary>
public partial class RecipeStationEdit : ObservableObject
{
    /// <summary>温度可设置范围（℃）。</summary>
    public const double TempMin = -50d;
    public const double TempMax = 150d;

    /// <summary>湿度可设置范围（%RH）。</summary>
    public const double HumiMin = 0d;
    public const double HumiMax = 100d;

    /// <summary>默认温度高限（℃）。</summary>
    public const double DefaultTempHigh = 35d;

    /// <summary>默认温度低限（℃）。</summary>
    public const double DefaultTempLow = 5d;

    /// <summary>默认湿度高限（%RH）。</summary>
    public const double DefaultHumiHigh = 80d;

    /// <summary>默认湿度低限（%RH）。</summary>
    public const double DefaultHumiLow = 20d;

    /// <summary>模块编号（1~6）。</summary>
    public int ModuleNo { get; }

    /// <summary>站点名称，如“1#站点”。</summary>
    public string StationName { get; }

    /// <summary>温度高限输入文本。</summary>
    [ObservableProperty]
    private string _tempHighText = DefaultTempHigh.ToString("0.0", CultureInfo.InvariantCulture);

    /// <summary>温度低限输入文本。</summary>
    [ObservableProperty]
    private string _tempLowText = DefaultTempLow.ToString("0.0", CultureInfo.InvariantCulture);

    /// <summary>湿度高限输入文本。</summary>
    [ObservableProperty]
    private string _humiHighText = DefaultHumiHigh.ToString("0.0", CultureInfo.InvariantCulture);

    /// <summary>湿度低限输入文本。</summary>
    [ObservableProperty]
    private string _humiLowText = DefaultHumiLow.ToString("0.0", CultureInfo.InvariantCulture);

    /// <summary>温度报警是否启用。</summary>
    [ObservableProperty]
    private bool _tempAlarmEnabled = true;

    /// <summary>湿度报警是否启用。</summary>
    [ObservableProperty]
    private bool _humiAlarmEnabled = true;

    public RecipeStationEdit(int moduleNo)
    {
        ModuleNo = moduleNo;
        StationName = $"{moduleNo}#站点";
    }

    /// <summary>载入站点参数值（来自数据库子表）。</summary>
    public void Load(double tempHigh, double tempLow, double humiHigh, double humiLow, bool tempEnabled, bool humiEnabled)
    {
        TempHighText = tempHigh.ToString("0.0", CultureInfo.InvariantCulture);
        TempLowText = tempLow.ToString("0.0", CultureInfo.InvariantCulture);
        HumiHighText = humiHigh.ToString("0.0", CultureInfo.InvariantCulture);
        HumiLowText = humiLow.ToString("0.0", CultureInfo.InvariantCulture);
        TempAlarmEnabled = tempEnabled;
        HumiAlarmEnabled = humiEnabled;
    }

    /// <summary>恢复默认值（新建配方时使用）：35.0 / 5.0 ℃、80.0 / 20.0 %，温湿度报警均启用。</summary>
    public void ResetToDefault()
        => Load(DefaultTempHigh, DefaultTempLow, DefaultHumiHigh, DefaultHumiLow, true, true);

    /// <summary>
    /// 校验并取出站点参数值：依次校验数字格式、值域范围以及「高限必须大于低限」。
    /// </summary>
    /// <returns>true=全部合法；false=不合法，<paramref name="error"/> 为原因说明（不含站点名前缀）。</returns>
    public bool TryGetValues(
        out double tempHigh, out double tempLow,
        out double humiHigh, out double humiLow,
        out string error)
    {
        tempHigh = tempLow = humiHigh = humiLow = 0d;

        if (!TryParse(TempHighText, out tempHigh))
        {
            error = "温度高限请输入数字";
            return false;
        }

        if (!TryParse(TempLowText, out tempLow))
        {
            error = "温度低限请输入数字";
            return false;
        }

        if (!TryParse(HumiHighText, out humiHigh))
        {
            error = "湿度高限请输入数字";
            return false;
        }

        if (!TryParse(HumiLowText, out humiLow))
        {
            error = "湿度低限请输入数字";
            return false;
        }

        if (tempHigh < TempMin || tempHigh > TempMax)
        {
            error = $"温度高限需在 {TempMin:0.0} ~ {TempMax:0.0} ℃ 之间";
            return false;
        }

        if (tempLow < TempMin || tempLow > TempMax)
        {
            error = $"温度低限需在 {TempMin:0.0} ~ {TempMax:0.0} ℃ 之间";
            return false;
        }

        if (humiHigh < HumiMin || humiHigh > HumiMax)
        {
            error = $"湿度高限需在 {HumiMin:0.0} ~ {HumiMax:0.0} % 之间";
            return false;
        }

        if (humiLow < HumiMin || humiLow > HumiMax)
        {
            error = $"湿度低限需在 {HumiMin:0.0} ~ {HumiMax:0.0} % 之间";
            return false;
        }

        if (tempHigh <= tempLow)
        {
            error = $"温度高限（{tempHigh:0.0}℃）必须大于温度低限（{tempLow:0.0}℃）";
            return false;
        }

        if (humiHigh <= humiLow)
        {
            error = $"湿度高限（{humiHigh:0.0}%）必须大于湿度低限（{humiLow:0.0}%）";
            return false;
        }

        error = string.Empty;
        return true;
    }

    private static bool TryParse(string? text, out double value)
    {
        var input = text?.Trim() ?? string.Empty;
        if (!double.TryParse(input, NumberStyles.Float, CultureInfo.InvariantCulture, out value)
            && !double.TryParse(input, NumberStyles.Float, CultureInfo.CurrentCulture, out value))
        {
            return false;
        }

        return !double.IsNaN(value) && !double.IsInfinity(value);
    }
}
