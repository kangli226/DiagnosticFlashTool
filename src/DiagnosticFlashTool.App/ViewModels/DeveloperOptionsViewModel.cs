using System.Collections.ObjectModel;
using System.Globalization;
using System.Text;
using System.Windows;
using DiagnosticFlashTool.App.Utilities;
using DiagnosticFlashTool.Core.Can;
using DiagnosticFlashTool.Core.Util;

namespace DiagnosticFlashTool.App.ViewModels;

public sealed class DeveloperOptionsViewModel : ObservableObject
{
    public WorkspaceViewModel Workspace { get; }
    public FlashSessionViewModel Session { get; }
    public SystemLogViewModel Log => Workspace.Log;

    internal DeveloperOptionsViewModel(WorkspaceViewModel workspace, FlashSessionViewModel session)
    {
        Workspace = workspace;
        Session = session;
        InitializeDeveloperOptionCommands();
        session.FrameReceived += OnFrameReceived;
        session.FrameSent += OnFrameSent;
        session.FlashDiagnostics.PropertyChanged += (_, args) =>
        {
            if (IsUdsCommunicationView && args.PropertyName == nameof(FlashDiagnosticsViewModel.CommunicationCounts))
            {
                UpdateCommunicationCounts();
            }
        };
        workspace.CommandsChanged += () =>
        {
            SendManualFrameCommand.RaiseCanExecuteChanged();
            ToggleFrameCaptureCommand.RaiseCanExecuteChanged();
            RaiseFrameHistoryCommandStates();
        };
        workspace.PropertyChanged += (_, args) =>
        {
            if (_manualFrameCanProtocol is null &&
                args.PropertyName is nameof(Workspace.SelectedProject) or nameof(Workspace.IsProjectWorkspace) or nameof(Workspace.IsConnected))
            {
                OnPropertyChanged(nameof(ManualFrameCanProtocol));
            }
        };
    }
    private const int MaxFrameHistoryEntries = 5000;
    private const string CanFrameView = "CAN 原始报文";
    private const string UdsCommunicationView = "刷写 UDS";
    private string _manualFrameId = "7E0";
    private string _manualFrameData = "02 10 03";
    private string _manualFrameIntervalMillisecondsText = "100";
    private string? _manualFrameCanProtocol;
    private string _selectedCommunicationView = CanFrameView;
    private (int Visible, int Retained) _communicationCounts;
    private bool _isManualFrameLoopEnabled;
    private bool _isCanCapturePaused;
    private bool _isFrameAutoScrollEnabled = true;
    private string _selectedFrameDirectionFilter = "全部";
    private string _selectedFrameTimeDisplayMode = "绝对时间";
    private string _frameSearchText = string.Empty;
    private readonly List<CanFrameRow> _displayFrameHistory = [];
    private DateTime? _frameTimeOrigin;
    private const int MaxVisibleFrameEntries = 1000;
    public ObservableCollection<CanFrameRow> Frames { get; } = [];
    public ObservableCollection<string> FrameDirectionFilters { get; } = ["全部", "RX", "TX"];
    public ObservableCollection<string> FrameTimeDisplayModes { get; } = ["绝对时间", "相对时间"];

    public string SelectedCommunicationView
    {
        get => _selectedCommunicationView;
        set
        {
            if (SetProperty(ref _selectedCommunicationView, value))
            {
                OnPropertyChanged(nameof(IsCanFrameView));
                OnPropertyChanged(nameof(IsUdsCommunicationView));
                OnPropertyChanged(nameof(CommunicationViewTitle));
                OnPropertyChanged(nameof(FrameCaptureHintText));
                OnPropertyChanged(nameof(FrameCapturePausedText));
                NotifyCaptureStateChanged();
                UpdateCommunicationCounts();
            }
        }
    }

    public string CommunicationViewTitle => IsUdsCommunicationView ? "刷写 UDS 诊断" : CanFrameView;

    public string CommunicationSummaryText => _communicationCounts switch
    {
        (_, 0) => "暂无记录",
        var (visible, retained) when visible == retained => $"可见 {visible} 条",
        var (visible, retained) => $"可见 {visible} 条 · 保留 {retained} 条"
    };

