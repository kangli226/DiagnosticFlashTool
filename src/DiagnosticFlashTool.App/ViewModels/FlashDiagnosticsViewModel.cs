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
    private string _selectedDirectionFilter = "全部";
    private string _searchText = string.Empty;
    private bool _hideTesterPresent = true;
    private bool _abnormalCommunicationsOnly;
    private bool _collapseLongData = true;
    private bool _useRelativeTime;
    private int? _pausedAt;

    public FlashDiagnosticsViewModel()
    {
        ShowAllCommunicationsCommand = new RelayCommand(() => SelectedNode = null, () => SelectedNode is not null);
    }

    public ObservableCollection<FlashNodeLogEntry> Nodes { get; } = [];

    public IReadOnlyList<FlashCommunicationRow> Communications => SelectedNode?.Communications ?? _communications;

    // 导出和清空覆盖本次刷写的所有节点，包括暂停期间收到的记录。
    internal (int Visible, int Retained) CommunicationCounts => (_visibleCommunications.Count, _communications.Count);

    internal FlashCommunicationRow[] SnapshotHistory() => _communications.ToArray();

    internal bool IsDisplayPaused
    {
        get => _pausedAt.HasValue;
        set
        {
            if (value == IsDisplayPaused)
            {
                return;
            }

            if (value)
            {
                // 用全局序号固定暂停边界，切换节点和筛选条件时仍可查看暂停前的记录。
                _pausedAt = _communications.Count;
                OnPropertyChanged(nameof(EmptyCommunicationText));
            }
            else if (_pausedAt is { } firstNewIndex)
            {
                _pausedAt = null;
                // 仅追加暂停期间的记录，保留已展开的行及手动滚动位置。
                AppendVisibleCommunications(firstNewIndex);
            }
        }
    }

    public ObservableCollection<FlashCommunicationRow> VisibleCommunications => _visibleCommunications;

    public string VisibleCommunicationCountText => $"{_visibleCommunications.Count} 条";

    public string SelectedDirectionFilter
    {
        get => _selectedDirectionFilter;
        set
        {
            if (SetProperty(ref _selectedDirectionFilter, value))
            {
                RefreshVisibleCommunications();
            }
        }
    }

    public string SearchText
    {
        get => _searchText;
        set
        {
            if (SetProperty(ref _searchText, value))
            {
                RefreshVisibleCommunications();
            }
        }
    }

    public bool UseRelativeTime
    {
        get => _useRelativeTime;
        set
        {
            if (SetProperty(ref _useRelativeTime, value))
            {
                RefreshVisibleCommunications();
            }
        }
    }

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

    public bool AbnormalCommunicationsOnly
    {
        get => _abnormalCommunicationsOnly;
        set
        {
            if (SetProperty(ref _abnormalCommunicationsOnly, value))
            {
                RefreshVisibleCommunications();
            }
        }
    }

    public bool CollapseLongData
    {
        get => _collapseLongData;
        set => SetProperty(ref _collapseLongData, value);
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
                ShowAllCommunicationsCommand.RaiseCanExecuteChanged();
            }
        }
    }

    public string EmptyLogText
    {
        get => _emptyLogText;
        private set => SetProperty(ref _emptyLogText, value);
    }

    public string EmptyCommunicationText => IsDisplayPaused
        ? "显示已暂停，点击“继续”可查看新增的 UDS 记录。"
        : Communications.Count > 0
            ? "请调整筛选关键词、通信方向或协议过滤条件。"
            : SelectedNode is null
                ? "连接设备并开始刷写后，UDS 收发记录将在这里显示。"
                : "该节点暂无 UDS 收发记录，请切换节点。";

    public RelayCommand ShowAllCommunicationsCommand { get; }

    internal void Reset(string emptyLogText = "暂无刷写节点")
    {
        _runningNode = null;
        ClearCommunications();
        SelectedNode = null;
        Nodes.Clear();
        EmptyLogText = emptyLogText;
    }

    internal void ClearCommunications()
    {
        // 刷写中也允许清空记录，后续通信和完成通知仍按原下标关联节点。
        foreach (var node in Nodes)
        {
            node.Communications.Clear();
        }

        _communications.Clear();
        _visibleCommunications.Clear();
        _pausedAt = IsDisplayPaused ? 0 : null;
        NotifyVisibleCommunicationCountChanged();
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
        var row = new FlashCommunicationRow(message, node?.DisplayName ?? "会话收尾")
        {
            HistoryIndex = _communications.Count
        };
        _communications.Add(row);
        node?.Communications.Add(row);

        if (IsDisplayPaused)
        {
            OnPropertyChanged(nameof(CommunicationCounts));
            return;
        }

        row.UpdateTimestampDisplay(UseRelativeTime, GetTimeOrigin());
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
        AppendVisibleCommunications(0);
    }

    private void AppendVisibleCommunications(int firstHistoryIndex)
    {
        var timeOrigin = GetTimeOrigin();
        foreach (var communication in Communications)
        {
            if (communication.HistoryIndex < firstHistoryIndex)
            {
                continue;
            }

            if (_pausedAt is { } limit && communication.HistoryIndex >= limit)
            {
                break;
            }

            communication.UpdateTimestampDisplay(UseRelativeTime, timeOrigin);
            if (IsVisible(communication))
            {
                _visibleCommunications.Add(communication);
            }
        }

        NotifyVisibleCommunicationCountChanged();
    }

    private bool IsVisible(FlashCommunicationRow communication) =>
        (!HideTesterPresent || !communication.IsTesterPresent)
        && (!AbnormalCommunicationsOnly || communication.IsNegativeResponse || communication.IsTimeout)
        && (SelectedDirectionFilter == "全部"
            || string.Equals(communication.Direction, SelectedDirectionFilter, StringComparison.Ordinal))
        && (string.IsNullOrWhiteSpace(SearchText)
            || communication.NodeName.Contains(SearchText.Trim(), StringComparison.OrdinalIgnoreCase)
            || (communication.IsTimeout ? communication.DataPreview : communication.FullDataText)
                .Contains(SearchText.Trim(), StringComparison.OrdinalIgnoreCase));

    private DateTime? GetTimeOrigin() => Communications.Count == 0
        ? null
        : Communications[0].TimestampValue;

    private void NotifyVisibleCommunicationCountChanged()
    {
        OnPropertyChanged(nameof(CommunicationCounts));
        OnPropertyChanged(nameof(VisibleCommunicationCountText));
        if (_visibleCommunications.Count == 0)
        {
            OnPropertyChanged(nameof(EmptyCommunicationText));
        }
    }
}
