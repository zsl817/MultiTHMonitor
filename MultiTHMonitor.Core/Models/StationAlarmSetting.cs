using System.ComponentModel;
using System.Runtime.CompilerServices;

namespace MultiTHMonitor.Core.Models;

/// <summary>
/// 站点（采集模块）报警参数显示模型：温度/湿度实时值、高低温限值、报警启用、四路报警状态灯、站点整体状态。
/// 状态判定规则：启用报警且实时值达到/超过高限或达到/低于低限（或 PLC 状态字对应位为 1）时判定为报警（红色），
/// 未启用时显示灰色“未启用”，未收到数据时显示灰色“未连接”。
/// </summary>
public class StationAlarmSetting : INotifyPropertyChanged
{
    /// <summary>状态颜色：未连接 / 无数据（灰）。</summary>
    public const string NoDataColor = "#5A6B80";

    /// <summary>状态颜色：已连接但未启用报警（灰蓝）。</summary>
    public const string DisabledColor = "#4C6284";

    /// <summary>状态颜色：正常（绿）。</summary>
    public const string NormalColor = "#3AE374";

    /// <summary>状态颜色：报警（红）。</summary>
    public const string AlarmColor = "#FF4D4F";

    private const string ValueNormalColor = "#EAF3FF";
    private const string NoDataBg = "#335A6B80";
    private const string DisabledBg = "#334C6284";
    private const string NormalBg = "#2E3AE374";
    private const string AlarmBg = "#33FF4D4F";

    private string _stationName = string.Empty;
    private double _temperature;
    private double _humidity;
    private double _tempHighLimit;
    private double _tempLowLimit;
    private double _humiHighLimit;
    private double _humiLowLimit;
    private bool _tempAlarmEnabled;
    private bool _humiAlarmEnabled;
    private bool _hasData;

    // PLC 状态字寄存器里的报警位（bit0~bit3），与本地越限判定取“或”
    private bool _plcTempHigh;
    private bool _plcTempLow;
    private bool _plcHumiHigh;
    private bool _plcHumiLow;

    /// <summary>是否正在编辑限值输入框（编辑期间不覆盖界面输入，避免采集快照每秒刷新打断输入）。</summary>
    private bool _isLimitEditing;

    /// <summary>站点名称（如“1#站点”）。</summary>
    public string StationName { get => _stationName; set => Set(ref _stationName, value); }

    /// <summary>当前温度实时值（℃）。</summary>
    public double Temperature
    {
        get => _temperature;
        set
        {
            if (Set(ref _temperature, value))
            {
                NotifyDerived();
            }
        }
    }

    /// <summary>当前湿度实时值（%RH）。</summary>
    public double Humidity
    {
        get => _humidity;
        set
        {
            if (Set(ref _humidity, value))
            {
                NotifyDerived();
            }
        }
    }

    /// <summary>温度高限（℃）。</summary>
    public double TempHighLimit
    {
        get => _tempHighLimit;
        set
        {
            if (Set(ref _tempHighLimit, value))
            {
                NotifyDerived();
            }
        }
    }

    /// <summary>温度低限（℃）。</summary>
    public double TempLowLimit
    {
        get => _tempLowLimit;
        set
        {
            if (Set(ref _tempLowLimit, value))
            {
                NotifyDerived();
            }
        }
    }

    /// <summary>湿度高限（%RH）。</summary>
    public double HumiHighLimit
    {
        get => _humiHighLimit;
        set
        {
            if (Set(ref _humiHighLimit, value))
            {
                NotifyDerived();
            }
        }
    }

    /// <summary>湿度低限（%RH）。</summary>
    public double HumiLowLimit
    {
        get => _humiLowLimit;
        set
        {
            if (Set(ref _humiLowLimit, value))
            {
                NotifyDerived();
            }
        }
    }

    /// <summary>温度报警是否启用（PLC 报警启用标志）。</summary>
    public bool TempAlarmEnabled
    {
        get => _tempAlarmEnabled;
        set
        {
            if (Set(ref _tempAlarmEnabled, value))
            {
                NotifyDerived();
            }
        }
    }

