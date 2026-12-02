using System.Windows.Controls;

namespace DiagnosticFlashTool.App.Views;

/// <summary>提供通用 UDS 工作区的固件刷写界面。</summary>
/// <remarks>
/// 所选项目提供 BOOT 配置和固件路径。设备状态和任务状态决定连接、开始与停止操作是否可用。
/// </remarks>
public partial class FirmwareFlashView : UserControl
{
    public FirmwareFlashView()
    {
        InitializeComponent();
    }
}
