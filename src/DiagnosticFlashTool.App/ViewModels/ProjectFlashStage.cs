namespace DiagnosticFlashTool.App.ViewModels;

public sealed record ProjectFlashStage(
    string ServiceText, string Title, DiagnosticStatusKind StatusKind, string StatusText);
