using System.Windows.Controls;

namespace DiagnosticFlashTool.App.Views;

/// <summary>展示通用工具的算法配置。</summary>
/// <remarks>
/// 页面使用当前数据配置的脚本目录，并通过表格显示算法名称、来源和可用状态。
/// </remarks>
public partial class AlgorithmConfigView : UserControl
{
    public AlgorithmConfigView()
    {
        InitializeComponent();
    }
}
