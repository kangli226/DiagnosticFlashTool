namespace DiagnosticFlashTool.App.Views.Controls;

/// <summary>为新建和编辑项目提供共用表单。</summary>
/// <remarks>
/// 字段绑定到 <c>ProjectEditor</c> 草稿。选中的 BOOT 配置决定是否显示驱动和应用固件字段。
/// </remarks>
public sealed partial class ProjectEditorForm : UserControl
{
    public ProjectEditorForm()
    {
        InitializeComponent();
    }
}
