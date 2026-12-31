using System;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Runtime.CompilerServices;

namespace MultiTHMonitor.Core.Models
{
    public class StationData : INotifyPropertyChanged
    {
        private string _stationName = "1#站点";
        private double _temperature;
        private double _humidity;

        private double _scaleMin = 0;
        private double _scaleMax = 90;
        private double _scaleStep = 15;

        // 报警限值与启用标志：全部来自 PLC 变量表（模块N温度高限 / 低限 / 湿度高限 / 低限 / 报警启用）
        private double _tempHighLimit;
        private double _tempLowLimit;
        private double _humiHighLimit;
        private double _humiLowLimit;
        private bool _tempAlarmEnabled;
        private bool _humiAlarmEnabled;
        private bool _hasData;

        private double _outerThickness = 6;
        private double _innerThickness = 5;
        private double _outerRadiusRatio = 0.86;
        private double _innerRadiusRatio = 0.56;
        private double _innerRingGap = 8;

        public string StationName { get => _stationName; set => Set(ref _stationName, value); }

        public double Temperature
        {
            get => _temperature;
            set { if (Set(ref _temperature, value)) NotifyAlarmChanged(); }
        }

        public double Humidity
        {
            get => _humidity;
            set { if (Set(ref _humidity, value)) NotifyAlarmChanged(); }
        }

        public double ScaleMin { get => _scaleMin; set => Set(ref _scaleMin, value); }
        public double ScaleMax { get => _scaleMax; set => Set(ref _scaleMax, value); }
        public double ScaleStep { get => _scaleStep; set => Set(ref _scaleStep, value); }

        /// <summary>温度高限（℃），来自 PLC「模块N温度高限」。</summary>
        public double TempHighLimit
        {
            get => _tempHighLimit;
            set { if (Set(ref _tempHighLimit, value)) NotifyAlarmChanged(); }
        }

        /// <summary>温度低限（℃），来自 PLC「模块N温度低限」。</summary>
        public double TempLowLimit
        {
            get => _tempLowLimit;
            set { if (Set(ref _tempLowLimit, value)) NotifyAlarmChanged(); }
        }

        /// <summary>湿度高限（%RH），来自 PLC「模块N湿度高限」。</summary>
        public double HumiHighLimit
        {
            get => _humiHighLimit;
            set { if (Set(ref _humiHighLimit, value)) NotifyAlarmChanged(); }
        }

        /// <summary>湿度低限（%RH），来自 PLC「模块N湿度低限」。</summary>
        public double HumiLowLimit
        {
            get => _humiLowLimit;
            set { if (Set(ref _humiLowLimit, value)) NotifyAlarmChanged(); }
        }

        /// <summary>温度报警是否启用，来自 PLC「模块N温度报警启用」。</summary>
        public bool TempAlarmEnabled
        {
            get => _tempAlarmEnabled;
            set { if (Set(ref _tempAlarmEnabled, value)) NotifyAlarmChanged(); }
        }

        /// <summary>湿度报警是否启用，来自 PLC「模块N湿度报警启用」。</summary>
        public bool HumiAlarmEnabled
        {
            get => _humiAlarmEnabled;
            set { if (Set(ref _humiAlarmEnabled, value)) NotifyAlarmChanged(); }
        }

        /// <summary>是否已收到该站点的实时数据（未连接 / 断开时为 false，不参与报警判定）。</summary>
        public bool HasData
        {
            get => _hasData;
            set { if (Set(ref _hasData, value)) NotifyAlarmChanged(); }
        }

        public double OuterThickness { get => _outerThickness; set => Set(ref _outerThickness, value); }
        public double InnerThickness { get => _innerThickness; set => Set(ref _innerThickness, value); }
        public double OuterRadiusRatio { get => _outerRadiusRatio; set => Set(ref _outerRadiusRatio, value); }
        public double InnerRadiusRatio { get => _innerRadiusRatio; set => Set(ref _innerRadiusRatio, value); }
        public double InnerRingGap { get => _innerRingGap; set => Set(ref _innerRingGap, value); }

