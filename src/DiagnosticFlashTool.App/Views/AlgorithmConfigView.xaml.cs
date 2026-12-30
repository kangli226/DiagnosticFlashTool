using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Threading;
using DiagnosticFlashTool.App.ViewModels;

namespace DiagnosticFlashTool.App.Views;

/// <summary>处理算法表的自适应列和编辑、确认区域的键盘焦点。</summary>
public partial class AlgorithmConfigView : UserControl
{
    public AlgorithmConfigView()
    {
        InitializeComponent();
    }

    private void PageSizeChanged(object sender, SizeChangedEventArgs e)
    {
        EditorWidth.Width = new GridLength(e.NewSize.Width < 1040 ? 350 : 386);
    }

    private void TableSizeChanged(object sender, SizeChangedEventArgs e)
    {
        if (!e.WidthChanged)
        {
            return;
        }

        // 详情展开后，窄表将类型与来源并入名称，为检查结果和引用保留空间。
        var compact = e.NewSize.Width < 660;
        Table.Tag = compact;
        var visibility = compact ? Visibility.Collapsed : Visibility.Visible;
        RecheckLabel.Visibility = AddLabel.Visibility = visibility;
        Table.Columns[1].Visibility = Table.Columns[2].Visibility = visibility;
        Table.Columns[3].Width = new DataGridLength(compact ? 96 : 104);
        Table.Columns[4].Width = new DataGridLength(compact ? 72 : 78);
        // 切换可见列时 WPF 会保留旧的星号列实际宽度，显式重新分配可用空间。
        Table.Columns[0].Width = compact
            ? new DataGridLength(Math.Max(154, e.NewSize.Width - 96 - 72 - 4))
            : new DataGridLength(1, DataGridLengthUnitType.Star);
    }

    private void TableMouseDoubleClick(object sender, MouseButtonEventArgs e)
    {
        if (e.ChangedButton == MouseButton.Left && e.OriginalSource is DependencyObject source
            && ItemsControl.ContainerFromElement(Table, source) is DataGridRow row)
        {
            OpenDetails(row.Item, e);
        }
    }

    private void TablePreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter && Keyboard.Modifiers == ModifierKeys.None)
        {
            OpenDetails(Table.SelectedItem, e);
        }
    }

    private void OpenDetails(object? item, RoutedEventArgs e)
    {
        if (item is not AlgorithmItemViewModel algorithm)
        {
            return;
        }

        if (algorithm.EditCommand.CanExecute(null))
        {
            algorithm.EditCommand.Execute(null);
        }
        else if (DataContext is AlgorithmConfigViewModel { Editor: { } editor })
        {
            // 双击的第一次单击已改变选中行。保留草稿时让高亮与详情中的删除目标一致。
            Table.SelectedIndex = editor.Original is { } original ? Table.Items.IndexOf(original) : -1;
            FocusLater(editor.CanRename ? NameInput : EditorScroll);
        }
        e.Handled = true;
    }

    private void EditorChanged(object sender, DependencyPropertyChangedEventArgs e)
    {
        // 连续双击不同行时，详情面板保持可见，但滚动位置和高级配置属于上一项。
        if (e.NewValue is AlgorithmEditorViewModel editor)
        {
            EditorScroll.ScrollToTop();
            AdvancedFields.IsExpanded = false;
            FocusLater(editor.CanRename ? NameInput : EditorScroll);
        }
        else if (e.OldValue is AlgorithmEditorViewModel)
        {
            FocusLater(Table);
        }
    }

    private void DialogVisibilityChanged(object sender, DependencyPropertyChangedEventArgs e)
    {
        FocusLater(e.NewValue is true ? CancelDelete : DeleteButton);
    }

    private void FocusLater(UIElement target)
    {
        Dispatcher.InvokeAsync(() =>
        {
            if (target.IsVisible && target.IsEnabled)
            {
                target.Focus();
            }
        }, DispatcherPriority.Input);
    }
}
