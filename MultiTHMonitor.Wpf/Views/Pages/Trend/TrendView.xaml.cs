using System.Windows;
using System.Windows.Controls;
using Microsoft.Win32;
using MultiTHMonitor.ViewModel.ViewModels;

namespace MultiTHMonitor.Wpf.Views.Pages.Trend;

/// <summary>
/// 历史趋势页面：导出 CSV 时由页面弹出保存文件对话框，再把路径交回视图模型写入文件。
/// </summary>
public partial class TrendView : UserControl
{
    private TrendViewModel? _viewModel;

    public TrendView()
    {
        InitializeComponent();
        DataContextChanged += OnDataContextChanged;
    }

    private void OnDataContextChanged(object sender, DependencyPropertyChangedEventArgs e)
    {
        if (_viewModel is not null)
        {
            _viewModel.ExportRequested -= OnExportRequested;
        }

        _viewModel = DataContext as TrendViewModel;
        if (_viewModel is not null)
        {
            _viewModel.ExportRequested += OnExportRequested;
        }
    }

    /// <summary>弹出保存对话框选择 CSV 输出路径，确认后由视图模型导出。</summary>
    private async void OnExportRequested(object? sender, EventArgs e)
    {
        var vm = _viewModel;
        if (vm is null)
        {
            return;
        }

        var dialog = new SaveFileDialog
        {
            Title = "导出历史趋势数据",
            Filter = "CSV 文件 (*.csv)|*.csv",
            DefaultExt = ".csv",
            AddExtension = true,
            OverwritePrompt = true,
            FileName = $"历史趋势_{vm.ExportFileNameHint}.csv",
        };

        if (dialog.ShowDialog() == true)
        {
            await vm.ExportToFileAsync(dialog.FileName);
        }
    }
}
