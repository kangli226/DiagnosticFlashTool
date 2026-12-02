using System.Windows.Controls;

namespace DiagnosticFlashTool.App.Views.Controls;

/// <summary>展示当前项目刷写所需的固件。</summary>
/// <remarks>
/// 按流程声明的固件类型生成选择行，并在各行显示该文件的校验状态。
/// </remarks>
public partial class ProjectFlashConfiguration : UserControl
{
    public ProjectFlashConfiguration()
    {
        InitializeComponent();
    }
}
