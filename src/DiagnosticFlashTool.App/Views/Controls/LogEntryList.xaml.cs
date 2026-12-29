using System.Collections;
using System.Collections.Specialized;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Threading;
using DiagnosticFlashTool.App.ViewModels;
using ListBox = System.Windows.Controls.ListBox;

namespace DiagnosticFlashTool.App.Views.Controls;

/// <summary>为日志页面提供共用的条目列表。</summary>
/// <remarks>
/// 使用可绑定属性控制空状态、来源显示和自动滚动。紧凑模式支持复制选中的日志行。
/// </remarks>
public sealed partial class LogEntryList : UserControl
{
    private DataGrid? _table;
    private bool _scrollPending;

    public static readonly DependencyProperty ItemsSourceProperty = DependencyProperty.Register(
        nameof(ItemsSource), typeof(IEnumerable), typeof(LogEntryList), new PropertyMetadata(null));

    public static readonly DependencyProperty ReportErrorProperty = DependencyProperty.Register(
        nameof(ReportError), typeof(Action<Exception>), typeof(LogEntryList));

    public static readonly DependencyProperty EmptyTextProperty = DependencyProperty.Register(
        nameof(EmptyText), typeof(string), typeof(LogEntryList), new PropertyMetadata(string.Empty));

    public static readonly DependencyProperty EmptyHintTextProperty = DependencyProperty.Register(
        nameof(EmptyHintText), typeof(string), typeof(LogEntryList), new PropertyMetadata(string.Empty));

    public static readonly DependencyProperty AutoScrollEnabledProperty = DependencyProperty.Register(
        nameof(AutoScrollEnabled), typeof(bool), typeof(LogEntryList),
        new PropertyMetadata(true, (sender, _) => ((LogEntryList)sender).ScheduleTableScroll()));

    public static readonly DependencyProperty IsCompactProperty = DependencyProperty.Register(
        nameof(IsCompact), typeof(bool), typeof(LogEntryList), new PropertyMetadata(false));

    public static readonly DependencyProperty ShowProjectSourceProperty = DependencyProperty.Register(
        nameof(ShowProjectSource), typeof(bool), typeof(LogEntryList), new PropertyMetadata(false));

    public static readonly DependencyProperty VerticalScrollBarVisibilityProperty = DependencyProperty.Register(
        nameof(VerticalScrollBarVisibility), typeof(ScrollBarVisibility), typeof(LogEntryList),
        new PropertyMetadata(ScrollBarVisibility.Hidden));

    public LogEntryList()
    {
        InitializeComponent();
    }

    public IEnumerable? ItemsSource
    {
        get => (IEnumerable?)GetValue(ItemsSourceProperty);
        set => SetValue(ItemsSourceProperty, value);
    }

    public Action<Exception>? ReportError
    {
        get => (Action<Exception>?)GetValue(ReportErrorProperty);
        set => SetValue(ReportErrorProperty, value);
    }

    public string EmptyText
    {
        get => (string)GetValue(EmptyTextProperty);
        set => SetValue(EmptyTextProperty, value);
    }

    public string EmptyHintText
    {
        get => (string)GetValue(EmptyHintTextProperty);
        set => SetValue(EmptyHintTextProperty, value);
    }

    public bool AutoScrollEnabled
    {
        get => (bool)GetValue(AutoScrollEnabledProperty);
        set => SetValue(AutoScrollEnabledProperty, value);
    }

    public bool IsCompact
    {
        get => (bool)GetValue(IsCompactProperty);
        set => SetValue(IsCompactProperty, value);
    }

    public bool ShowProjectSource
    {
        get => (bool)GetValue(ShowProjectSourceProperty);
        set => SetValue(ShowProjectSourceProperty, value);
    }

    public ScrollBarVisibility VerticalScrollBarVisibility
    {
        get => (ScrollBarVisibility)GetValue(VerticalScrollBarVisibilityProperty);
        set => SetValue(VerticalScrollBarVisibilityProperty, value);
    }

    private void Table_Loaded(object sender, RoutedEventArgs e)
    {
        _table = (DataGrid)sender;
        ((INotifyCollectionChanged)_table.Items).CollectionChanged += OnRowsChanged;
        ScheduleTableScroll();
    }

    private void Table_Unloaded(object sender, RoutedEventArgs e)
    {
        var table = (DataGrid)sender;
        ((INotifyCollectionChanged)table.Items).CollectionChanged -= OnRowsChanged;
        _table = null;
    }

    private void OnRowsChanged(object? sender, NotifyCollectionChangedEventArgs e)
    {
        if (e.Action is NotifyCollectionChangedAction.Add or NotifyCollectionChangedAction.Reset)
        {
            ScheduleTableScroll();
        }
    }

    private void ScheduleTableScroll()
    {
        if (_scrollPending || !AutoScrollEnabled || _table is null)
        {
            return;
        }

        // 一次筛选或恢复显示可能连续添加多行，只在布局完成后定位一次。
        _scrollPending = true;
        Dispatcher.InvokeAsync(() =>
        {
            _scrollPending = false;
            if (AutoScrollEnabled && _table is { IsVisible: true, Items.Count: > 0 })
            {
                // 表格允许按列排序，最新记录始终取自原集合的末尾。
                _table.ScrollIntoView(ItemsSource is IList { Count: > 0 } entries ? entries[^1] : _table.Items[^1]);
            }
        }, DispatcherPriority.Background);
    }

    private void CopyEntries_CanExecute(object sender, CanExecuteRoutedEventArgs e)
    {
        e.CanExecute = sender is ListBox { SelectedItems.Count: > 0 };
        e.Handled = true;
    }

    private void CopyEntries_Executed(object sender, ExecutedRoutedEventArgs e)
    {
        if (sender is not ListBox entries || entries.SelectedItems.Count == 0)
        {
            return;
        }

        var selectedLines = entries.Items.OfType<SystemLogEntry>()
            .Where(entry => entries.SelectedItems.Contains(entry))
            .Select(entry => entry.Text);
        e.Handled = true;

        try
        {
            System.Windows.Clipboard.SetText(string.Join(Environment.NewLine, selectedLines));
        }
        catch (ExternalException ex)
        {
            CommandErrorHandler.Report(ex, ReportError);
        }
    }
}
