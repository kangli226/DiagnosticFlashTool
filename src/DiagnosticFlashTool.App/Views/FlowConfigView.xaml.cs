using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using DiagnosticFlashTool.App.ViewModels;
using Brush = System.Windows.Media.Brush;
using Brushes = System.Windows.Media.Brushes;
using DataObject = System.Windows.DataObject;
using DragDrop = System.Windows.DragDrop;
using DragDropEffects = System.Windows.DragDropEffects;
using DragEventArgs = System.Windows.DragEventArgs;
using MouseEventArgs = System.Windows.Input.MouseEventArgs;
using Pen = System.Windows.Media.Pen;
using Point = System.Windows.Point;

namespace DiagnosticFlashTool.App.Views;

/// <summary>承载 BOOT 流程配置编辑。</summary>
/// <remarks>
/// 表格从拖动手柄开始拖放。放置后由视图模型调整步骤顺序，保存时写入 BOOT 的 <c>flow</c> 数组。
/// </remarks>
public partial class FlowConfigView : UserControl
{
    private Point? _dragStartPoint;
    private FlowStepEditorRow? _draggedFlowStep;
    private DataGridRow? _dropTargetRow;
    private DropIndicatorAdorner? _dropIndicator;

    private Point? _newFlowProjectDialogDragStart;
    private Vector _newFlowProjectDialogStartOffset;
    private UIElement? _flowStepTemplatePreviousFocus;
    private UIElement? _newFlowProjectPreviousFocus;

    public FlowConfigView()
    {
        InitializeComponent();
        // 列不继承可视树的数据上下文，显式跟随表格切换项目和草稿。
        BindingOperations.SetBinding(ParametersColumn, DataGridColumn.VisibilityProperty,
            new System.Windows.Data.Binding("DataContext.ShowAlgorithmParameters")
            {
                Source = FlowDataGrid,
                Converter = (BooleanToVisibilityConverter)FindResource("BooleanToVisibilityConverter")
            });
    }

    private void FlowStepTemplateDialogOverlay_IsVisibleChanged(
        object sender,
        DependencyPropertyChangedEventArgs e)
    {
        UpdateDialogFocus(e.NewValue is true, FlowStepTemplateComboBox, ref _flowStepTemplatePreviousFocus);
    }

    private void NewFlowProjectDialogOverlay_IsVisibleChanged(
        object sender,
        DependencyPropertyChangedEventArgs e)
    {
        if (e.NewValue is not true)
        {
            EndNewFlowProjectDialogDrag(NewFlowProjectDialogHeader);
        }
        else
        {
            NewFlowProjectDialogTransform.X = 0;
            NewFlowProjectDialogTransform.Y = 0;
        }
        UpdateDialogFocus(e.NewValue is true, NewFlowProjectNameTextBox, ref _newFlowProjectPreviousFocus);
    }

    private void UpdateDialogFocus(bool visible, UIElement firstInput, ref UIElement? previousFocus)
    {
        var target = visible ? firstInput : previousFocus;
        previousFocus = visible ? Keyboard.FocusedElement as UIElement : null;
        if (target is not null)
        {
            _ = Dispatcher.InvokeAsync(() =>
            {
                if (target.IsVisible && target.IsEnabled)
                {
                    target.Focus();
                }
            }, DispatcherPriority.Input);
        }
    }

    private void NewFlowProjectDialogHeader_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (e.LeftButton != MouseButtonState.Pressed || sender is not UIElement header)
        {
            return;
        }

