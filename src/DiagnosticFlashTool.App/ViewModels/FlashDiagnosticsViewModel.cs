using System.Collections.ObjectModel;
using DiagnosticFlashTool.Core.Flashing;

namespace DiagnosticFlashTool.App.ViewModels;

public sealed class FlashDiagnosticsViewModel : ObservableObject
{
    private readonly ObservableCollection<FlashCommunicationRow> _communications = [];
    private readonly ObservableCollection<FlashCommunicationRow> _visibleCommunications = [];
    private FlashNodeLogEntry? _runningNode;
    private FlashNodeLogEntry? _selectedNode;
    private string _emptyLogText = "暂无刷写节点";
    private bool _hideTesterPresent = true;
    private bool _negativeResponsesOnly;

    public FlashDiagnosticsViewModel()
    {
        ShowAllCommunicationsCommand = new RelayCommand(() => SelectedNode = null, () => SelectedNode is not null);
    }

    public ObservableCollection<FlashNodeLogEntry> Nodes { get; } = [];

    public IReadOnlyList<FlashCommunicationRow> Communications => SelectedNode?.Communications ?? _communications;

    public ObservableCollection<FlashCommunicationRow> VisibleCommunications => _visibleCommunications;

    public string VisibleCommunicationCountText => $"{_visibleCommunications.Count} 条";

    public bool HideTesterPresent
    {
        get => _hideTesterPresent;
        set
        {
            if (SetProperty(ref _hideTesterPresent, value))
            {
                RefreshVisibleCommunications();
            }
        }
    }

    public bool NegativeResponsesOnly
    {
        get => _negativeResponsesOnly;
        set
        {
            if (SetProperty(ref _negativeResponsesOnly, value))
            {
                RefreshVisibleCommunications();
            }
        }
    }

    public FlashNodeLogEntry? SelectedNode
    {
        get => _selectedNode;
        set
        {
            if (SetProperty(ref _selectedNode, value))
            {
                RefreshVisibleCommunications();
                OnPropertyChanged(nameof(Communications));
                OnPropertyChanged(nameof(EmptyCommunicationText));
                ShowAllCommunicationsCommand.RaiseCanExecuteChanged();
            }
        }
    }

    public string EmptyLogText
    {
        get => _emptyLogText;
        private set => SetProperty(ref _emptyLogText, value);
    }

    public string EmptyCommunicationText => SelectedNode is null ? "暂无刷写通信" : "该节点暂无 UDS 收发";

    public RelayCommand ShowAllCommunicationsCommand { get; }

    internal void Reset(string emptyLogText = "暂无刷写节点")
    {
        _runningNode = null;
        SelectedNode = null;
        Nodes.Clear();
        _communications.Clear();
        _visibleCommunications.Clear();
        NotifyVisibleCommunicationCountChanged();
        EmptyLogText = emptyLogText;
    }

    internal void ReportNode(int index, string name, bool isComplete, DateTimeOffset timestamp)
    {
        // 执行通知按 flow 顺序到达，列表下标与本次执行的位置一致。
        if (index == Nodes.Count)
        {
            _runningNode = new FlashNodeLogEntry(index, name, timestamp);
            Nodes.Add(_runningNode);
        }

        if (isComplete)
        {
            Nodes[index].Finish(DiagnosticStatusKind.Success, null, timestamp);
            _runningNode = null;
        }
    }

    internal void AddCommunication(FlashCommunication message)
    {
        var node = message.StepIndex is { } index ? Nodes[index] : null;
        var row = new FlashCommunicationRow(message, node?.DisplayName ?? "会话收尾");
        _communications.Add(row);
        node?.Communications.Add(row);
        var isInSelectedScope = SelectedNode is null || ReferenceEquals(SelectedNode, node);
        if (isInSelectedScope && IsVisible(row))
        {
            _visibleCommunications.Add(row);
        }

        NotifyVisibleCommunicationCountChanged();
    }

    internal void Finish(string message, DiagnosticStatusKind status)
    {
        _runningNode?.Finish(status, message, DateTimeOffset.Now);
        _runningNode = null;
        EmptyLogText = message;
    }

    private void RefreshVisibleCommunications()
    {
        _visibleCommunications.Clear();
        foreach (var communication in Communications)
        {
            if (IsVisible(communication))
            {
                _visibleCommunications.Add(communication);
            }
        }

        NotifyVisibleCommunicationCountChanged();
    }

    private bool IsVisible(FlashCommunicationRow communication) =>
        (!HideTesterPresent || !communication.IsTesterPresent)
        && (!NegativeResponsesOnly || communication.IsNegativeResponse);

    private void NotifyVisibleCommunicationCountChanged() =>
        OnPropertyChanged(nameof(VisibleCommunicationCountText));
}
