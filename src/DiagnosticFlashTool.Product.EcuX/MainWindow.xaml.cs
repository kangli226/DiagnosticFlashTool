using System.ComponentModel;
using System.Windows;
using DiagnosticFlashTool.Product.EcuX.ViewModels;

namespace DiagnosticFlashTool.Product.EcuX;

/// <summary>承载 ECU-X 专用工具的刷写界面。</summary>
/// <remarks>
/// 新增日志时将列表滚动到最新一项。关闭窗口时解除日志订阅并释放视图模型的会话资源。
/// </remarks>
public partial class MainWindow : Window
{
    public MainWindow()
    {
        InitializeComponent();
        var viewModel = new ProductViewModel();
        viewModel.LogEntries.CollectionChanged += LogEntries_CollectionChanged;
        DataContext = viewModel;
    }

    private void Window_Closing(object? sender, CancelEventArgs e)
    {
        if (DataContext is ProductViewModel viewModel)
        {
            viewModel.LogEntries.CollectionChanged -= LogEntries_CollectionChanged;
            viewModel.DisposeAsync().AsTask().GetAwaiter().GetResult();
        }
    }

    private void LogEntries_CollectionChanged(object? sender, System.Collections.Specialized.NotifyCollectionChangedEventArgs e)
    {
        if (LogList.Items.Count > 0)
        {
            LogList.ScrollIntoView(LogList.Items[^1]);
        }
    }
}
