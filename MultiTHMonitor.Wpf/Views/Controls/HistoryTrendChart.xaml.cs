using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;
using MultiTHMonitor.Core.Models;

namespace MultiTHMonitor.Wpf.Views.Controls;

/// <summary>
/// 历史趋势图自绘控件：
/// <para>· 依据 <see cref="Snapshot"/>（HistoryChartSnapshot）绘制坐标网格、报警时段阴影、
/// 高/低限参考虚线、站点均值曲线（非原始粒度叠加最小~最大包络带）与定位线；</para>
/// <para>· 鼠标悬停显示十字光标与浮层（各可见站点数值、超限标红、限值参考）；</para>
/// <para>· 断线/未采集造成的时间空档曲线自动断开，不拉直线。</para>
/// </summary>
public partial class HistoryTrendChart : UserControl
{
    private const double PadLeft = 54;
    private const double PadRight = 68;
    private const double PadTop = 16;
    private const double PadBottom = 28;

    private static readonly Brush GridBrush = Freeze(new SolidColorBrush(Color.FromArgb(92, 42, 92, 153)));
    private static readonly Brush AxisTextBrush = Freeze(new SolidColorBrush(Color.FromRgb(0x7F, 0x9C, 0xBE)));
    private static readonly Brush EmptyTextBrush = Freeze(new SolidColorBrush(Color.FromRgb(0x5A, 0x7B, 0xA0)));
    private static readonly Brush TooltipTextBrush = Freeze(new SolidColorBrush(Color.FromRgb(0xE6, 0xF0, 0xFC)));
    private static readonly Brush TooltipMutedBrush = Freeze(new SolidColorBrush(Color.FromRgb(0x8F, 0xB0, 0xD4)));
    private static readonly Brush AlarmTextBrush = Freeze(new SolidColorBrush(Color.FromRgb(0xFF, 0x7A, 0x7A)));
    private static readonly Brush HighLimitBrush = Freeze(new SolidColorBrush(Color.FromRgb(0xFF, 0xB4, 0x54)));
    private static readonly Brush LowLimitBrush = Freeze(new SolidColorBrush(Color.FromRgb(0x5C, 0xC8, 0xFF)));
    private static readonly Brush BandFillBrush = Freeze(new SolidColorBrush(Color.FromArgb(28, 255, 77, 79)));
    private static readonly Brush BandLineBrush = Freeze(new SolidColorBrush(Color.FromArgb(140, 255, 77, 79)));
    private static readonly Brush BandCornerBrush = Freeze(new SolidColorBrush(Color.FromRgb(0xFF, 0x7A, 0x7A)));
    private static readonly Brush HighlightBrush = Freeze(new SolidColorBrush(Color.FromRgb(0xFF, 0xB0, 0x20)));
    private static readonly Brush CrosshairBrush = Freeze(new SolidColorBrush(Color.FromArgb(120, 160, 190, 225)));

    private HistoryChartSnapshot? _snapshot;
    private double _plotLeft;
    private double _plotTop;
    private double _plotWidth;
    private double _plotHeight;
    private double _yMin;
    private double _yMax;

    /// <summary>图表绘制快照（依赖属性，由 TrendViewModel 赋值）。</summary>
    public static readonly DependencyProperty SnapshotProperty = DependencyProperty.Register(
        nameof(Snapshot),
        typeof(HistoryChartSnapshot),
        typeof(HistoryTrendChart),
        new PropertyMetadata(null, OnSnapshotChanged));

    /// <summary>获取或设置图表绘制快照。</summary>
    public HistoryChartSnapshot? Snapshot
    {
        get => (HistoryChartSnapshot?)GetValue(SnapshotProperty);
        set => SetValue(SnapshotProperty, value);
    }

    public HistoryTrendChart()
    {
        InitializeComponent();
        SizeChanged += (_, _) => Redraw();
        Loaded += (_, _) => Redraw();
    }

