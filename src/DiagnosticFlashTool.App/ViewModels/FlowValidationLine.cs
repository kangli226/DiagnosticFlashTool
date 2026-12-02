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
public sealed class FlowValidationLine(FlowValidationSeverity severity, string text)
{
    public FlowValidationSeverity Severity { get; } = severity;

    public string Text { get; } = text;

    public bool IsError => Severity == FlowValidationSeverity.Error;

    public bool IsWarning => Severity == FlowValidationSeverity.Warning;

    public string Icon => Severity switch
    {
        FlowValidationSeverity.Error => "\u2715",
        FlowValidationSeverity.Warning => "!",
        _ => "\u2022"
    };
}