    /// <summary>湿度报警是否启用（PLC 报警启用标志）。</summary>
    public bool HumiAlarmEnabled
    {
        get => _humiAlarmEnabled;
        set
        {
            if (Set(ref _humiAlarmEnabled, value))
            {
                NotifyDerived();
            }
        }
    }

    /// <summary>是否正在编辑限值输入框。</summary>
    public bool IsLimitEditing => _isLimitEditing;

    /// <summary>开始编辑限值：暂停用采集快照覆盖限值显示。</summary>
    public void BeginLimitEdit() => _isLimitEditing = true;

    /// <summary>结束编辑限值：恢复采集快照对限值的刷新。</summary>
    public void EndLimitEdit() => _isLimitEditing = false;

    /// <summary>是否已收到 PLC 实时数据（false 时状态灯显示灰色“未连接”）。</summary>
    public bool HasData
    {
        get => _hasData;
        set
        {
            if (Set(ref _hasData, value))
            {
                NotifyDerived();
            }
        }
    }

    /// <summary>更新 PLC 状态字里的四路报警位（bit0 温度高 / bit1 温度低 / bit2 湿度高 / bit3 湿度低）。</summary>
    public void ApplyPlcStatus(bool tempHigh, bool tempLow, bool humiHigh, bool humiLow)
    {
        if (_plcTempHigh == tempHigh && _plcTempLow == tempLow
            && _plcHumiHigh == humiHigh && _plcHumiLow == humiLow)
        {
            return;
        }

        _plcTempHigh = tempHigh;
        _plcTempLow = tempLow;
        _plcHumiHigh = humiHigh;
        _plcHumiLow = humiLow;
        NotifyDerived();
    }

    // ===== 报警状态：报警启用 + 实时值越限（本地判定），或 PLC 状态位为 1 =====

    /// <summary>温度是否越限（高限 / 低限）。</summary>
    public bool TempOutOfRange => _hasData && _tempAlarmEnabled
        && (_temperature >= _tempHighLimit || _temperature <= _tempLowLimit);

    /// <summary>湿度是否越限（高限 / 低限）。</summary>
    public bool HumiOutOfRange => _hasData && _humiAlarmEnabled
        && (_humidity >= _humiHighLimit || _humidity <= _humiLowLimit);

    /// <summary>温度高报警是否触发。</summary>
    public bool TempHighActive => _plcTempHigh
        || (_hasData && _tempAlarmEnabled && _temperature >= _tempHighLimit);

    /// <summary>温度低报警是否触发。</summary>
    public bool TempLowActive => _plcTempLow
        || (_hasData && _tempAlarmEnabled && _temperature <= _tempLowLimit);

    /// <summary>湿度高报警是否触发。</summary>
    public bool HumiHighActive => _plcHumiHigh
        || (_hasData && _humiAlarmEnabled && _humidity >= _humiHighLimit);

    /// <summary>湿度低报警是否触发。</summary>
    public bool HumiLowActive => _plcHumiLow
        || (_hasData && _humiAlarmEnabled && _humidity <= _humiLowLimit);

    // ===== 状态灯颜色与文字 =====

    public string TempHighLightColor => LightColor(TempHighActive, _tempAlarmEnabled);
    public string TempLowLightColor => LightColor(TempLowActive, _tempAlarmEnabled);
    public string HumiHighLightColor => LightColor(HumiHighActive, _humiAlarmEnabled);
    public string HumiLowLightColor => LightColor(HumiLowActive, _humiAlarmEnabled);

    public string TempHighLightText => LightText(TempHighActive, _tempAlarmEnabled);
    public string TempLowLightText => LightText(TempLowActive, _tempAlarmEnabled);
    public string HumiHighLightText => LightText(HumiHighActive, _humiAlarmEnabled);
    public string HumiLowLightText => LightText(HumiLowActive, _humiAlarmEnabled);

    /// <summary>实时温度显示文本（未连接显示 --）。</summary>
    public string TemperatureDisplay => _hasData ? _temperature.ToString("0.0") : "--";

