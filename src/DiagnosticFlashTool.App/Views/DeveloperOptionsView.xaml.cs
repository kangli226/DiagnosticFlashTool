using System.Windows.Controls;

namespace DiagnosticFlashTool.App.Views;

/// <summary>提供通用 UDS 调试操作与数据观察。</summary>
/// <remarks>
/// 同一页面可手动发送报文，查看收发列表以及本次下载信息。相关操作遵循视图模型的权限与命令状态。
/// </remarks>
public partial class DeveloperOptionsView : UserControl
{
    public DeveloperOptionsView()
    {
        InitializeComponent();
    }
}