    public bool IsCanFrameView
    {
        get => SelectedCommunicationView == CanFrameView;
        set
        {
            if (value)
            {
                SelectedCommunicationView = CanFrameView;
            }
        }
    }

    public bool IsUdsCommunicationView
    {
        get => SelectedCommunicationView == UdsCommunicationView;
        set
        {
            if (value)
            {
                SelectedCommunicationView = UdsCommunicationView;
            }
        }
    }

    public string ManualFrameId
    {
        get => _manualFrameId;
        set => SetProperty(ref _manualFrameId, value);
    }

    public string ManualFrameCanProtocol
    {
        get => _manualFrameCanProtocol
            ?? Session.ConnectedProtocol?.ToConfigValue()
            ?? Session.RequestedProtocolText;
        set => SetProperty(ref _manualFrameCanProtocol, CanProtocolExtensions.Parse(value).ToConfigValue());
    }

    public string ManualFrameData
    {
        get => _manualFrameData;
        set
        {
            if (SetProperty(ref _manualFrameData, value))
            {
                OnPropertyChanged(nameof(ManualFrameByteCountText));
            }
        }
    }

    public bool IsManualFrameLoopEnabled
    {
        get => _isManualFrameLoopEnabled;
        set
        {
            if (SetProperty(ref _isManualFrameLoopEnabled, value))
            {
                IncreaseManualFrameIntervalCommand?.RaiseCanExecuteChanged();
                DecreaseManualFrameIntervalCommand?.RaiseCanExecuteChanged();
            }
        }
    }

    public string ManualFrameIntervalMillisecondsText
    {
        get => _manualFrameIntervalMillisecondsText;
        set => SetProperty(ref _manualFrameIntervalMillisecondsText, value);
    }

    public string ManualFrameByteCountText
    {
        get
        {
            try
            {
                return $"{HexUtil.ParseBytes(ManualFrameData).Length} 字节";
            }
            catch (Exception ex) when (ex is FormatException or OverflowException)
            {
                return "无效数据";
            }
        }
    }

    public bool IsFrameCapturePaused => IsUdsCommunicationView
        ? Session.FlashDiagnostics.IsDisplayPaused
        : _isCanCapturePaused;

    public string FrameCapturePausedText => IsUdsCommunicationView ? "已暂停显示" : "已暂停显示接收帧";

    public string FrameCaptureHintText => IsUdsCommunicationView
        ? "仅暂停显示，刷写和记录继续进行，点击“继续”可补齐暂停期间的记录"
        : "仅暂停显示新接收的 CAN 报文，发送和历史记录不受影响";

    public bool IsFrameAutoScrollEnabled
    {
        get => _isFrameAutoScrollEnabled;
        set => SetProperty(ref _isFrameAutoScrollEnabled, value);
    }

    public string SelectedFrameDirectionFilter
    {
        get => _selectedFrameDirectionFilter;
        set
        {
            if (SetProperty(ref _selectedFrameDirectionFilter, value))
            {
                Session.FlashDiagnostics.SelectedDirectionFilter = value;
                ApplyFrameFilters();
            }
        }
    }

    public string SelectedFrameTimeDisplayMode
    {
        get => _selectedFrameTimeDisplayMode;
        set
        {
            if (SetProperty(ref _selectedFrameTimeDisplayMode, value))
            {
                Session.FlashDiagnostics.UseRelativeTime = value == "相对时间";
                ApplyFrameFilters();
            }
        }
    }

    public string FrameSearchText
    {
        get => _frameSearchText;
        set
        {
            if (SetProperty(ref _frameSearchText, value))
            {
                Session.FlashDiagnostics.SearchText = value;
                ApplyFrameFilters();
            }
        }
    }

    public string FrameCaptureActionText => IsFrameCapturePaused ? "继续" : "暂停";
    public string EmptyFrameHintText => _displayFrameHistory.Count > 0
        ? "请调整筛选关键词或通信方向。"
        : _isCanCapturePaused
            ? "接收显示已暂停，点击“继续”可查看新报文。"
            : "连接设备并开始捕获后，报文将在这里显示。";

    private readonly List<CanFrameRow> _frameHistory = [];

