using System.Windows.Controls;

namespace DiagnosticFlashTool.App.Views;

/// <summary>承载通用工具的系统设置。</summary>
/// <remarks>
/// 修改数据根目录后，项目文件和 BOOT 目录可分别使用独立路径，其余运行配置随根目录定位。
/// </remarks>
public partial class SystemSettingsView : UserControl
{
    public SystemSettingsView()
    {
        InitializeComponent();
    }
}
