using System.Windows.Controls;

namespace DiagnosticFlashTool.App.Views;

/// <summary>提供项目工作区的固件刷写界面。</summary>
/// <remarks>
/// 需要的固件均通过校验后才能启动刷写。执行期间可查看进度，也可跳转到当前项目的只读流程。
/// </remarks>
public partial class ProjectFirmwareFlashView : UserControl
{
    public ProjectFirmwareFlashView()
    {
        InitializeComponent();
    }
}
