using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Threading;
using DiagnosticFlashTool.App.ViewModels;

namespace DiagnosticFlashTool.App.Views;

/// <summary>承载项目配置列表和编辑入口。</summary>
public partial class ProjectConfigView : UserControl
{
    private sealed record ColumnLayout(bool Compact, bool Narrow);

    public ProjectConfigView()
    {
        InitializeComponent();
    }

    private void PageSizeChanged(object sender, SizeChangedEventArgs e)
    {
        EditorWidth.Width = new GridLength(e.NewSize.Width < 1040 ? 350 : 386);
    }

    private void ProjectsGridSizeChanged(object sender, SizeChangedEventArgs e)
    {
        if (!e.WidthChanged)
        {
            return;
        }

        var width = e.NewSize.Width;
        var compact = width < 860;
        var narrow = width < 680;
        var wide = width >= 1080;
        ProjectsGrid.Tag = new ColumnLayout(compact, narrow);
        Summary.Visibility = width < 720 ? Visibility.Collapsed : Visibility.Visible;
        EditHint.Text = narrow ? "功能请求可在项目详情中查看" : "双击项目行可查看和编辑详情";
        NameColumn.Header = compact ? "项目名称 / BOOT 配置" : "项目名称";
        ProtocolColumn.Header = compact ? "协议 / 波特率" : "CAN 协议";
        PhysicalColumn.Header = narrow ? "物理请求 / 响应" : "物理请求";
        BootColumn.Visibility = BaudColumn.Visibility = compact ? Visibility.Collapsed : Visibility.Visible;
        FunctionalColumn.Visibility = ResponseColumn.Visibility = narrow ? Visibility.Collapsed : Visibility.Visible;
        BootColumn.Width = new DataGridLength(wide ? 176 : 135);
        BaudColumn.Width = new DataGridLength(wide ? 86 : 66);
        ProtocolColumn.Width = new DataGridLength(narrow ? 94 : compact ? 110 : wide ? 102 : 81);
        PhysicalColumn.Width = new DataGridLength(narrow || wide ? 117 : 91);
        FunctionalColumn.Width = ResponseColumn.Width = new DataGridLength(wide ? 117 : 91);
        DriverColumn.Width = ApplicationColumn.Width = new DataGridLength(narrow ? 62 : compact ? 78 : wide ? 98 : 70);

        // WPF 隐藏列时可能保留原星号列的实际宽度，按可见列重新分配余量。
        var fixedWidth = ProjectsGrid.Columns.Where(c => c != NameColumn && c.Visibility == Visibility.Visible)
            .Sum(c => c.Width.Value);
        NameColumn.Width = new DataGridLength(Math.Max(144, width - fixedWidth - 4));
    }

    private void ProjectsGrid_MouseDoubleClick(object sender, MouseButtonEventArgs e)
    {
        if (e.ChangedButton == MouseButton.Left
            && e.OriginalSource is DependencyObject source
            && ItemsControl.ContainerFromElement(ProjectsGrid, source) is DataGridRow row)
        {
            OpenDetails(row.Item, e);
        }
    }

    private void ProjectsGridPreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter && Keyboard.Modifiers == ModifierKeys.None)
        {
            OpenDetails(ProjectsGrid.SelectedItem, e);
        }
    }

    private void OpenDetails(object? item, RoutedEventArgs e)
    {
        if (item is ProjectListRow row && DataContext is ProjectConfigViewModel vm
            && ReferenceEquals(row.Project, vm.Workspace.SelectedProject) && vm.EditProjectCommand.CanExecute(null))
        {
            vm.EditProjectCommand.Execute(null);
            e.Handled = true;
        }
    }

    private void DetailsVisibilityChanged(object sender, DependencyPropertyChangedEventArgs e)
    {
        Dispatcher.InvokeAsync(() =>
        {
            if (Details.IsVisible)
            {
                Details.Fields.ScrollToTop();
                Details.NameInput.Focus();
            }
            else if (ProjectsGrid.IsVisible && ProjectsGrid.IsEnabled)
            {
                ProjectsGrid.Focus();
            }
        }, DispatcherPriority.Input);
    }

    private void NewProjectDialog_IsVisibleChanged(object sender, DependencyPropertyChangedEventArgs e)
    {
        Dispatcher.InvokeAsync(() =>
        {
            if (NewProjectDialogPanel.IsVisible)
            {
                NewProjectDialogPanel.MoveFocus(new TraversalRequest(FocusNavigationDirection.First));
            }
            else if (NewProjectButton.IsVisible && NewProjectButton.IsEnabled)
            {
                NewProjectButton.Focus();
            }
        }, DispatcherPriority.Input);
    }
}
