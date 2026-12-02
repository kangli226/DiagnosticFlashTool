using DiagnosticFlashTool.Core.Flashing;

namespace DiagnosticFlashTool.App.ViewModels;

/// <summary>将内置流程节点适配为界面可选模板。</summary>
/// <remarks>
/// 显示文本包含分类、名称和用途。选中模板后可用 <c>CreateRow</c> 生成带指定序号的编辑行。
/// </remarks>
public sealed record FlowStepTemplate(FlowStepTemplateDefinition Definition)
{
    public string Id => Definition.Id;
    public string Category => Definition.Category;
    public string Title => Definition.Title;
    public string Description => Definition.Description;
    public string DisplayText => $"{Category} · {Title}（{Description}）";

    public override string ToString() => DisplayText;

    public FlowStepEditorRow CreateRow(int id)
    {
        return FlowStepEditorRow.FromConfig(Definition.CreateStep(id));
    }

    public static IReadOnlyList<FlowStepTemplate> BuiltIn { get; } =
        BuiltInFlowStepTemplateCatalog.Templates.Select(definition => new FlowStepTemplate(definition)).ToList();
}
