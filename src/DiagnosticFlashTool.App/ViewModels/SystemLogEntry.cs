namespace DiagnosticFlashTool.App.ViewModels;

/// <summary>记录一次运行操作的日志。</summary>
/// <remarks>
/// 带有项目名称时用项目作为日志来源，否则显示通用 UDS。界面可使用简化文案，文本输出保留原始消息。
/// </remarks>
public sealed record SystemLogEntry(DateTime Timestamp, DiagnosticStatusKind Kind, string Message)
{
    public long Number { get; init; }

    public string? ProjectName { get; init; }

    public string DisplayMessage { get; init; } = Message;

    public string SourceText => ProjectName is null ? "通用 UDS" : $"项目：{ProjectName}";

    public string LevelText => GetLevelText(Kind);

    internal static string GetLevelText(DiagnosticStatusKind kind) => kind switch
    {
        DiagnosticStatusKind.Success => "成功",
        DiagnosticStatusKind.Running => "运行",
        DiagnosticStatusKind.Warning => "警告",
        DiagnosticStatusKind.Error => "错误",
        _ => "普通"
    };

    public string Text => $"[{Timestamp:yyyy-MM-dd HH:mm:ss}] [{LevelText}] [{SourceText}] {Message}";
}
