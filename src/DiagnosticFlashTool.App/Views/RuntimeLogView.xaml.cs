namespace DiagnosticFlashTool.App.Views;

/// <summary>展示当前工作区的操作日志。</summary>
/// <remarks>
/// 日志源随工作区上下文更新。项目工作区只显示与所选项目关联的条目。
/// </remarks>
public sealed partial class RuntimeLogView : UserControl
{
    public RuntimeLogView()
    {
        InitializeComponent();
    }
}
