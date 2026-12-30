using System.Windows;
using System.Windows.Input;
using DiagnosticFlashTool.App.ViewModels;

namespace DiagnosticFlashTool.App.Views;

/// <summary>提供项目工作区的固件刷写界面。</summary>
/// <remarks>
/// 需要的固件均通过校验后才能启动刷写。总览自动滚动到当前执行步骤。
/// </remarks>
public partial class ProjectFirmwareFlashView : UserControl
{
    public ProjectFirmwareFlashView()
    {
        InitializeComponent();
    }

    private void ScrollToFlashStep(object sender, RoutedEventArgs e)
    {
        if (!FlowSteps.IsLoaded || DataContext is not ProjectFirmwareFlashViewModel page)
        {
            return;
        }

        if (page.Session.LastProjectFlashStep is not { } step)
        {
            FlowScroller.ScrollToLeftEnd();
        }
        else if (FlowSteps.ItemContainerGenerator.ContainerFromIndex(step.Sequence - 1) is FrameworkElement card)
        {
            card.BringIntoView();
        }
    }

    private void FlowScroller_PreviewMouseWheel(object sender, MouseWheelEventArgs e)
    {
        if (FlowScroller.ScrollableWidth > 0 && FlowSteps.Items.Count > 0)
        {
            var stepWidth = FlowSteps.ActualWidth / FlowSteps.Items.Count;
            FlowScroller.ScrollToHorizontalOffset(FlowScroller.HorizontalOffset - stepWidth * e.Delta / Mouse.MouseWheelDeltaForOneLine);
            e.Handled = true;
        }
    }
}