    /// <summary>实时湿度显示文本（未连接显示 --）。</summary>
    public string HumidityDisplay => _hasData ? _humidity.ToString("0.0") : "--";

    /// <summary>实时温度数值颜色：越限变红。</summary>
    public string TempValueColor => TempOutOfRange ? AlarmColor : ValueNormalColor;

    /// <summary>实时湿度数值颜色：越限变红。</summary>
    public string HumiValueColor => HumiOutOfRange ? AlarmColor : ValueNormalColor;

    // ===== 站点整体状态（卡片右上角徽标）=====

    private bool AnyAlarm => TempHighActive || TempLowActive || HumiHighActive || HumiLowActive;

    private bool AnyEnabled => _tempAlarmEnabled || _humiAlarmEnabled;

    /// <summary>站点整体状态文字：未连接 / 未启用 / 正常 / 报警。</summary>
    public string StationStatusText
        => !_hasData ? "未连接" : AnyAlarm ? "报警" : !AnyEnabled ? "未启用" : "正常";

    /// <summary>站点整体状态颜色。</summary>
    public string StationStatusColor
        => !_hasData ? NoDataColor : AnyAlarm ? AlarmColor : !AnyEnabled ? DisabledColor : NormalColor;

    /// <summary>站点整体状态徽标背景色。</summary>
    public string StationStatusBg
        => !_hasData ? NoDataBg : AnyAlarm ? AlarmBg : !AnyEnabled ? DisabledBg : NormalBg;

    /// <summary>重置为未连接状态（实时值/限值归零、启用与报警状态清除、灯变灰）。</summary>
    public void Reset()
    {
        _temperature = 0d;
        _humidity = 0d;
        _tempHighLimit = 0d;
        _tempLowLimit = 0d;
        _humiHighLimit = 0d;
        _humiLowLimit = 0d;
        _tempAlarmEnabled = false;
        _humiAlarmEnabled = false;
        _plcTempHigh = false;
        _plcTempLow = false;
        _plcHumiHigh = false;
        _plcHumiLow = false;
        _hasData = false;
        _isLimitEditing = false;

        // 空属性名表示所有属性都发生变化，界面整体刷新
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(string.Empty));
    }

    private string LightColor(bool active, bool enabled)
        => !_hasData ? NoDataColor : active ? AlarmColor : enabled ? NormalColor : DisabledColor;

    private string LightText(bool active, bool enabled)
        => !_hasData ? "未连接" : active ? "报警" : enabled ? "正常" : "未启用";

    private void NotifyDerived()
    {
        OnPropertyChanged(nameof(TempOutOfRange));
        OnPropertyChanged(nameof(HumiOutOfRange));
        OnPropertyChanged(nameof(TempHighActive));
        OnPropertyChanged(nameof(TempLowActive));
        OnPropertyChanged(nameof(HumiHighActive));
        OnPropertyChanged(nameof(HumiLowActive));
        OnPropertyChanged(nameof(TempHighLightColor));
        OnPropertyChanged(nameof(TempLowLightColor));
        OnPropertyChanged(nameof(HumiHighLightColor));
        OnPropertyChanged(nameof(HumiLowLightColor));
        OnPropertyChanged(nameof(TempHighLightText));
        OnPropertyChanged(nameof(TempLowLightText));
        OnPropertyChanged(nameof(HumiHighLightText));
        OnPropertyChanged(nameof(HumiLowLightText));
        OnPropertyChanged(nameof(TemperatureDisplay));
        OnPropertyChanged(nameof(HumidityDisplay));
        OnPropertyChanged(nameof(TempValueColor));
        OnPropertyChanged(nameof(HumiValueColor));
        OnPropertyChanged(nameof(StationStatusText));
        OnPropertyChanged(nameof(StationStatusColor));
        OnPropertyChanged(nameof(StationStatusBg));
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    protected bool Set<T>(ref T field, T value, [CallerMemberName] string? name = null)
    {
        if (Equals(field, value)) return false;
        field = value;
        OnPropertyChanged(name);
        return true;
    }

    protected void OnPropertyChanged([CallerMemberName] string? name = null)
        => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
}