    private static void OnSnapshotChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        var chart = (HistoryTrendChart)d;
        chart._snapshot = e.NewValue as HistoryChartSnapshot;
        chart.Redraw();
    }

    private static T Freeze<T>(T freezable) where T : Freezable
    {
        freezable.Freeze();
        return freezable;
    }

    // ===== 基础绘制 =====

    /// <summary>清空悬停状态并完整重绘。</summary>
    private void Redraw()
    {
        if (ChartCanvas is null)
        {
            return;
        }

        OverlayCanvas.Children.Clear();
        Tooltip.Visibility = Visibility.Collapsed;
        ChartCanvas.Children.Clear();

        double w = ChartCanvas.ActualWidth;
        double h = ChartCanvas.ActualHeight;
        if (w < 80 || h < 60)
        {
            return;
        }

        var snapshot = _snapshot ?? Snapshot;
        if (snapshot is null)
        {
            return;
        }

        _plotLeft = PadLeft;
        _plotTop = PadTop;
        _plotWidth = Math.Max(10, w - PadLeft - PadRight);
        _plotHeight = Math.Max(10, h - PadTop - PadBottom);

        var visible = snapshot.Series?.Where(s => s.IsVisible).ToList() ?? new List<HistoryChartSeries>();
        var drawable = visible.Where(s => s.Points is { Count: > 0 }).ToList();
        if (drawable.Count == 0)
        {
            DrawEmpty(w, h, string.IsNullOrWhiteSpace(snapshot.EmptyText) ? "暂无历史数据" : snapshot.EmptyText);
            return;
        }

        bool isHumi = snapshot.Metric == "humi";
        double spanSeconds = (snapshot.To - snapshot.From).TotalSeconds;
        if (spanSeconds <= 0)
        {
            spanSeconds = 1;
        }

        // ① 数值范围：数据（含包络）+ 参考限值
        double dataMin = double.MaxValue;
        double dataMax = double.MinValue;
        foreach (var series in drawable)
        {
            foreach (var p in series.Points)
            {
                double avg = AvgValue(p, isHumi);
                double low = snapshot.IsRaw ? avg : MinValue(p, isHumi);
                double high = snapshot.IsRaw ? avg : MaxValue(p, isHumi);
                if (low < dataMin) dataMin = low;
                if (high > dataMax) dataMax = high;
            }
        }

        var reference = snapshot.ReferenceLimit;
        double refHigh = 0, refLow = 0;
        if (reference is not null)
        {
            refHigh = isHumi ? reference.HumiHighLimit : reference.TempHighLimit;
            refLow = isHumi ? reference.HumiLowLimit : reference.TempLowLimit;
            dataMin = Math.Min(dataMin, refLow);
            dataMax = Math.Max(dataMax, refHigh);
        }

        if (dataMin == double.MaxValue)
        {
            DrawEmpty(w, h, string.IsNullOrWhiteSpace(snapshot.EmptyText) ? "暂无历史数据" : snapshot.EmptyText);
            return;
        }

        double step = NiceStep((dataMax - dataMin) / 5.0);
        _yMin = Math.Floor((dataMin - step * 0.15) / step) * step;
        _yMax = Math.Ceiling((dataMax + step * 0.15) / step) * step;
        if (_yMax - _yMin < step * 4)
        {
            _yMax = _yMin + step * 4;
        }

        double XOf(DateTime t) => _plotLeft + _plotWidth * Math.Clamp((t - snapshot.From).TotalSeconds / spanSeconds, 0, 1);
        double YOf(double value) => _plotTop + _plotHeight - _plotHeight * (value - _yMin) / (_yMax - _yMin);

        // ② 报警时段阴影（浅红底 + 左侧竖线 + 角标）
        foreach (var band in snapshot.AlarmBands)
        {
            var start = band.Start < snapshot.From ? snapshot.From : band.Start;
            var end = band.End > snapshot.To ? snapshot.To : band.End;
            if (end <= snapshot.From || start >= snapshot.To || end < start)
            {
                continue;
            }

            double x1 = XOf(start);
            double x2 = XOf(end);
            if (x2 - x1 < 2)
            {
                x2 = Math.Min(_plotLeft + _plotWidth, x1 + 2);
            }

            var rect = new Rectangle
            {
                Width = Math.Max(1, x2 - x1),
                Height = _plotHeight,
                Fill = BandFillBrush,
            };
            Canvas.SetLeft(rect, x1);
            Canvas.SetTop(rect, _plotTop);
            ChartCanvas.Children.Add(rect);

            ChartCanvas.Children.Add(new Line
            {
                X1 = x1 + 0.5,
                X2 = x1 + 0.5,
                Y1 = _plotTop,
                Y2 = _plotTop + _plotHeight,
                Stroke = BandLineBrush,
                StrokeThickness = 1,
            });

            var corner = new Polygon
            {
                Points = new PointCollection
                {
                    new Point(x1, _plotTop),
                    new Point(x1 + 9, _plotTop),
                    new Point(x1, _plotTop + 9),
                },
                Fill = BandCornerBrush,
            };
            ChartCanvas.Children.Add(corner);
        }

        // ③ 水平网格 + Y 轴刻度
        for (double v = _yMin; v <= _yMax + 1e-9; v += step)
        {
            double y = Math.Round(YOf(v)) + 0.5;
            ChartCanvas.Children.Add(new Line
            {
                X1 = _plotLeft,
                X2 = _plotLeft + _plotWidth,
                Y1 = y,
                Y2 = y,
                Stroke = GridBrush,
                StrokeThickness = 1,
                StrokeDashArray = new DoubleCollection { 3, 3 },
            });

            var label = MakeText(FormatAxisValue(v, step), AxisTextBrush, 11);
            Canvas.SetLeft(label, _plotLeft - label.DesiredSize.Width - 8);
            Canvas.SetTop(label, y - label.DesiredSize.Height / 2);
            ChartCanvas.Children.Add(label);
        }

        // ④ 垂直网格 + X 轴时间刻度（6 档）
        var span = snapshot.To - snapshot.From;
        string timeFormat;
        if (span <= TimeSpan.FromHours(24))
        {
            timeFormat = "HH:mm";
        }
        else if (span <= TimeSpan.FromDays(7))
        {
            timeFormat = "MM-dd HH:mm";
        }
        else
        {
            timeFormat = "MM-dd";
        }

        const int xTickCount = 6;
        for (int i = 0; i < xTickCount; i++)
        {
            double fraction = (double)i / (xTickCount - 1);
            double x = Math.Round(_plotLeft + _plotWidth * fraction) + 0.5;
            ChartCanvas.Children.Add(new Line
            {
                X1 = x,
                X2 = x,
                Y1 = _plotTop,
                Y2 = _plotTop + _plotHeight,
                Stroke = GridBrush,
                StrokeThickness = 1,
                StrokeDashArray = new DoubleCollection { 3, 3 },
            });

            DateTime tickTime = snapshot.From.AddSeconds(span.TotalSeconds * fraction);
            var label = MakeText(tickTime.ToString(timeFormat, CultureInfo.InvariantCulture), AxisTextBrush, 11);
            double left;
            if (i == 0)
            {
                left = _plotLeft;
            }
            else if (i == xTickCount - 1)
            {
                left = _plotLeft + _plotWidth - label.DesiredSize.Width;
            }
            else
            {
                left = x - label.DesiredSize.Width / 2;
            }

            Canvas.SetLeft(label, left);
            Canvas.SetTop(label, _plotTop + _plotHeight + 6);
            ChartCanvas.Children.Add(label);
        }

        // ⑤ 高/低限参考虚线 + 右侧数值标注
        if (reference is not null)
        {
            DrawLimitLine(refHigh, "高 " + refHigh.ToString("0.0", CultureInfo.InvariantCulture), HighLimitBrush);
            DrawLimitLine(refLow, "低 " + refLow.ToString("0.0", CultureInfo.InvariantCulture), LowLimitBrush);
        }

        // ⑥ 站点曲线（按时间空隙分段：均值线 + 非原始粒度包络带）
        double gapLimitSeconds = Math.Max(snapshot.BucketSeconds, 1) * 1.75;
        foreach (var series in drawable)
        {
            Color color = ParseColor(series.ColorHex);
            var solidBrush = new SolidColorBrush(color);
            solidBrush.Freeze();
            var bandBrush = new SolidColorBrush(Color.FromArgb(34, color.R, color.G, color.B));
            bandBrush.Freeze();

            var points = series.Points;
            var runs = SplitRuns(points, gapLimitSeconds);
            foreach (var run in runs)
            {
                if (run.Count == 1)
                {
                    double value = AvgValue(run[0], isHumi);
                    var dot = new Ellipse { Width = 5, Height = 5, Fill = solidBrush };
                    Canvas.SetLeft(dot, XOf(run[0].Time) - 2.5);
                    Canvas.SetTop(dot, YOf(value) - 2.5);
                    ChartCanvas.Children.Add(dot);
                    continue;
                }

                // 包络带（最小 ~ 最大），原始采样粒度不绘制
                if (!snapshot.IsRaw)
                {
                    var bandGeo = new StreamGeometry();
                    using (var ctx = bandGeo.Open())
                    {
                        ctx.BeginFigure(new Point(XOf(run[0].Time), YOf(MinValue(run[0], isHumi))), true, true);
                        for (int i = 1; i < run.Count; i++)
                        {
                            ctx.LineTo(new Point(XOf(run[i].Time), YOf(MinValue(run[i], isHumi))), true, true);
                        }

                        for (int i = run.Count - 1; i >= 0; i--)
                        {
                            ctx.LineTo(new Point(XOf(run[i].Time), YOf(MaxValue(run[i], isHumi))), true, true);
                        }
                    }

                    bandGeo.Freeze();
                    ChartCanvas.Children.Add(new System.Windows.Shapes.Path { Data = bandGeo, Fill = bandBrush });
                }

                // 均值折线
                var lineGeo = new StreamGeometry();
                using (var ctx = lineGeo.Open())
                {
                    ctx.BeginFigure(new Point(XOf(run[0].Time), YOf(AvgValue(run[0], isHumi))), false, false);
                    for (int i = 1; i < run.Count; i++)
                    {
                        ctx.LineTo(new Point(XOf(run[i].Time), YOf(AvgValue(run[i], isHumi))), true, true);
                    }
                }

                lineGeo.Freeze();
                ChartCanvas.Children.Add(new System.Windows.Shapes.Path
                {
                    Data = lineGeo,
                    Stroke = solidBrush,
                    StrokeThickness = 1.8,
                    StrokeLineJoin = PenLineJoin.Round,
                    StrokeStartLineCap = PenLineCap.Round,
                    StrokeEndLineCap = PenLineCap.Round,
                });
            }

            // 末端圆点
            var last = points[points.Count - 1];
            var endDot = new Ellipse { Width = 5.2, Height = 5.2, Fill = solidBrush };
            Canvas.SetLeft(endDot, XOf(last.Time) - 2.6);
            Canvas.SetTop(endDot, YOf(AvgValue(last, isHumi)) - 2.6);
            ChartCanvas.Children.Add(endDot);
        }

        // ⑦ 报警事件定位线
        if (snapshot.HighlightTime is DateTime highlight && highlight >= snapshot.From && highlight <= snapshot.To)
        {
            double hx = XOf(highlight);
            var dash = new Line
            {
                X1 = hx,
                X2 = hx,
                Y1 = _plotTop,
                Y2 = _plotTop + _plotHeight,
                Stroke = HighlightBrush,
                StrokeThickness = 1.4,
                StrokeDashArray = new DoubleCollection { 4, 4 },
            };
            ChartCanvas.Children.Add(dash);

            var marker = new Ellipse { Width = 6, Height = 6, Fill = HighlightBrush };
            Canvas.SetLeft(marker, hx - 3);
            Canvas.SetTop(marker, _plotTop - 3);
            ChartCanvas.Children.Add(marker);
        }

        void DrawLimitLine(double yValue, string text, Brush brush)
        {
            double y = YOf(yValue);
            if (y < _plotTop || y > _plotTop + _plotHeight)
            {
                return;
            }

            ChartCanvas.Children.Add(new Line
            {
                X1 = _plotLeft,
                X2 = _plotLeft + _plotWidth,
                Y1 = y,
                Y2 = y,
                Stroke = brush,
                StrokeThickness = 1.3,
                StrokeDashArray = new DoubleCollection { 6, 5 },
            });

            var label = MakeText(text, brush, 11);
            Canvas.SetLeft(label, _plotLeft + _plotWidth + 8);
            Canvas.SetTop(label, Math.Clamp(y - label.DesiredSize.Height / 2, _plotTop + 2, _plotTop + _plotHeight - label.DesiredSize.Height - 2));
            ChartCanvas.Children.Add(label);
        }
    }

    private void DrawEmpty(double w, double h, string text)
    {
        var hint = MakeText(text, EmptyTextBrush, 13);
        Canvas.SetLeft(hint, (w - hint.DesiredSize.Width) / 2);
        Canvas.SetTop(hint, (h - hint.DesiredSize.Height) / 2);
        ChartCanvas.Children.Add(hint);
    }

    private static TextBlock MakeText(string text, Brush brush, double fontSize)
    {
        var block = new TextBlock
        {
            Text = text,
            Foreground = brush,
            FontSize = fontSize,
            FontFamily = new FontFamily("Microsoft YaHei UI, Segoe UI"),
        };
        block.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
        return block;
    }

    // ===== 悬停交互 =====

    private void Root_MouseMove(object sender, MouseEventArgs e)
    {
        var snapshot = _snapshot ?? Snapshot;
        if (snapshot is null || ChartCanvas.ActualWidth < 80)
        {
            return;
        }

        var pos = e.GetPosition(Root);
        if (pos.X < _plotLeft || pos.X > _plotLeft + _plotWidth || pos.Y < _plotTop || pos.Y > _plotTop + _plotHeight)
        {
            ClearHover();
            return;
        }

        double spanSeconds = (snapshot.To - snapshot.From).TotalSeconds;
        if (spanSeconds <= 0)
        {
            return;
        }

        DateTime hoverTime = snapshot.From.AddSeconds(Math.Clamp((pos.X - _plotLeft) / _plotWidth, 0, 1) * spanSeconds);
        double tolerance = Math.Max(1, snapshot.BucketSeconds) * 0.75;
        bool isHumi = snapshot.Metric == "humi";

        var visible = snapshot.Series?.Where(s => s.IsVisible).ToList() ?? new List<HistoryChartSeries>();
        if (visible.Count == 0)
        {
            return;
        }

        // 以第一条有数据的可见曲线为基准，吸附到最近的时间桶
        DateTime snapTime = hoverTime;
        var primary = visible.FirstOrDefault(s => s.Points is { Count: > 0 });
        if (primary is not null)
        {
            var nearest = FindNearest(primary.Points, hoverTime, tolerance);
            if (nearest is not null)
            {
                snapTime = nearest.Value.Point.Time;
            }
        }

        double snapX = _plotLeft + _plotWidth * Math.Clamp((snapTime - snapshot.From).TotalSeconds / spanSeconds, 0, 1);

        OverlayCanvas.Children.Clear();

        // 十字竖线 + 顶部橙点
        OverlayCanvas.Children.Add(new Line
        {
            X1 = snapX,
            X2 = snapX,
            Y1 = _plotTop,
            Y2 = _plotTop + _plotHeight,
            Stroke = CrosshairBrush,
            StrokeThickness = 1,
        });

        var topDot = new Ellipse { Width = 6, Height = 6, Fill = HighlightBrush };
        Canvas.SetLeft(topDot, snapX - 3);
        Canvas.SetTop(topDot, _plotTop - 3);
        OverlayCanvas.Children.Add(topDot);

        // 各可见站点最近点标记
        var rows = new List<(HistoryChartSeries Series, HistoryPoint? Point)>();
        foreach (var series in visible)
        {
            HistoryPoint? hit = null;
            if (series.Points is { Count: > 0 })
            {
                var nearest = FindNearest(series.Points, snapTime, tolerance);
                if (nearest is not null)
                {
                    hit = nearest.Value.Point;
                    double py = _plotTop + _plotHeight - _plotHeight * (AvgValue(hit, isHumi) - _yMin) / (_yMax - _yMin);
                    var marker = new Ellipse
                    {
                        Width = 7.2,
                        Height = 7.2,
                        Fill = new SolidColorBrush(ParseColor(series.ColorHex)),
                        Stroke = new SolidColorBrush(Color.FromRgb(0x0F, 0x20, 0x38)),
                        StrokeThickness = 1.5,
                    };
                    Canvas.SetLeft(marker, snapX - 3.6);
                    Canvas.SetTop(marker, py - 3.6);
                    OverlayCanvas.Children.Add(marker);
                }
            }

            rows.Add((series, hit));
        }

        ShowTooltip(snapshot, snapTime, rows, pos, isHumi, pos.X > 0 ? snapX : pos.X);
    }

    private void Root_MouseLeave(object sender, MouseEventArgs e) => ClearHover();

    private void ClearHover()
    {
        if (OverlayCanvas is not null)
        {
            OverlayCanvas.Children.Clear();
        }

        if (Tooltip is not null)
        {
            Tooltip.Visibility = Visibility.Collapsed;
        }
    }

    /// <summary>构建并定位悬停浮层：时间、可见站点数值（超限标红）与限值参考。</summary>
    private void ShowTooltip(
        HistoryChartSnapshot snapshot, DateTime time,
        List<(HistoryChartSeries Series, HistoryPoint? Point)> rows,
        Point mousePos, bool isHumi, double anchorX)
    {
        TooltipPanel.Children.Clear();

        string timeFormat = snapshot.BucketSeconds < 60 ? "MM-dd HH:mm:ss" : "MM-dd HH:mm";
        TooltipPanel.Children.Add(new TextBlock
        {
            Text = time.ToString(timeFormat, CultureInfo.InvariantCulture) + " · " + snapshot.MetricLabel,
            FontSize = 11.5,
            Foreground = TooltipMutedBrush,
            Margin = new Thickness(0, 0, 0, 4),
        });

        foreach (var (series, point) in rows)
        {
            var color = ParseColor(series.ColorHex);
            var row = new Grid { Margin = new Thickness(0, 2, 0, 0), MinWidth = 168 };
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            var left = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            left.Children.Add(new Border
            {
                Width = 8,
                Height = 8,
                CornerRadius = new CornerRadius(4),
                Background = new SolidColorBrush(color),
                Margin = new Thickness(0, 0, 6, 0),
                VerticalAlignment = VerticalAlignment.Center,
            });
            left.Children.Add(new TextBlock
            {
                Text = series.Title,
                FontSize = 12,
                Foreground = new SolidColorBrush(Color.FromRgb(0xC7, 0xDC, 0xF5)),
                VerticalAlignment = VerticalAlignment.Center,
            });

            bool missing = point is null;
            double value = 0;
            bool alarm = false;
            if (!missing)
            {
                value = AvgValue(point!, isHumi);
                alarm = IsValueAlarm(snapshot, series.ModuleNo, value);
            }

            var valueText = new TextBlock
            {
                Text = missing ? "—" : $"{value.ToString("0.0", CultureInfo.InvariantCulture)}{snapshot.Unit}",
                FontSize = 12,
                FontWeight = missing ? FontWeights.Normal : FontWeights.SemiBold,
                Foreground = missing ? TooltipMutedBrush : (alarm ? AlarmTextBrush : TooltipTextBrush),
                Margin = new Thickness(18, 0, 0, 0),
                VerticalAlignment = VerticalAlignment.Center,
            };

            Grid.SetColumn(left, 0);
            Grid.SetColumn(valueText, 1);
            row.Children.Add(left);
            row.Children.Add(valueText);
            TooltipPanel.Children.Add(row);
        }

        if (snapshot.ReferenceLimit is not null)
        {
            double high = isHumi ? snapshot.ReferenceLimit.HumiHighLimit : snapshot.ReferenceLimit.TempHighLimit;
            double low = isHumi ? snapshot.ReferenceLimit.HumiLowLimit : snapshot.ReferenceLimit.TempLowLimit;
            TooltipPanel.Children.Add(new Border
            {
                Margin = new Thickness(0, 6, 0, 0),
                Padding = new Thickness(0, 5, 0, 0),
                BorderBrush = new SolidColorBrush(Color.FromRgb(0x1E, 0x3A, 0x5C)),
                BorderThickness = new Thickness(0, 1, 0, 0),
                Child = new TextBlock
                {
                    Text = $"高限 {high.ToString("0.0", CultureInfo.InvariantCulture)}{snapshot.Unit} · 低限 {low.ToString("0.0", CultureInfo.InvariantCulture)}{snapshot.Unit}",
                    FontSize = 11,
                    Foreground = AxisTextBrush,
                },
            });
        }

        Tooltip.Visibility = Visibility.Visible;
        Tooltip.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
        double tooltipWidth = Tooltip.DesiredSize.Width;

        double totalWidth = Root.ActualWidth;
        double leftPos = anchorX + 16;
        if (leftPos + tooltipWidth > totalWidth - 8)
        {
            leftPos = anchorX - tooltipWidth - 16;
        }

        leftPos = Math.Max(8, leftPos);
        Tooltip.Margin = new Thickness(leftPos, 12, 0, 0);
    }

    // ===== 数据与数值辅助 =====

    private static bool IsValueAlarm(HistoryChartSnapshot snapshot, int moduleNo, double value)
    {
        if (!snapshot.LimitsByModule.TryGetValue(moduleNo, out var limit))
        {
            return false;
        }

        if (snapshot.Metric == "humi")
        {
            return limit.HumiAlarmEnabled && (value >= limit.HumiHighLimit || value <= limit.HumiLowLimit);
        }

        return limit.TempAlarmEnabled && (value >= limit.TempHighLimit || value <= limit.TempLowLimit);
    }

    private static double AvgValue(HistoryPoint point, bool isHumi) => isHumi ? point.AvgHumi : point.AvgTemp;

    private static double MinValue(HistoryPoint point, bool isHumi) => isHumi ? point.MinHumi : point.MinTemp;

    private static double MaxValue(HistoryPoint point, bool isHumi) => isHumi ? point.MaxHumi : point.MaxTemp;

    /// <summary>按时间空隙把点集拆成连续段（空隙超过阈值视为断线/缺测）。</summary>
    private static List<List<HistoryPoint>> SplitRuns(IReadOnlyList<HistoryPoint> points, double gapLimitSeconds)
    {
        var runs = new List<List<HistoryPoint>>();
        List<HistoryPoint>? current = null;
        DateTime previous = default;

        foreach (var point in points)
        {
            if (current is null || (point.Time - previous).TotalSeconds > gapLimitSeconds)
            {
                current = new List<HistoryPoint>();
                runs.Add(current);
            }

            current.Add(point);
            previous = point.Time;
        }

        return runs;
    }

    /// <summary>在按时间升序的点集中二分查找距目标时刻最近且在容差内的点。</summary>
    private static (HistoryPoint Point, double DiffSeconds)? FindNearest(
        IReadOnlyList<HistoryPoint> points, DateTime target, double maxDiffSeconds)
    {
        if (points.Count == 0)
        {
            return null;
        }

        int lo = 0;
        int hi = points.Count - 1;
        while (lo <= hi)
        {
            int mid = (lo + hi) / 2;
            if (points[mid].Time < target)
            {
                lo = mid + 1;
            }
            else
            {
                hi = mid - 1;
            }
        }

        HistoryPoint? best = null;
        double bestDiff = double.MaxValue;

        if (lo < points.Count)
        {
            double diff = Math.Abs((points[lo].Time - target).TotalSeconds);
            if (diff < bestDiff)
            {
                bestDiff = diff;
                best = points[lo];
            }
        }

        if (lo - 1 >= 0)
        {
            double diff = Math.Abs((points[lo - 1].Time - target).TotalSeconds);
            if (diff < bestDiff)
            {
                bestDiff = diff;
                best = points[lo - 1];
            }
        }

        if (best is null || bestDiff > maxDiffSeconds)
        {
            return null;
        }

        return (best, bestDiff);
    }

    private static double NiceStep(double raw)
    {
        if (raw <= 0 || double.IsNaN(raw) || double.IsInfinity(raw))
        {
            return 1;
        }

        double power = Math.Pow(10, Math.Floor(Math.Log10(raw)));
        double normalized = raw / power;
        double magnitude = normalized <= 1 ? 1 : normalized <= 2 ? 2 : normalized <= 2.5 ? 2.5 : normalized <= 5 ? 5 : 10;
        return magnitude * power;
    }

    private static string FormatAxisValue(double value, double step)
    {
        if (step >= 1)
        {
            return value.ToString("0.#", CultureInfo.InvariantCulture);
        }

        return value.ToString(step >= 0.1 ? "F1" : "F2", CultureInfo.InvariantCulture);
    }

    private static Color ParseColor(string? hex)
    {
        try
        {
            if (!string.IsNullOrWhiteSpace(hex) && ColorConverter.ConvertFromString(hex) is Color color)
            {
                return color;
            }
        }
        catch
        {
            // 非法颜色回退默认青色
        }

        return Color.FromRgb(0x22, 0xD4, 0xE6);
    }
}
