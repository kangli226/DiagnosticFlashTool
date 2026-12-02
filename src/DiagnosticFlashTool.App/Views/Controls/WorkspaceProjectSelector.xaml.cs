using System.Windows.Controls;

namespace DiagnosticFlashTool.App.Views.Controls;

/// <summary>为通用 UDS 工作区提供项目选择入口。</summary>
/// <remarks>
/// 选择与 <c>SelectedProject</c> 双向同步。应用执行限制切换的任务时，选择控件会禁用。
/// </remarks>
public partial class WorkspaceProjectSelector : UserControl
{
    public WorkspaceProjectSelector()
    {
        InitializeComponent();
    }
}
