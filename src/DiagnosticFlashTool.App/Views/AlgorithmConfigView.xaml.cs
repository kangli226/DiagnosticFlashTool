using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Threading;

namespace DiagnosticFlashTool.App.Views;

/// <summary>处理算法表的自适应列和编辑、确认区域的键盘焦点。</summary>
public partial class AlgorithmConfigView : UserControl
{
    private UIElement? _previousFocus;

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
        // 编辑栏展开后，优先保留名称、检查、引用和操作，类型与来源合并到名称下方。
        var compact = e.NewSize.Width < 670;
        Table.Tag = compact;
        Table.Columns[1].Visibility = Table.Columns[2].Visibility = compact ? Visibility.Collapsed : Visibility.Visible;
        Table.Columns[3].Width = new DataGridLength(compact ? 96 : 104);
        Table.Columns[4].Width = new DataGridLength(compact ? 72 : 78);
        Table.Columns[5].Width = new DataGridLength(136);
        // 切换可见列时 WPF 会保留旧的星号列实际宽度，显式重新分配可用空间。
        Table.Columns[0].Width = compact
            ? new DataGridLength(Math.Max(154, e.NewSize.Width - 96 - 72 - 136 - 4))
            : new DataGridLength(1, DataGridLengthUnitType.Star);
    }

    private void EditorVisibilityChanged(object sender, DependencyPropertyChangedEventArgs e)
    {
        if (e.NewValue is true)
        {
            EditorScroll.ScrollToTop();
            AdvancedFields.IsExpanded = false;
            FocusLater(NameInput.IsEnabled ? NameInput : EditorScroll);
        }
        else
        {
            FocusLater(Table);
        }
    }

    private void DialogVisibilityChanged(object sender, DependencyPropertyChangedEventArgs e)
    {
        if (e.NewValue is true)
        {
            _previousFocus = Keyboard.FocusedElement as UIElement;
            FocusLater(sender == CopyDialog ? SourceProject : CancelDelete);
        }
        else
        {
            FocusLater(_previousFocus ?? Table);
            _previousFocus = null;
        }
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
