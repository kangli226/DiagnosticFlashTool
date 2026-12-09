namespace DiagnosticFlashTool.App.Views;

/// <summary>展示本次刷写的节点执行日志。</summary>
/// <remarks>
/// 选择节点后，可在开发者选项的刷写 UDS 视图中查看该节点的收发记录。
/// </remarks>
public sealed partial class RuntimeLogView : UserControl
{
    public RuntimeLogView()
    {
        InitializeComponent();
    }
}