        /// <summary>温度是否超限报警：已启用报警且温度高于高限或低于低限。</summary>
        public bool IsTempAlarm => HasData && TempAlarmEnabled
            && (Temperature >= TempHighLimit || Temperature <= TempLowLimit);

        /// <summary>湿度是否超限报警：已启用报警且湿度高于高限或低于低限。</summary>
        public bool IsHumiAlarm => HasData && HumiAlarmEnabled
            && (Humidity >= HumiHighLimit || Humidity <= HumiLowLimit);

        /// <summary>站点是否处于报警状态（温度或湿度超限，且对应报警已启用）。</summary>
        public bool IsAlarm => IsTempAlarm || IsHumiAlarm;

        /// <summary>连接断开时复位站点数据（清除实时值并退出报警状态）。</summary>
        public void Reset()
        {
            Temperature = 0d;
            Humidity = 0d;
            HasData = false;
        }

        /// <summary>站点报警状态变化时触发（供上层统计报警数量）。</summary>
        public event EventHandler? AlarmStateChanged;

        public event PropertyChangedEventHandler? PropertyChanged;

        protected bool Set<T>(ref T field, T value, [CallerMemberName] string? name = null)
        {
            if (Equals(field, value)) return false;
            field = value;
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
            return true;
        }

        private void NotifyAlarmChanged()
        {
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(IsTempAlarm)));
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(IsHumiAlarm)));
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(IsAlarm)));
            AlarmStateChanged?.Invoke(this, EventArgs.Empty);
        }
    }

    /// <summary>系统日志条目</summary>
    public class SystemLogItem
    {
        public DateTime Time { get; set; }
        public string Message { get; set; } = string.Empty;
        public string TimeText => Time.ToString("yyyy-MM-dd HH:mm:ss");
    }

    /// <summary>趋势图图例勾选项</summary>
    public class TrendLegendItem : INotifyPropertyChanged
    {
        private bool _isChecked;
        private string _title = string.Empty;
        private string _colorHex = "#22D4E6";

        public string Title { get => _title; set { _title = value; OnPropertyChanged(); } }
        public string ColorHex { get => _colorHex; set { _colorHex = value; OnPropertyChanged(); } }
        public bool IsChecked { get => _isChecked; set { _isChecked = value; OnPropertyChanged(); } }

        public event PropertyChangedEventHandler? PropertyChanged;
        private void OnPropertyChanged([CallerMemberName] string? n = null)
            => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(n));
    }

    /// <summary>趋势采样点</summary>
    public class TrendPoint
    {
        public DateTime Time { get; set; }
        public double Value { get; set; }
        public string SeriesKey { get; set; } = string.Empty;
    }

    /// <summary>
    /// 实时趋势曲线序列：一条曲线对应一个站点的一项指标（温度/湿度）。
    /// 采样点集合支持变化通知，供趋势图控件监听重绘。
    /// </summary>
    public class TrendSeries : INotifyPropertyChanged
    {
        private string _title = string.Empty;
        private string _colorHex = "#22D4E6";
        private bool _isVisible = true;

        /// <summary>序列标题（如"1#站点温度"）。</summary>
        public string Title { get => _title; set { _title = value; OnPropertyChanged(); } }

        /// <summary>曲线颜色。</summary>
        public string ColorHex { get => _colorHex; set { _colorHex = value; OnPropertyChanged(); } }

        /// <summary>是否显示该曲线（由图例勾选控制）。</summary>
        public bool IsVisible { get => _isVisible; set { _isVisible = value; OnPropertyChanged(); } }

        /// <summary>采样点集合（最多保留最近 N 个点）。</summary>
        public ObservableCollection<TrendPoint> Points { get; } = new();

        public event PropertyChangedEventHandler? PropertyChanged;
        private void OnPropertyChanged([CallerMemberName] string? n = null)
            => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(n));

        /// <summary>追加一个采样点，超过最大长度时丢弃最旧的。</summary>
        public void AddPoint(DateTime time, double value, int maxCount = 60)
        {
            Points.Add(new TrendPoint { Time = time, Value = value, SeriesKey = Title });
            while (Points.Count > maxCount)
                Points.RemoveAt(0);
        }
    }
}