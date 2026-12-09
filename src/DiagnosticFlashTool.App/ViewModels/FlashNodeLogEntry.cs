using System.Collections.ObjectModel;

namespace DiagnosticFlashTool.App.ViewModels;

public sealed class FlashNodeLogEntry : ObservableObject
{
    private readonly DateTimeOffset _startedAt;
    private DateTimeOffset? _endedAt;
    private DiagnosticStatusKind _statusKind = DiagnosticStatusKind.Running;

    internal FlashNodeLogEntry(int index, string name, DateTimeOffset startedAt)
    {
        var nodeName = string.IsNullOrWhiteSpace(name) ? "未命名节点" : name;
        DisplayName = $"{index + 1:00}  {nodeName}";
        _startedAt = startedAt;
    }

    public string DisplayName { get; }
    public DiagnosticStatusKind StatusKind => _statusKind;
    public string StatusText => ProjectFlowStep.GetStatusText(StatusKind);
    public string? ResultDetail { get; private set; }

    public string TimingText => _endedAt is { } end
        ? $"{_startedAt:HH:mm:ss} · {Math.Max(0, (end - _startedAt).TotalMilliseconds):0} ms"
        : $"{_startedAt:HH:mm:ss}";

    internal ObservableCollection<FlashCommunicationRow> Communications { get; } = [];

    internal void Finish(DiagnosticStatusKind status, string? detail, DateTimeOffset timestamp)
    {
        ResultDetail = detail;
        _endedAt = timestamp;
        SetProperty(ref _statusKind, status, nameof(StatusKind));
        OnPropertyChanged(nameof(StatusText));
        OnPropertyChanged(nameof(ResultDetail));
        OnPropertyChanged(nameof(TimingText));
    }
}