        _newFlowProjectDialogDragStart = e.GetPosition(NewFlowProjectDialogOverlay);
        _newFlowProjectDialogStartOffset = new Vector(
            NewFlowProjectDialogTransform.X,
            NewFlowProjectDialogTransform.Y);
        header.CaptureMouse();
        e.Handled = true;
    }

    private void NewFlowProjectDialogHeader_MouseMove(object sender, MouseEventArgs e)
    {
        if (_newFlowProjectDialogDragStart is null || e.LeftButton != MouseButtonState.Pressed)
        {
            EndNewFlowProjectDialogDrag(sender);
            return;
        }

        var currentPosition = e.GetPosition(NewFlowProjectDialogOverlay);
        var horizontalLimit = Math.Max(
            0,
            (NewFlowProjectDialogOverlay.ActualWidth - NewFlowProjectDialogPanel.ActualWidth) / 2 - 16);
        var verticalLimit = Math.Max(
            0,
            (NewFlowProjectDialogOverlay.ActualHeight - NewFlowProjectDialogPanel.ActualHeight) / 2 - 16);

        NewFlowProjectDialogTransform.X = Math.Clamp(
            _newFlowProjectDialogStartOffset.X + currentPosition.X - _newFlowProjectDialogDragStart.Value.X,
            -horizontalLimit,
            horizontalLimit);
        NewFlowProjectDialogTransform.Y = Math.Clamp(
            _newFlowProjectDialogStartOffset.Y + currentPosition.Y - _newFlowProjectDialogDragStart.Value.Y,
            -verticalLimit,
            verticalLimit);
    }

    private void NewFlowProjectDialogHeader_MouseLeftButtonUp(object sender, MouseButtonEventArgs e)
    {
        EndNewFlowProjectDialogDrag(sender);
        e.Handled = true;
    }

    private void EndNewFlowProjectDialogDrag(object sender)
    {
        _newFlowProjectDialogDragStart = null;
        if (sender is UIElement header && header.IsMouseCaptured)
        {
            header.ReleaseMouseCapture();
        }
    }

    private void FlowDataGrid_PreviewMouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        ClearDragState();
        if (!IsDragHandle(e.OriginalSource as DependencyObject)
            || FindParent<DataGridRow>(e.OriginalSource as DependencyObject)?.Item is not FlowStepEditorRow step)
        {
            return;
        }

        _dragStartPoint = e.GetPosition(FlowDataGrid);
        _draggedFlowStep = step;
        FlowDataGrid.SelectedItem = step;
        e.Handled = true;
    }

    private void FlowDataGrid_PreviewMouseLeftButtonUp(object sender, MouseButtonEventArgs e)
    {
        ClearDragState();
    }

    private void FlowDataGrid_PreviewMouseMove(object sender, MouseEventArgs e)
    {
        if (_draggedFlowStep is null || _dragStartPoint is null)
        {
            return;
        }

        if (e.LeftButton != MouseButtonState.Pressed)
        {
            ClearDragState();
            return;
        }

        var currentPoint = e.GetPosition(FlowDataGrid);
        var horizontalDistance = Math.Abs(currentPoint.X - _dragStartPoint.Value.X);
        var verticalDistance = Math.Abs(currentPoint.Y - _dragStartPoint.Value.Y);
        if (horizontalDistance < SystemParameters.MinimumHorizontalDragDistance
            && verticalDistance < SystemParameters.MinimumVerticalDragDistance)
        {
            return;
        }

        var draggedStep = _draggedFlowStep;
        try
        {
            DragDrop.DoDragDrop(
                FlowDataGrid,
                new DataObject(typeof(FlowStepEditorRow), draggedStep),
                DragDropEffects.Move);
        }
        finally
        {
            ClearDragState();
        }
    }

    private void FlowDataGrid_DragOver(object sender, DragEventArgs e)
    {
        if (!e.Data.GetDataPresent(typeof(FlowStepEditorRow))
            || FindParent<DataGridRow>(e.OriginalSource as DependencyObject) is not { Item: FlowStepEditorRow } targetRow)
        {
            e.Effects = DragDropEffects.None;
            ClearDropIndicator();
            e.Handled = true;
            return;
        }

        var insertAfter = e.GetPosition(targetRow).Y > targetRow.ActualHeight / 2;
        ShowDropIndicator(targetRow, insertAfter);
        e.Effects = DragDropEffects.Move;
        e.Handled = true;
    }

    private void FlowDataGrid_DragLeave(object sender, DragEventArgs e)
    {
        if (sender is DataGrid dataGrid && !dataGrid.IsMouseOver)
        {
            ClearDropIndicator();
        }
    }

    private void FlowDataGrid_Drop(object sender, DragEventArgs e)
    {
        try
        {
            if (FlowDataGrid.DataContext is not FlowConfigViewModel viewModel
                || e.Data.GetData(typeof(FlowStepEditorRow)) is not FlowStepEditorRow draggedStep
                || FindParent<DataGridRow>(e.OriginalSource as DependencyObject) is not { Item: FlowStepEditorRow targetStep } targetRow)
            {
                return;
            }

            var sourceIndex = viewModel.FlowRows.IndexOf(draggedStep);
            var targetIndex = viewModel.FlowRows.IndexOf(targetStep);
            if (sourceIndex < 0 || targetIndex < 0 || ReferenceEquals(draggedStep, targetStep))
            {
                return;
            }

            if (e.GetPosition(targetRow).Y > targetRow.ActualHeight / 2)
            {
                targetIndex++;
            }

            if (sourceIndex < targetIndex)
            {
                targetIndex--;
            }

            viewModel.MoveFlowStepToIndex(draggedStep, targetIndex);
            e.Effects = DragDropEffects.Move;
            e.Handled = true;
        }
        finally
        {
            ClearDropIndicator();
        }
    }

    private void ShowDropIndicator(DataGridRow row, bool insertAfter)
    {
        if (ReferenceEquals(_dropTargetRow, row) && _dropIndicator?.InsertAfter == insertAfter)
        {
            return;
        }

        ClearDropIndicator();
        var layer = AdornerLayer.GetAdornerLayer(row);
        if (layer is null)
        {
            return;
        }

        var sourceBrush = row.TryFindResource("PrimaryBrush") as Brush;
        var brush = sourceBrush?.CloneCurrentValue() ?? Brushes.DodgerBlue;
        _dropIndicator = new DropIndicatorAdorner(row, brush, insertAfter);
        _dropTargetRow = row;
        layer.Add(_dropIndicator);
    }

    private void ClearDragState()
    {
        _dragStartPoint = null;
        _draggedFlowStep = null;
        ClearDropIndicator();
    }

    private void ClearDropIndicator()
    {
        if (_dropIndicator is not null)
        {
            AdornerLayer.GetAdornerLayer(_dropIndicator.AdornedElement)?.Remove(_dropIndicator);
        }

        _dropIndicator = null;
        _dropTargetRow = null;
    }

    private static bool IsDragHandle(DependencyObject? element)
    {
        for (var current = element; current is not null; current = GetParent(current))
        {
            if (current is FrameworkElement { Tag: "FlowDragHandle" })
            {
                return true;
            }
        }

        return false;
    }

    private static T? FindParent<T>(DependencyObject? element)
        where T : DependencyObject
    {
        for (var current = element; current is not null; current = GetParent(current))
        {
            if (current is T parent)
            {
                return parent;
            }
        }

        return null;
    }

    private static DependencyObject? GetParent(DependencyObject element)
    {
        return element switch
        {
            Visual => VisualTreeHelper.GetParent(element),
            FrameworkContentElement contentElement => contentElement.Parent,
            _ => LogicalTreeHelper.GetParent(element)
        };
    }

    /// <summary>在流程表格中标出步骤的放置位置。</summary>
    /// <remarks>
    /// 装饰层随目标行绘制插入线。<c>InsertAfter</c> 决定使用该行的下边缘或上边缘。
    /// </remarks>
    private sealed class DropIndicatorAdorner : Adorner
    {
        private readonly Pen _pen;

        public DropIndicatorAdorner(UIElement adornedElement, Brush brush, bool insertAfter)
            : base(adornedElement)
        {
            InsertAfter = insertAfter;
            _pen = new Pen(brush, 2);
            _pen.Freeze();
            IsHitTestVisible = false;
        }

        public bool InsertAfter { get; }

        protected override void OnRender(DrawingContext drawingContext)
        {
            var y = InsertAfter ? ActualHeight - 1 : 1;
            drawingContext.DrawLine(_pen, new Point(0, y), new Point(ActualWidth, y));
        }
    }
}