    public AsyncRelayCommand SendManualFrameCommand { get; private set; } = null!;
    public RelayCommand ClearFramesCommand { get; private set; } = null!;
    public RelayCommand ToggleFrameCaptureCommand { get; private set; } = null!;
    public AsyncRelayCommand ExportFramesCommand { get; private set; } = null!;
    public RelayCommand IncreaseManualFrameIntervalCommand { get; private set; } = null!;
    public RelayCommand DecreaseManualFrameIntervalCommand { get; private set; } = null!;

    private async Task SendManualFrameAsync(CancellationToken cancellationToken)
    {
        if (Session.ConnectedProtocol is not { } protocol)
        {
            return;
        }

        try
        {
            var data = HexUtil.ParseBytes(ManualFrameData);
            var selectedProtocol = CanProtocolExtensions.Parse(ManualFrameCanProtocol);
            var isCanFd = selectedProtocol == CanProtocol.CanFd;
            if (isCanFd && protocol != CanProtocol.CanFd)
            {
                throw new InvalidOperationException("当前连接为经典 CAN，不能发送 CAN FD 帧。请将项目通信类型设为 CANFD 后重新连接。");
            }

            var maximumLength = isCanFd ? 64 : 8;
            if (data.Length > maximumLength)
            {
                throw new InvalidOperationException($"当前协议单帧数据不能超过 {maximumLength} 字节。");
            }

            var channel = uint.TryParse(Workspace.SelectedCanChannel, out var parsedChannel) ? parsedChannel : 0;
            var frameId = ParseManualFrameId(ManualFrameId);
            var isExtended = frameId > WorkspaceViewModel.MaxStandardCanId;
            if (frameId > WorkspaceViewModel.MaxExtendedCanId)
            {
                throw new InvalidOperationException("CAN ID 不能超过 0x1FFFFFFF。");
            }

            var frame = new CanFrame(
                (uint)frameId,
                data,
                channel,
                isExtended,
                false,
                IsCanFd: isCanFd,
                BitRateSwitch: isCanFd && Workspace.UseBitRateSwitch);
            await Session.SendFrameAsync(frame, cancellationToken);
            Workspace.SetStatus("报文已发送", DiagnosticStatusKind.Success);
            Log.AppendLog($"Manual TX: {frame}");
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            Workspace.SetStatus($"发送报文失败：{ex.Message}", DiagnosticStatusKind.Error);
            Log.AppendLog($"Manual TX failed: {ex.Message}");
        }
    }

    private void ClearFrames()
    {
        var result = MessageBox.Show(
            $"将清空“{CommunicationViewTitle}”的全部通信记录及可导出的历史，且无法恢复。是否继续？",
            "确认清空通信记录",
            MessageBoxButton.YesNo,
            MessageBoxImage.Warning,
            MessageBoxResult.No);
        if (result == MessageBoxResult.Yes)
        {
            ClearCommunicationHistory();
        }
    }

    internal void ClearCommunicationHistory()
    {
        if (IsUdsCommunicationView)
        {
            Session.FlashDiagnostics.ClearCommunications();
            return;
        }

        Frames.Clear();
        _displayFrameHistory.Clear();
        _frameHistory.Clear();
        _frameTimeOrigin = null;
        OnPropertyChanged(nameof(EmptyFrameHintText));
        UpdateCommunicationCounts();
    }

    private void ToggleFrameCapture()
    {
        if (IsUdsCommunicationView)
        {
            Session.FlashDiagnostics.IsDisplayPaused = !Session.FlashDiagnostics.IsDisplayPaused;
        }
        else
        {
            _isCanCapturePaused = !_isCanCapturePaused;
            OnPropertyChanged(nameof(EmptyFrameHintText));
        }

        NotifyCaptureStateChanged();
        Log.AppendLog($"{CommunicationViewTitle}显示已{(IsFrameCapturePaused ? "暂停" : "继续")}");
    }

    private void NotifyCaptureStateChanged()
    {
        OnPropertyChanged(nameof(IsFrameCapturePaused));
        OnPropertyChanged(nameof(FrameCaptureActionText));
    }

