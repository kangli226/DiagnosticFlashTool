using System.Windows.Controls;

namespace DiagnosticFlashTool.App.Views.Controls;

/// <summary>展示通用 UDS 刷写使用的项目和文件。</summary>
/// <remarks>
/// 引用当前项目的 BOOT 配置，并提供浏览驱动和应用固件的入口。
/// </remarks>
public partial class FlashConfiguration : UserControl
{
    public FlashConfiguration()
    {
        InitializeComponent();
    }
}
