using System.Windows;
using System.Windows.Controls;

namespace DiagnosticFlashTool.App.Views.Controls;

/// <summary>为通用 UDS 工作区提供项目选择入口。</summary>
/// <remarks>
/// 选择与 <c>SelectedProject</c> 双向同步。应用执行限制切换的任务时，选择控件会禁用。
/// </remarks>
public partial class WorkspaceProjectSelector : UserControl
{
    public static readonly DependencyProperty SelectorHeightProperty = DependencyProperty.Register(
        nameof(SelectorHeight),
        typeof(double),
        typeof(WorkspaceProjectSelector),
        new PropertyMetadata(26d));

    public WorkspaceProjectSelector()
    {
        InitializeComponent();
    }

    /// <summary>Gets or sets the project drop-down height in device-independent pixels.</summary>
    public double SelectorHeight
    {
        get => (double)GetValue(SelectorHeightProperty);
        set => SetValue(SelectorHeightProperty, value);
    }

}
