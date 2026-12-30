namespace DiagnosticFlashTool.App.ViewModels;

public enum FlowValidationSeverity
{
    Info,
    Warning,
    Error
}

/// <summary>为流程校验结果提供界面可绑定的数据。</summary>
/// <remarks>
/// 界面按严重程度选择图标和语义色，并保留文字说明具体配置问题。
/// </remarks>
public sealed class FlowValidationLine(FlowValidationSeverity severity, string text, int stepId = 0, string? stepName = null)
{
    public FlowValidationSeverity Severity { get; } = severity;

    public string Text { get; } = text;

    public int StepId { get; } = stepId;
    public string Location => StepId <= 0 ? "流程配置"
        : string.IsNullOrWhiteSpace(stepName) ? $"节点 {StepId}" : $"节点 {StepId} · {stepName}";

    public bool IsError => Severity == FlowValidationSeverity.Error;

    public bool IsWarning => Severity == FlowValidationSeverity.Warning;

    public DiagnosticStatusKind Kind => Severity switch
    {
        FlowValidationSeverity.Error => DiagnosticStatusKind.Error,
        FlowValidationSeverity.Warning => DiagnosticStatusKind.Warning,
        _ => DiagnosticStatusKind.Neutral
    };
}
