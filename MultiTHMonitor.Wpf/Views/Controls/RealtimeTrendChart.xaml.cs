using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Collections.Specialized;
using System.ComponentModel;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;
using MultiTHMonitor.Core.Models;

namespace MultiTHMonitor.Wpf.Views.Controls
{
    public partial class RealtimeTrendChart : UserControl
    {
        public RealtimeTrendChart()
        {
            InitializeComponent();
            SizeChanged += (_, _) => Draw();
            Loaded += (_, _) => Draw();
        }

        #region 依赖属性

        /// <summary>曲线序列集合（每条序列包含名称、颜色、采样点）。</summary>
        public static readonly DependencyProperty SeriesProperty =
            DependencyProperty.Register(nameof(Series), typeof(ObservableCollection<TrendSeries>), typeof(RealtimeTrendChart),
                new PropertyMetadata(null, OnSeriesChanged));

        public ObservableCollection<TrendSeries>? Series
        {
            get => (ObservableCollection<TrendSeries>?)GetValue(SeriesProperty);
            set => SetValue(SeriesProperty, value);
        }

        #endregion

        private static void OnSeriesChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
        {
            var chart = (RealtimeTrendChart)d;
            chart.Unsubscribe(e.OldValue as ObservableCollection<TrendSeries>);
            chart.Subscribe(e.NewValue as ObservableCollection<TrendSeries>);
            chart.ScheduleDraw();
        }

        private void Subscribe(ObservableCollection<TrendSeries>? series)
        {
            if (series is null) return;
            series.CollectionChanged += OnSeriesCollectionChanged;
            foreach (var s in series)
                SubscribeSeries(s);
        }

        private void Unsubscribe(ObservableCollection<TrendSeries>? series)
        {
            if (series is null) return;
            series.CollectionChanged -= OnSeriesCollectionChanged;
            foreach (var s in series)
                UnsubscribeSeries(s);
        }

        private void SubscribeSeries(TrendSeries s)
        {
            s.Points.CollectionChanged += OnPointsChanged;
            s.PropertyChanged += OnSeriesPropertyChanged;
        }

        private void UnsubscribeSeries(TrendSeries s)
        {
            s.Points.CollectionChanged -= OnPointsChanged;
            s.PropertyChanged -= OnSeriesPropertyChanged;
        }

        private void OnSeriesCollectionChanged(object? sender, NotifyCollectionChangedEventArgs e)
        {
            if (e.OldItems is not null)
                foreach (TrendSeries s in e.OldItems) UnsubscribeSeries(s);
            if (e.NewItems is not null)
                foreach (TrendSeries s in e.NewItems) SubscribeSeries(s);
            ScheduleDraw();
        }

        private void OnPointsChanged(object? sender, NotifyCollectionChangedEventArgs e) => ScheduleDraw();

        private void OnSeriesPropertyChanged(object? sender, PropertyChangedEventArgs e)
        {
            if (e.PropertyName is nameof(TrendSeries.IsVisible) or nameof(TrendSeries.ColorHex))
                ScheduleDraw();
        }

        /// <summary>线程安全的绘制调度：无论来自 UI 线程还是后台线程，都切回 UI 线程执行。</summary>
        private void ScheduleDraw()
        {
            if (Dispatcher.CheckAccess())
                Draw();
            else
                Dispatcher.BeginInvoke(Draw);
        }

        #region 绘制

