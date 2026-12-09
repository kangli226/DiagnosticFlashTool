using System.Windows;
using System.Windows.Controls;

namespace DiagnosticFlashTool.App.Views;

/// <summary>以只读方式呈现当前项目的 BOOT 流程。</summary>
/// <remarks>
/// 页面同时显示诊断寻址和每个节点状态。刷写开始后由同一项目的进度更新节点结果。
/// </remarks>
public partial class ProjectFlashFlowView : UserControl
{
    public ProjectFlashFlowView()
    {
        InitializeComponent();
    }

    private void ScrollSelectedStepIntoView(object sender, RoutedEventArgs e)
    {
        if (FlowGrid.SelectedItem is { } step)
        {
            FlowGrid.ScrollIntoView(step);
        }
    }
}