    private async Task ExportFramesAsync(CancellationToken cancellationToken)
    {
        var title = CommunicationViewTitle;
        var prefix = IsUdsCommunicationView ? "uds-communications" : "can-frames";
        var dialog = new Microsoft.Win32.SaveFileDialog
        {
            Title = $"导出{title}记录",
            Filter = "CSV 文件 (*.csv)|*.csv|所有文件 (*.*)|*.*",
            FileName = $"{prefix}-{DateTime.Now:yyyyMMdd-HHmmss}.csv"
        };

        if (dialog.ShowDialog() != true)
        {
            return;
        }

        try
        {
            await ExportHistoryAsync(dialog.FileName, cancellationToken);
            Workspace.SetStatus($"{title}已导出", DiagnosticStatusKind.Success);
            Log.AppendLog($"{title}记录已导出。");
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            var message = $"导出{title}失败，请检查文件是否被占用及目录写入权限。";
            Workspace.SetStatus(message, DiagnosticStatusKind.Error);
            Log.AppendLog($"{message} {ex.Message}");
        }
    }

    internal Task ExportHistoryAsync(string path, CancellationToken cancellationToken)
    {
        // 在 UI 线程固定历史范围，长载荷格式化和写盘不占用刷写通知所用的调度器。
        var lines = IsUdsCommunicationView
            ? Session.FlashDiagnostics.SnapshotHistory().Select(FormatUdsRecord)
                .Prepend("Time,Node,Direction,Data")
            : _frameHistory.ToArray().Select(frame => string.Join(",",
                frame.Timestamp, frame.Direction, frame.Channel, frame.IdText, frame.FormatText,
                frame.ProtocolText, frame.BrsText, frame.EsiText, frame.Dlc, frame.DataText))
                .Prepend("Time,Direction,Channel,ID,Format,Protocol,BRS,ESI,DLC,Data");
        var encoding = IsUdsCommunicationView ? Encoding.UTF8 : new UTF8Encoding(false);
        return LogFileExporter.WriteLinesAsync(path, lines, encoding, cancellationToken);
    }

    private static string FormatUdsRecord(FlashCommunicationRow row)
    {
        var node = row.NodeName.Replace("\"", "\"\"");
        var data = row.IsTimeout ? row.DataPreview : row.FullDataText;
        return $"{row.Timestamp},\"{node}\",{row.Direction},{data}";
    }

    private void AddFrame(string direction, CanFrame frame)
    {
        // 在调度到 UI 线程前取时间，避免界面繁忙时把列表更新时间记为报文时间。
        var row = new CanFrameRow(direction, frame);
        WorkspaceViewModel.RunOnUi(() =>
        {
            _frameHistory.Add(row);
            while (_frameHistory.Count > MaxFrameHistoryEntries)
            {
                _frameHistory.RemoveAt(0);
            }

            if (_isCanCapturePaused && string.Equals(direction, "RX", StringComparison.Ordinal))
            {
                UpdateCommunicationCounts();
                return;
            }

            _frameTimeOrigin ??= row.TimestampValue;
            row.UpdateTimestampDisplay(SelectedFrameTimeDisplayMode == "相对时间", _frameTimeOrigin);
            _displayFrameHistory.Add(row);
            if (_displayFrameHistory.Count == 1)
            {
                OnPropertyChanged(nameof(EmptyFrameHintText));
            }

            if (_displayFrameHistory.Count > MaxVisibleFrameEntries)
            {
                var oldestFrame = _displayFrameHistory[0];
                _displayFrameHistory.RemoveAt(0);
                Frames.Remove(oldestFrame);
            }

            if (FrameMatchesFilters(row))
            {
                Frames.Add(row);
            }

            UpdateCommunicationCounts();
        });
    }

    private void ApplyFrameFilters()
    {
        Frames.Clear();
        foreach (var frame in _displayFrameHistory)
        {
            frame.UpdateTimestampDisplay(SelectedFrameTimeDisplayMode == "相对时间", _frameTimeOrigin);
            if (FrameMatchesFilters(frame))
            {
                Frames.Add(frame);
            }
        }

        UpdateCommunicationCounts();
    }

