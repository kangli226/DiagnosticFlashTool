using System.Collections.ObjectModel;
using System.Globalization;
using System.IO;
using System.Text;
using DiagnosticFlashTool.Core.Can;
using DiagnosticFlashTool.Core.Util;
using Microsoft.Win32;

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
        workspace.CommandsChanged += SendManualFrameCommand.RaiseCanExecuteChanged;
        workspace.PropertyChanged += (_, args) =>
        {
            if (_manualFrameCanProtocol is null &&
                args.PropertyName is nameof(Workspace.SelectedProject) or nameof(Workspace.IsProjectWorkspace) or nameof(Workspace.IsConnected))
            {
                OnPropertyChanged(nameof(ManualFrameCanProtocol));
            }

            if (IsFrameFilterEnabled &&
                args.PropertyName is nameof(Workspace.SelectedProject) or nameof(Workspace.IsProjectWorkspace))
            {
                Frames.Clear();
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
    private bool _isManualFrameLoopEnabled;
    private bool _isFrameCapturePaused;
    private bool _isFrameFilterEnabled;
    public ObservableCollection<CanFrameRow> Frames { get; } = [];

    public string SelectedCommunicationView
    {
        get => _selectedCommunicationView;
        set
        {
            if (SetProperty(ref _selectedCommunicationView, value))
            {
                OnPropertyChanged(nameof(IsCanFrameView));
                OnPropertyChanged(nameof(IsUdsCommunicationView));
                OnPropertyChanged(nameof(CommunicationHeaderText));
            }
        }
    }

    public string CommunicationHeaderText => IsUdsCommunicationView
        ? "通信记录：刷写 UDS 诊断协议"
        : "通信记录";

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
                var count = HexUtil.ParseBytes(ManualFrameData).Length;
                return count == 1 ? "1 Byte" : $"{count} Bytes";
            }
            catch (Exception ex) when (ex is FormatException or OverflowException)
            {
                return "无效数据";
            }
        }
    }

    public bool IsFrameCapturePaused
    {
        get => _isFrameCapturePaused;
        private set
        {
            if (SetProperty(ref _isFrameCapturePaused, value))
            {
                OnPropertyChanged(nameof(FrameCaptureActionText));
            }
        }
    }

    public bool IsFrameFilterEnabled
    {
        get => _isFrameFilterEnabled;
        private set
        {
            if (SetProperty(ref _isFrameFilterEnabled, value))
            {
                OnPropertyChanged(nameof(FrameFilterActionText));
            }
        }
    }

    public string FrameCaptureActionText => IsFrameCapturePaused ? "继续" : "暂停";
    public string FrameFilterActionText => IsFrameFilterEnabled ? "过滤开启" : "过滤关闭";
    private readonly List<CanFrameRow> _frameHistory = [];

    public AsyncRelayCommand SendManualFrameCommand { get; private set; } = null!;
    public RelayCommand ClearFramesCommand { get; private set; } = null!;
    public RelayCommand ToggleFrameCaptureCommand { get; private set; } = null!;
    public RelayCommand ToggleFrameFilterCommand { get; private set; } = null!;
    public RelayCommand ExportFramesCommand { get; private set; } = null!;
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
        catch (Exception ex)
        {
            Workspace.SetStatus($"发送报文失败：{ex.Message}", DiagnosticStatusKind.Error);
            Log.AppendLog($"Manual TX failed: {ex.Message}");
        }
    }

    private void ClearFrames()
    {
        Frames.Clear();
        _frameHistory.Clear();
    }

    private void ToggleFrameCapture()
    {
        IsFrameCapturePaused = !IsFrameCapturePaused;
        Log.AppendLog(IsFrameCapturePaused ? "CAN 接收显示已暂停" : "CAN 接收显示已继续");
    }

    private void ToggleFrameFilter()
    {
        IsFrameFilterEnabled = !IsFrameFilterEnabled;
        Frames.Clear();
        Log.AppendLog(IsFrameFilterEnabled
            ? "CAN ID 过滤已开启，仅显示当前配置相关 ID"
            : "CAN ID 过滤已关闭");
    }

    private void ExportFrames()
    {
        if (_frameHistory.Count == 0)
        {
            Workspace.SetStatus("当前没有可导出的报文", DiagnosticStatusKind.Warning);
            Log.AppendLog("CAN 报文导出失败：当前没有可导出的报文");
            return;
        }

        var dialog = new Microsoft.Win32.SaveFileDialog
        {
            Filter = "CSV files (*.csv)|*.csv|All files (*.*)|*.*",
            FileName = $"can-frames-{DateTime.Now:yyyyMMdd-HHmmss}.csv"
        };

        if (dialog.ShowDialog() != true)
        {
            return;
        }

        try
        {
            var exportFrames = _frameHistory.ToArray();
            var lines = new[] { "Time,Direction,Channel,ID,Format,Protocol,BRS,ESI,DLC,Data" }
                .Concat(exportFrames.Select(frame => string.Join(
                    ",",
                    frame.Timestamp,
                    frame.Direction,
                    frame.Channel,
                    frame.IdText,
                    frame.FormatText,
                    frame.ProtocolText,
                    frame.BrsText,
                    frame.EsiText,
                    frame.Dlc,
                    frame.DataText)));
            File.WriteAllLines(dialog.FileName, lines);
            Workspace.SetStatus("报文已导出", DiagnosticStatusKind.Success);
        }
        catch (Exception ex)
        {
            Workspace.SetStatus("导出报文失败", DiagnosticStatusKind.Error);
            Log.AppendLog($"Export frames failed: {ex.Message}");
        }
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

            if ((IsFrameCapturePaused && string.Equals(direction, "RX", StringComparison.Ordinal))
                || !FrameMatchesFilter(frame))
            {
                return;
            }

            Frames.Add(row);
            while (Frames.Count > 1000)
            {
                Frames.RemoveAt(0);
            }
        });
    }

    private bool FrameMatchesFilter(CanFrame frame)
    {
        if (!IsFrameFilterEnabled)
        {
            return true;
        }

        if (Workspace.ActiveFlashConfiguration is null)
        {
            return true;
        }

        var projectIds = new[]
        {
            Workspace.ActiveFlashConfiguration.PhysicalRequestId,
            Workspace.ActiveFlashConfiguration.FunctionalRequestId,
            Workspace.ActiveFlashConfiguration.ResponseAddressId
        };

        var hasValidProjectId = false;
        foreach (var projectId in projectIds)
        {
            if (TryParseConfiguredCanId(projectId, out var parsedProjectId))
            {
                hasValidProjectId = true;
                if (frame.Id == parsedProjectId)
                {
                    return true;
                }
            }
        }

        return !hasValidProjectId;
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

    private static bool TryParseConfiguredCanId(string? value, out uint id)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            id = 0;
            return false;
        }

        // 空值表示未配置。0x000 是合法 CAN ID，不能作为未配置标记。
        try
        {
            id = HexUtil.ParseUInt32(value);
            return true;
        }
        catch
        {
            try
            {
                var parsedId = ParseManualFrameId(value ?? string.Empty);
                if (parsedId > uint.MaxValue)
                {
                    id = 0;
                    return false;
                }

                id = (uint)parsedId;
                return true;
            }
            catch
            {
                id = 0;
                return false;
            }
        }
    }

    private void InitializeDeveloperOptionCommands()
    {
        ClearFramesCommand = Workspace.CreateCommand(ClearFrames, () => Workspace.IsSystemAdministrator);
        ToggleFrameCaptureCommand = Workspace.CreateCommand(ToggleFrameCapture, () => Workspace.IsSystemAdministrator);
        ToggleFrameFilterCommand = Workspace.CreateCommand(ToggleFrameFilter, () => Workspace.IsSystemAdministrator);
        ExportFramesCommand = Workspace.CreateCommand(ExportFrames, () => Workspace.IsSystemAdministrator);
        IncreaseManualFrameIntervalCommand = Workspace.CreateCommand(() => AdjustManualFrameInterval(1), () => IsManualFrameLoopEnabled);
        DecreaseManualFrameIntervalCommand = Workspace.CreateCommand(() => AdjustManualFrameInterval(-1), () => IsManualFrameLoopEnabled);
        SendManualFrameCommand = Workspace.CreateAsyncCommand(SendManualFrameAsync, () => Workspace.IsSystemAdministrator && Workspace.IsConnected && Workspace.CanChangeWorkspace);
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
