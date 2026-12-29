using System.Windows.Controls;

namespace DiagnosticFlashTool.App.Views;

/// <summary>提供系统日志的查询与导出入口。</summary>
/// <remarks>
/// 筛选条件作用于列表与导出内容。文件日志由系统设置管理。
/// </remarks>
public partial class SystemLogView : UserControl
{
    public SystemLogView()
    {
        InitializeComponent();
    }
}
