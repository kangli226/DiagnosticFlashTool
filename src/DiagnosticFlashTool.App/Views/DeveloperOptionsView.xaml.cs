using System.Collections.Specialized;
using System.ComponentModel;
using System.Windows;
using System.Windows.Threading;
using DiagnosticFlashTool.App.ViewModels;

namespace DiagnosticFlashTool.App.Views;

/// <summary>提供通用 UDS 调试操作与数据观察。</summary>
/// <remarks>
/// 同一页面可查看刷写进度、UDS 收发与原始 CAN 帧，也可手动发送 CAN 帧。
/// </remarks>
public partial class DeveloperOptionsView : UserControl
{
    private DeveloperOptionsViewModel? _viewModel;
    private bool _scrollPending;
    private DataGrid ActiveGrid => _viewModel?.IsUdsCommunicationView == true ? UdsGrid : CanFrameGrid;

    public DeveloperOptionsView()
    {
        InitializeComponent();
        DataContextChanged += OnDataContextChanged;
        Loaded += OnLoaded;
        Unloaded += OnUnloaded;
    }

    private void OnDataContextChanged(object sender, DependencyPropertyChangedEventArgs e)
    {
        if (IsLoaded)
        {
            AttachViewModel(e.NewValue as DeveloperOptionsViewModel);
        }
    }

    private void OnLoaded(object sender, System.Windows.RoutedEventArgs e)
    {
        AttachViewModel(DataContext as DeveloperOptionsViewModel);
        ScheduleVisibleGridScroll();
    }

    private void OnUnloaded(object sender, System.Windows.RoutedEventArgs e)
    {
        AttachViewModel(null);
    }

    private void AttachViewModel(DeveloperOptionsViewModel? viewModel)
    {
        if (ReferenceEquals(_viewModel, viewModel))
        {
            return;
        }

        if (_viewModel is not null)
        {
            _viewModel.Frames.CollectionChanged -= OnRowsChanged;
            _viewModel.Session.FlashDiagnostics.VisibleCommunications.CollectionChanged -= OnRowsChanged;
            _viewModel.PropertyChanged -= OnViewModelPropertyChanged;
        }

        _viewModel = viewModel;
        if (_viewModel is not null)
        {
            _viewModel.Frames.CollectionChanged += OnRowsChanged;
            _viewModel.Session.FlashDiagnostics.VisibleCommunications.CollectionChanged += OnRowsChanged;
            _viewModel.PropertyChanged += OnViewModelPropertyChanged;
        }
    }

    private void OnRowsChanged(object? sender, NotifyCollectionChangedEventArgs e)
    {
        if (ReferenceEquals(sender, ActiveGrid.ItemsSource))
        {
            ScheduleVisibleGridScroll();
        }
    }

    private void OnViewModelPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName is nameof(DeveloperOptionsViewModel.SelectedCommunicationView)
            or nameof(DeveloperOptionsViewModel.IsFrameAutoScrollEnabled))
        {
            ScheduleVisibleGridScroll();
        }
    }

    private void ScheduleVisibleGridScroll()
    {
        if (_scrollPending || _viewModel?.IsFrameAutoScrollEnabled != true)
        {
            return;
        }

        _scrollPending = true;
        Dispatcher.BeginInvoke(DispatcherPriority.Background, new Action(() =>
        {
            _scrollPending = false;
            if (_viewModel?.IsFrameAutoScrollEnabled != true)
            {
                return;
            }

            // 批量更新排队期间可能已经切换模式，只滚动当前表格。
            var grid = ActiveGrid;
            if (grid.IsVisible && grid.Items.Count > 0)
            {
                grid.ScrollIntoView(grid.Items[^1]);
            }
        }));
    }
}
