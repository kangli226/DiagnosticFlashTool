using System.Windows.Controls;

namespace DiagnosticFlashTool.App.Views;

/// <summary>提供系统日志的查询与导出入口。</summary>
/// <remarks>
/// 筛选条件作用于列表与导出内容。日志文件的可用状态和位置在同一页面显示。
/// </remarks>
public partial class SystemLogView : UserControl
{
    public SystemLogView()
    {
        InitializeComponent();
    }
}