    private bool FrameMatchesFilters(CanFrameRow frame)
    {
        if (SelectedFrameDirectionFilter is "RX" or "TX"
            && !string.Equals(frame.Direction, SelectedFrameDirectionFilter, StringComparison.Ordinal))
        {
            return false;
        }

        return FrameMatchesSearch(frame);
    }

    private bool FrameMatchesSearch(CanFrameRow frame)
    {
        var searchText = FrameSearchText.Trim();
        if (searchText.Length == 0)
        {
            return true;
        }

        if (searchText.StartsWith("0x", StringComparison.OrdinalIgnoreCase))
        {
            return uint.TryParse(searchText.AsSpan(2), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var searchedId)
                && frame.Id == searchedId;
        }

        return frame.Id.ToString("X", CultureInfo.InvariantCulture).Contains(searchText, StringComparison.OrdinalIgnoreCase)
            || frame.DataText.Contains(searchText, StringComparison.OrdinalIgnoreCase);
    }

    internal void OnFrameReceived(object? sender, CanFrame frame) => AddFrame("RX", frame);

    internal void OnFrameSent(object? sender, CanFrame frame) => AddFrame("TX", frame);

    private static ulong ParseManualFrameId(string value)
    {
        var text = GetManualFrameIdDigits(value);
        if (text.IsEmpty)
        {
            throw new FormatException("CAN ID 不能为空。");
        }

        try
        {
            return ulong.Parse(text, NumberStyles.HexNumber, CultureInfo.InvariantCulture);
        }
        catch (OverflowException)
        {
            throw new InvalidOperationException("ID超出有效范围");
        }
    }

    private static ReadOnlySpan<char> GetManualFrameIdDigits(string value)
    {
        var text = value.AsSpan().Trim();
        return text.StartsWith("0x", StringComparison.OrdinalIgnoreCase) ? text[2..] : text;
    }

    private void InitializeDeveloperOptionCommands()
    {
        ClearFramesCommand = Workspace.CreateCommand(ClearFrames, CanManageFrameHistory);
        ToggleFrameCaptureCommand = Workspace.CreateCommand(ToggleFrameCapture, () => Workspace.IsSystemAdministrator);
        ExportFramesCommand = Workspace.CreateAsyncCommand(ExportFramesAsync, CanManageFrameHistory);
        IncreaseManualFrameIntervalCommand = Workspace.CreateCommand(() => AdjustManualFrameInterval(1), () => IsManualFrameLoopEnabled);
        DecreaseManualFrameIntervalCommand = Workspace.CreateCommand(() => AdjustManualFrameInterval(-1), () => IsManualFrameLoopEnabled);
        SendManualFrameCommand = Workspace.CreateAsyncCommand(SendManualFrameAsync, () => Workspace.IsSystemAdministrator && Workspace.IsConnected && Workspace.CanChangeWorkspace);
    }

    private bool CanManageFrameHistory() => Workspace.IsSystemAdministrator && _communicationCounts.Retained > 0;

    private void UpdateCommunicationCounts()
    {
        // 筛选和暂停只影响可见条数。批量更新结束后再通知，避免逐行刷新标题。
        var hadHistory = _communicationCounts.Retained > 0;
        var counts = IsUdsCommunicationView
            ? Session.FlashDiagnostics.CommunicationCounts
            : (Frames.Count, _frameHistory.Count);
        SetProperty(ref _communicationCounts, counts, nameof(CommunicationSummaryText));
        if (hadHistory != (_communicationCounts.Retained > 0))
        {
            RaiseFrameHistoryCommandStates();
        }
    }

    private void RaiseFrameHistoryCommandStates()
    {
        ExportFramesCommand.RaiseCanExecuteChanged();
        ClearFramesCommand.RaiseCanExecuteChanged();
    }

    private void AdjustManualFrameInterval(int change)
    {
        var current = int.TryParse(ManualFrameIntervalMillisecondsText, NumberStyles.Integer, CultureInfo.InvariantCulture, out var parsedValue)
            ? parsedValue
            : 100;
        var next = Math.Clamp((long)current + change, 1L, 60000L);
        ManualFrameIntervalMillisecondsText = next.ToString(CultureInfo.InvariantCulture);
    }
}
