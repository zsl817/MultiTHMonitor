using System;
using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;

namespace MultiTHMonitor.Wpf.Views.Controls
{
    public partial class StationGaugeCard : UserControl, INotifyPropertyChanged
    {
        public event PropertyChangedEventHandler? PropertyChanged;

        private void Notify([CallerMemberName] string? name = null)
            => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));

        #region 依赖属性

        public static readonly DependencyProperty StationNameProperty =
            DependencyProperty.Register(nameof(StationName), typeof(string), typeof(StationGaugeCard),
                new PropertyMetadata("1#站点", OnChanged));

        public static readonly DependencyProperty TemperatureProperty =
            DependencyProperty.Register(nameof(Temperature), typeof(double), typeof(StationGaugeCard),
                new PropertyMetadata(0.0, OnChanged));

        public static readonly DependencyProperty HumidityProperty =
            DependencyProperty.Register(nameof(Humidity), typeof(double), typeof(StationGaugeCard),
                new PropertyMetadata(0.0, OnChanged));

        public static readonly DependencyProperty ScaleMinProperty =
            DependencyProperty.Register(nameof(ScaleMin), typeof(double), typeof(StationGaugeCard),
                new PropertyMetadata(0.0, OnChanged));

        public static readonly DependencyProperty ScaleMaxProperty =
            DependencyProperty.Register(nameof(ScaleMax), typeof(double), typeof(StationGaugeCard),
                new PropertyMetadata(90.0, OnChanged));

        public static readonly DependencyProperty ScaleStepProperty =
            DependencyProperty.Register(nameof(ScaleStep), typeof(double), typeof(StationGaugeCard),
                new PropertyMetadata(15.0, OnChanged));

        // ===== 报警限值与启用标志（来自 PLC 变量表，由监控页绑定） =====
        public static readonly DependencyProperty TempHighLimitProperty =
            DependencyProperty.Register(nameof(TempHighLimit), typeof(double), typeof(StationGaugeCard),
                new PropertyMetadata(0.0, OnChanged));

        public static readonly DependencyProperty TempLowLimitProperty =
            DependencyProperty.Register(nameof(TempLowLimit), typeof(double), typeof(StationGaugeCard),
                new PropertyMetadata(0.0, OnChanged));

        public static readonly DependencyProperty HumiHighLimitProperty =
            DependencyProperty.Register(nameof(HumiHighLimit), typeof(double), typeof(StationGaugeCard),
                new PropertyMetadata(0.0, OnChanged));

        public static readonly DependencyProperty HumiLowLimitProperty =
            DependencyProperty.Register(nameof(HumiLowLimit), typeof(double), typeof(StationGaugeCard),
                new PropertyMetadata(0.0, OnChanged));

        public static readonly DependencyProperty TempAlarmEnabledProperty =
            DependencyProperty.Register(nameof(TempAlarmEnabled), typeof(bool), typeof(StationGaugeCard),
                new PropertyMetadata(false, OnChanged));

        public static readonly DependencyProperty HumiAlarmEnabledProperty =
            DependencyProperty.Register(nameof(HumiAlarmEnabled), typeof(bool), typeof(StationGaugeCard),
                new PropertyMetadata(false, OnChanged));

        public static readonly DependencyProperty HasDataProperty =
            DependencyProperty.Register(nameof(HasData), typeof(bool), typeof(StationGaugeCard),
                new PropertyMetadata(false, OnChanged));

        public static readonly DependencyProperty OuterColorProperty =
            DependencyProperty.Register(nameof(OuterColor), typeof(Brush), typeof(StationGaugeCard),
                new PropertyMetadata(BrushFrom("#22D4E6"), OnChanged));

        public static readonly DependencyProperty WarningColorProperty =
            DependencyProperty.Register(nameof(WarningColor), typeof(Brush), typeof(StationGaugeCard),
                new PropertyMetadata(BrushFrom("#F2C94C"), OnChanged));

        public static readonly DependencyProperty AlarmColorProperty =
            DependencyProperty.Register(nameof(AlarmColor), typeof(Brush), typeof(StationGaugeCard),
                new PropertyMetadata(BrushFrom("#F24B4B"), OnChanged));

        public static readonly DependencyProperty TrackColorProperty =
            DependencyProperty.Register(nameof(TrackColor), typeof(Brush), typeof(StationGaugeCard),
                new PropertyMetadata(BrushFrom("#D8DCE2"), OnChanged));

        public static readonly DependencyProperty TempInnerColorProperty =
            DependencyProperty.Register(nameof(TempInnerColor), typeof(Brush), typeof(StationGaugeCard),
                new PropertyMetadata(BrushFrom("#22D4E6"), OnChanged));

        public static readonly DependencyProperty HumiInnerColorProperty =
            DependencyProperty.Register(nameof(HumiInnerColor), typeof(Brush), typeof(StationGaugeCard),
                new PropertyMetadata(BrushFrom("#22D4E6"), OnChanged));

        public static readonly DependencyProperty OuterThicknessProperty =
            DependencyProperty.Register(nameof(OuterThickness), typeof(double), typeof(StationGaugeCard),
                new PropertyMetadata(6.0, OnChanged));

        public static readonly DependencyProperty InnerThicknessProperty =
            DependencyProperty.Register(nameof(InnerThickness), typeof(double), typeof(StationGaugeCard),
                new PropertyMetadata(4.0, OnChanged));

        public static readonly DependencyProperty InnerRadiusRatioProperty =
            DependencyProperty.Register(nameof(InnerRadiusRatio), typeof(double), typeof(StationGaugeCard),
                new PropertyMetadata(0.56, OnChanged));

        public static readonly DependencyProperty OuterRadiusRatioProperty =
            DependencyProperty.Register(nameof(OuterRadiusRatio), typeof(double), typeof(StationGaugeCard),
                new PropertyMetadata(0.86, OnChanged));

        public static readonly DependencyProperty InnerRingGapProperty =
            DependencyProperty.Register(nameof(InnerRingGap), typeof(double), typeof(StationGaugeCard),
                new PropertyMetadata(9.0, OnChanged));

        // 站点标签底色（整体状态）
        public static readonly DependencyProperty StationTagBrushProperty =
            DependencyProperty.Register(nameof(StationTagBrush), typeof(Brush), typeof(StationGaugeCard),
                new PropertyMetadata(BrushFrom("#1CC8DC")));

        // 温度 / 湿度数值颜色（分别独立联动）
        public static readonly DependencyProperty TemperatureBrushProperty =
            DependencyProperty.Register(nameof(TemperatureBrush), typeof(Brush), typeof(StationGaugeCard),
                new PropertyMetadata(BrushFrom("#22D4E6")));

        public static readonly DependencyProperty HumidityBrushProperty =
            DependencyProperty.Register(nameof(HumidityBrush), typeof(Brush), typeof(StationGaugeCard),
                new PropertyMetadata(BrushFrom("#22D4E6")));

        #endregion

        #region CLR 包装

        public string StationName { get => (string)GetValue(StationNameProperty); set => SetValue(StationNameProperty, value); }
        public double Temperature { get => (double)GetValue(TemperatureProperty); set => SetValue(TemperatureProperty, value); }
        public double Humidity { get => (double)GetValue(HumidityProperty); set => SetValue(HumidityProperty, value); }
        public double ScaleMin { get => (double)GetValue(ScaleMinProperty); set => SetValue(ScaleMinProperty, value); }
        public double ScaleMax { get => (double)GetValue(ScaleMaxProperty); set => SetValue(ScaleMaxProperty, value); }
        public double ScaleStep { get => (double)GetValue(ScaleStepProperty); set => SetValue(ScaleStepProperty, value); }
        public double TempHighLimit { get => (double)GetValue(TempHighLimitProperty); set => SetValue(TempHighLimitProperty, value); }
        public double TempLowLimit { get => (double)GetValue(TempLowLimitProperty); set => SetValue(TempLowLimitProperty, value); }
        public double HumiHighLimit { get => (double)GetValue(HumiHighLimitProperty); set => SetValue(HumiHighLimitProperty, value); }
        public double HumiLowLimit { get => (double)GetValue(HumiLowLimitProperty); set => SetValue(HumiLowLimitProperty, value); }
        public bool TempAlarmEnabled { get => (bool)GetValue(TempAlarmEnabledProperty); set => SetValue(TempAlarmEnabledProperty, value); }
        public bool HumiAlarmEnabled { get => (bool)GetValue(HumiAlarmEnabledProperty); set => SetValue(HumiAlarmEnabledProperty, value); }
        public bool HasData { get => (bool)GetValue(HasDataProperty); set => SetValue(HasDataProperty, value); }
        public Brush OuterColor { get => (Brush)GetValue(OuterColorProperty); set => SetValue(OuterColorProperty, value); }
        public Brush WarningColor { get => (Brush)GetValue(WarningColorProperty); set => SetValue(WarningColorProperty, value); }
        public Brush AlarmColor { get => (Brush)GetValue(AlarmColorProperty); set => SetValue(AlarmColorProperty, value); }
        public Brush TrackColor { get => (Brush)GetValue(TrackColorProperty); set => SetValue(TrackColorProperty, value); }
        public Brush TempInnerColor { get => (Brush)GetValue(TempInnerColorProperty); set => SetValue(TempInnerColorProperty, value); }
        public Brush HumiInnerColor { get => (Brush)GetValue(HumiInnerColorProperty); set => SetValue(HumiInnerColorProperty, value); }
        public double OuterThickness { get => (double)GetValue(OuterThicknessProperty); set => SetValue(OuterThicknessProperty, value); }
        public double InnerThickness { get => (double)GetValue(InnerThicknessProperty); set => SetValue(InnerThicknessProperty, value); }
        public double InnerRadiusRatio { get => (double)GetValue(InnerRadiusRatioProperty); set => SetValue(InnerRadiusRatioProperty, value); }
        public double OuterRadiusRatio { get => (double)GetValue(OuterRadiusRatioProperty); set => SetValue(OuterRadiusRatioProperty, value); }
        public double InnerRingGap { get => (double)GetValue(InnerRingGapProperty); set => SetValue(InnerRingGapProperty, value); }
        public Brush StationTagBrush { get => (Brush)GetValue(StationTagBrushProperty); set => SetValue(StationTagBrushProperty, value); }
        public Brush TemperatureBrush { get => (Brush)GetValue(TemperatureBrushProperty); set => SetValue(TemperatureBrushProperty, value); }
        public Brush HumidityBrush { get => (Brush)GetValue(HumidityBrushProperty); set => SetValue(HumidityBrushProperty, value); }

        public string TemperatureText => Temperature.ToString("0.0");
        public string HumidityText => Humidity.ToString("0.0");

        #endregion

        private static void OnChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
        {
            ((StationGaugeCard)d).UpdateStatusAndRedraw();
        }

        private static SolidColorBrush BrushFrom(string hex)
            => new((Color)ColorConverter.ConvertFromString(hex));

        public StationGaugeCard()
        {
            InitializeComponent();
            Loaded += (_, _) => UpdateStatusAndRedraw();
            SizeChanged += (_, _) => UpdateStatusAndRedraw();
        }

        // ===== 状态计算：按 PLC 高/低限与报警启用判定，超限显示红色 =====
        private void UpdateStatusAndRedraw()
        {
            var normalBrush = BrushFrom("#22D4E6");

            bool tempAlarm = HasData && TempAlarmEnabled
                && (Temperature >= TempHighLimit || Temperature <= TempLowLimit);
            bool humiAlarm = HasData && HumiAlarmEnabled
                && (Humidity >= HumiHighLimit || Humidity <= HumiLowLimit);

            TemperatureBrush = tempAlarm ? AlarmColor : normalBrush;
            HumidityBrush = humiAlarm ? AlarmColor : normalBrush;

            // 站点整体标签：任一项超限报警即变红
            StationTagBrush = (tempAlarm || humiAlarm) ? AlarmColor : BrushFrom("#1CC8DC");

            // 外环为整体状态环：温度/湿度任一超限即整圈变红（醒目），内环仍各自显示温度/湿度
            Redraw(tempAlarm || humiAlarm);
            Notify(nameof(TemperatureText));
            Notify(nameof(HumidityText));
        }

        // ============================ 绘制 ============================
        /// <param name="stationAlarm">站点是否报警（温度或湿度任一超限）：整圈外环变红。</param>
        private void Redraw(bool stationAlarm = false)
        {
            if (GaugeCanvas == null) return;
            GaugeCanvas.Children.Clear();

            double w = GaugeCanvas.Width;
            double h = GaugeCanvas.Height;

            double cx = w / 2;
            double cy = h * 0.66;
            double maxR = Math.Min(w / 2, h * 0.66);
            double rOuter = maxR * OuterRadiusRatio;
            double rInnerBase = maxR * InnerRadiusRatio;

            double ToAngle(double v)
            {
                double ratio = Math.Clamp((v - ScaleMin) / (ScaleMax - ScaleMin), 0, 1);
                return 180 - ratio * 180;
            }

            // 外环颜色：未取到数据 = 暗蓝底轨（不显示状态）；报警 = 整圈红色；正常 = 整圈青色
            Brush outerBrush = !HasData
                ? BrushFrom("#123A6B")
                : (stationAlarm ? AlarmColor : OuterColor);

            // 1) 外环整圈（从 0 刻度到满刻度连贯绘制，不再按限值分段）
            DrawArc(cx, cy, rOuter, OuterThickness, outerBrush, 180, 0, PenLineCap.Flat);

            // 2) 刻度凸块 + 数字（刻度颜色跟随外环）
            int segs = (int)Math.Round((ScaleMax - ScaleMin) / ScaleStep);
            for (int i = 0; i <= segs; i++)
            {
                double val = ScaleMin + i * ScaleStep;
                double deg = ToAngle(val);
                double rad = deg * Math.PI / 180;
                double px = cx + rOuter * Math.Cos(rad);
                double py = cy - rOuter * Math.Sin(rad);

                double tickSize = OuterThickness + 1;
                var rect = new Rectangle
                {
                    Width = tickSize,
                    Height = tickSize,
                    Fill = outerBrush,
                    RadiusX = 1,
                    RadiusY = 1,
                    RenderTransformOrigin = new Point(0.5, 0.5),
                    RenderTransform = new RotateTransform(-(90 - deg))
                };
                Canvas.SetLeft(rect, px - rect.Width / 2);
                Canvas.SetTop(rect, py - rect.Height / 2);
                GaugeCanvas.Children.Add(rect);

                double lr = rOuter - OuterThickness / 2 - 13;
                double lx = cx + lr * Math.Cos(rad);
                double ly = cy - lr * Math.Sin(rad);
                var tb = new TextBlock
                {
                    Text = val.ToString("0"),
                    Foreground = BrushFrom("#D6E4F5"),
                    FontSize = 11.5
                };
                tb.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
                Canvas.SetLeft(tb, lx - tb.DesiredSize.Width / 2);
                Canvas.SetTop(tb, ly - tb.DesiredSize.Height / 2);
                GaugeCanvas.Children.Add(tb);
            }

            // 5) 两条细内环线：温度 + 湿度
            double rTemp = rInnerBase;
            double rHumi = rInnerBase - InnerThickness - InnerRingGap;

            double tempSpan = 180 * Math.Clamp((Temperature - ScaleMin) / (ScaleMax - ScaleMin), 0, 1);
            double humiSpan = 180 * Math.Clamp((Humidity - ScaleMin) / (ScaleMax - ScaleMin), 0, 1);

            var innerTrack = BrushFrom("#123A6B");
            DrawArc(cx, cy, rTemp, InnerThickness, innerTrack, 180, 0, PenLineCap.Round);
            DrawArc(cx, cy, rHumi, InnerThickness, innerTrack, 180, 0, PenLineCap.Round);

            // 温度内环颜色也可跟状态变，或保持 TempInnerColor；这里用独立实时颜色
            DrawArc(cx, cy, rTemp, InnerThickness, TemperatureBrush, 180, 180 - tempSpan, PenLineCap.Round);
            DrawArc(cx, cy, rHumi, InnerThickness, HumidityBrush, 180, 180 - humiSpan, PenLineCap.Round);
        }

        private void DrawArc(double cx, double cy, double r, double thickness, Brush brush,
                             double startDeg, double endDeg, PenLineCap cap)
        {
            double diff = Math.Abs(startDeg - endDeg);
            if (diff < 0.1) return;

            double sRad = startDeg * Math.PI / 180;
            double eRad = endDeg * Math.PI / 180;
            Point s = new(cx + r * Math.Cos(sRad), cy - r * Math.Sin(sRad));
            Point e = new(cx + r * Math.Cos(eRad), cy - r * Math.Sin(eRad));

            bool isLarge = diff > 180;
            SweepDirection dir = endDeg < startDeg ? SweepDirection.Clockwise : SweepDirection.Counterclockwise;

            var fig = new PathFigure { StartPoint = s };
            fig.Segments.Add(new ArcSegment(e, new Size(r, r), 0, isLarge, dir, true));
            var geo = new PathGeometry();
            geo.Figures.Add(fig);

            GaugeCanvas.Children.Add(new Path
            {
                Data = geo,
                Stroke = brush,
                StrokeThickness = thickness,
                StrokeStartLineCap = cap,
                StrokeEndLineCap = cap
            });
        }
    }
}