        private void Draw()
        {
            if (ChartCanvas is null) return;
            ChartCanvas.Children.Clear();

            double w = ChartCanvas.ActualWidth;
            double h = ChartCanvas.ActualHeight;
            if (w < 80 || h < 80) return;

            var series = Series?.Where(s => s.IsVisible && s.Points.Count > 0).ToList();
            if (series is null || series.Count == 0)
            {
                DrawEmptyHint(w, h);
                return;
            }

            // Y 轴固定范围 -20~100（覆盖低温与湿度全程），刻度间隔 10
            double minV = -20;
            double maxV = 100;

            // 计算 X 轴时间范围（所有点里最早~最晚）
            DateTime minT = series.SelectMany(s => s.Points).Min(p => p.Time);
            DateTime maxT = series.SelectMany(s => s.Points).Max(p => p.Time);
            double spanSec = (maxT - minT).TotalSeconds;
            if (spanSec < 1) spanSec = 1;

            double left = 52, right = 18, top = 14, bottom = 30;
            double pw = w - left - right;
            double ph = h - top - bottom;

            var gridBrush = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#2A5C99"));
            var textBrush = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#C8D8EE"));

            // Y 轴网格 + 标签（-20~100，间隔 10，共 13 档）
            int yStep = 10;
            for (double yv = minV; yv <= maxV + 1e-9; yv += yStep)
            {
                double y = top + ph - ph * (yv - minV) / (maxV - minV);
                ChartCanvas.Children.Add(new Line
                {
                    X1 = left, Y1 = y, X2 = left + pw, Y2 = y,
                    Stroke = gridBrush, StrokeThickness = 1,
                    StrokeDashArray = new DoubleCollection { 3, 3 }
                });
                var tb = new TextBlock { Text = yv.ToString("0"), Foreground = textBrush, FontSize = 11 };
                tb.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
                Canvas.SetLeft(tb, left - tb.DesiredSize.Width - 6);
                Canvas.SetTop(tb, y - tb.DesiredSize.Height / 2);
                ChartCanvas.Children.Add(tb);
            }

            // X 轴时间网格 + 标签（6 档）
            for (int i = 0; i <= 5; i++)
            {
                double x = left + pw * i / 5.0;
                ChartCanvas.Children.Add(new Line
                {
                    X1 = x, Y1 = top, X2 = x, Y2 = top + ph,
                    Stroke = gridBrush, StrokeThickness = 1,
                    StrokeDashArray = new DoubleCollection { 3, 3 }
                });
                DateTime tt = minT.AddSeconds(spanSec * i / 5.0);
                var tb = new TextBlock { Text = tt.ToString("HH:mm:ss"), Foreground = textBrush, FontSize = 11 };
                tb.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));

                // 首尾标签向内收拢（首标签左对齐、尾标签右对齐），避免被裁剪
                double labelX;
                if (i == 0)
                    labelX = left;
                else if (i == 5)
                    labelX = left + pw - tb.DesiredSize.Width;
                else
                    labelX = x - tb.DesiredSize.Width / 2;

                Canvas.SetLeft(tb, labelX);
                Canvas.SetTop(tb, top + ph + 6);
                ChartCanvas.Children.Add(tb);
            }

            // 绘制每条曲线
            foreach (var s in series)
                DrawSeries(s, left, pw, top, ph, minV, maxV, minT, spanSec);
        }

        private void DrawSeries(TrendSeries s, double left, double pw, double top, double ph,
                                double minV, double maxV, DateTime minT, double spanSec)
        {
            var brush = new SolidColorBrush((Color)ColorConverter.ConvertFromString(s.ColorHex));
            var pts = s.Points;
            if (pts.Count < 2) return;

            var geo = new StreamGeometry();
            using (var ctx = geo.Open())
            {
                bool first = true;
                foreach (var p in pts)
                {
                    double x = left + pw * ((p.Time - minT).TotalSeconds / spanSec);
                    double y = top + ph - ph * Math.Clamp((p.Value - minV) / (maxV - minV), 0, 1);
                    if (first) { ctx.BeginFigure(new Point(x, y), false, false); first = false; }
                    else ctx.LineTo(new Point(x, y), true, false);
                }
            }
            geo.Freeze();

            ChartCanvas.Children.Add(new Path
            {
                Data = geo,
                Stroke = brush,
                StrokeThickness = 2,
                StrokeLineJoin = PenLineJoin.Round,
                StrokeEndLineCap = PenLineCap.Round,
                StrokeStartLineCap = PenLineCap.Round
            });
        }

        private void DrawEmptyHint(double w, double h)
        {
            var tb = new TextBlock
            {
                Text = "暂无趋势数据",
                Foreground = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#5A7BA0")),
                FontSize = 14
            };
            tb.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
            Canvas.SetLeft(tb, (w - tb.DesiredSize.Width) / 2);
            Canvas.SetTop(tb, (h - tb.DesiredSize.Height) / 2);
            ChartCanvas.Children.Add(tb);
        }

        #endregion
    }
}
