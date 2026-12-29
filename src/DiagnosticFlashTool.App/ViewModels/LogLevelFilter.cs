namespace DiagnosticFlashTool.App.ViewModels;

public sealed class LogLevelFilter(DiagnosticStatusKind? kind) : ObservableObject
{
    private int _count;

    public DiagnosticStatusKind? Kind => kind;
    public string Name { get; } = kind.HasValue ? SystemLogEntry.GetLevelText(kind.Value) : "全部";

    public int Count
    {
        get => _count;
        internal set => SetProperty(ref _count, value);
    }
}
