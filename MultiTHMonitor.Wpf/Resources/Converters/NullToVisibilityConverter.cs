using System;
using System.Globalization;
using System.Windows;
using System.Windows.Data;

namespace MultiTHMonitor.Wpf.Resources.Converters;

/// <summary>
/// 将 null 值转换为 Collapsed，非 null 转换为 Visible。
/// 用于「有无弹窗内容」控制遮罩层显隐。
/// </summary>
public class NullToVisibilityConverter : IValueConverter
{
    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
        => value is null ? Visibility.Collapsed : Visibility.Visible;

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture)
        => throw new NotSupportedException();
}
