using System.Collections.Concurrent;
using System.ComponentModel;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Text.Json;
using System.Windows.Threading;
using DiagnosticFlashTool.App.Utilities;
using DiagnosticFlashTool.Application;
using DiagnosticFlashTool.Core.Can;
using DiagnosticFlashTool.Core.Configuration;
using DiagnosticFlashTool.Core.Diagnostics;
using DiagnosticFlashTool.Core.Firmware;
using DiagnosticFlashTool.Core.Flashing;
using DiagnosticFlashTool.Core.Util;
using Microsoft.Win32;

namespace DiagnosticFlashTool.App.ViewModels;

public sealed class FlashSessionViewModel : ObservableObject, IAsyncDisposable
{
    public WorkspaceViewModel Workspace { get; }
    public FlashDiagnosticsViewModel FlashDiagnostics { get; } = new();
    private SystemLogViewModel Log => Workspace.Log;
    private readonly BootFlowValidator _validator;
    private readonly FlashSessionService _session;
    private BootConfig? _savedFlow;
    internal event EventHandler<CanFrame>? FrameReceived;
    internal event EventHandler<CanFrame>? FrameSent;
    internal event Action<int?>? ExecutingStepChanged;

    internal FlashSessionViewModel(WorkspaceViewModel workspace, BootFlowValidator validator, FlashSessionService session)
    {
        Workspace = workspace;
        _validator = validator;
        _session = session;
        _session.FrameReceived += OnFrameReceived;
        _session.FrameSent += OnFrameSent;
        InitializeProjectFlashCommands();
        workspace.SavedFlowChanged += UpdateProjectFlowPreview;
        workspace.ProjectAlgorithmsChanged += () => UpdateProjectFlashConfiguration(_savedFlow);
        workspace.ProjectSelectionCommitted += LoadFirmwarePaths;
        workspace.PropertyChanged += OnWorkspaceChanged;
        workspace.CommandsChanged += RaiseCommandStates;
        StartFlashCommand.CanExecuteChanged += OnFlashCommandStateChanged;
    }

    private void OnFlashCommandStateChanged(object? sender, EventArgs args)
    {
        Workspace.IsFlashRunning = StartFlashCommand.IsRunning;
        CancelFlashCommand.RaiseCanExecuteChanged();
    }

    private void LoadFirmwarePaths()
    {
        // 配置加载期间也要更新固件路径，用户编辑路径仍受忙碌状态限制。
        if (SetProperty(ref _driverFilePath, Workspace.SelectedProject?.DriveFilePath ?? string.Empty, nameof(DriverFilePath)))
        {
            OnPropertyChanged(nameof(DriverFileDisplay));
        }
        if (SetProperty(ref _applicationFilePath, Workspace.SelectedProject?.FlashFilePath ?? string.Empty, nameof(ApplicationFilePath)))
        {
            OnPropertyChanged(nameof(ApplicationFileDisplay));
        }
    }

    private void OnWorkspaceChanged(object? sender, PropertyChangedEventArgs args)
    {
        switch (args.PropertyName)
        {
            case nameof(Workspace.SelectedProject):
                OnPropertyChanged(nameof(ProjectFlashHeaderText));
                OnPropertyChanged(nameof(ProjectFlashBusText));
                break;
            case nameof(Workspace.IsConnected):
                OnPropertyChanged(nameof(ConnectionActionText));
                RaiseDeviceStatusProperties();
                break;
            case nameof(Workspace.StatusKind):
            case nameof(Workspace.StatusText):
                RaiseDeviceStatusProperties();
                return;
            case nameof(Workspace.SelectedBootConfig):
                OnPropertyChanged(nameof(ProjectFlashHeaderText));
                return;
            case nameof(Workspace.WorkspaceDescription):
                OnPropertyChanged(nameof(FlashPageProjectIdText));
                break;
            case nameof(Workspace.SelectedDeviceType):
            case nameof(Workspace.SelectedBaudRate):
            case nameof(Workspace.SelectedBaudRateMode):
            case nameof(Workspace.SelectedCanFdDataBaudRate):
            case nameof(Workspace.DetectedCanDeviceInfo):
            case "":
                break;
            default:
                return;
        }
        RaiseConnectionDetailProperties();
    }

    private void RaiseCommandStates()
    {
        UpdateProjectFlashReadiness();
        ConnectCommand.RaiseCanExecuteChanged();
        ToggleConnectionCommand.RaiseCanExecuteChanged();
        BrowseDriverCommand.RaiseCanExecuteChanged();
        BrowseApplicationCommand.RaiseCanExecuteChanged();
        StartFlashCommand.RaiseCanExecuteChanged();
        CancelFlashCommand.RaiseCanExecuteChanged();
    }

    private void OnFrameReceived(object? sender, CanFrame frame) => FrameReceived?.Invoke(sender, frame);
    private void OnFrameSent(object? sender, CanFrame frame) => FrameSent?.Invoke(sender, frame);
    internal CanProtocol? ConnectedProtocol => _session.Connection?.ActiveProtocol;
    internal Task SendFrameAsync(CanFrame frame, CancellationToken cancellationToken) =>
        _session.SendFrameAsync(frame, cancellationToken);
    private string _driverFilePath = string.Empty;
    private string _applicationFilePath = string.Empty;
    private Task? _disposeTask;
    private int _progress;
    private readonly Stopwatch _flashStopwatch = new();
    private DateTimeOffset? _flashStartedAt;
    private DiagnosticStatusKind _downloadStatusKind = DiagnosticStatusKind.Neutral;
    private IReadOnlyList<ProjectFlowStep> _projectFlowSteps = [];
    private string _projectFlowNotice = "请在侧栏选择刷写项目。";

    public string RequestedProtocolText => CanProtocolExtensions.Parse(Workspace.ActiveFlashConfiguration?.CanProtocol).ToConfigValue();

    public string ActiveProtocolText => Workspace.IsConnected && ConnectedProtocol is { } protocol
        ? protocol.ToConfigValue()
        : RequestedProtocolText;

    public string ProtocolStatusText => Workspace.IsConnected && ConnectedProtocol is { } protocol
        ? protocol == CanProtocolExtensions.Parse(Workspace.ActiveFlashConfiguration?.CanProtocol)
            ? ActiveProtocolText
            : $"{ActiveProtocolText}（设备不支持 CAN FD，已回退）"
        : $"待连接：{RequestedProtocolText}";

    public string DriverFilePath
    {
        get => _driverFilePath;
        set
        {
            if (!Workspace.IsBusy)
            {
                if (SetProperty(ref _driverFilePath, value))
                {
                    OnPropertyChanged(nameof(DriverFileDisplay));
                }
                OnProjectFirmwarePathChanged();
            }
        }
    }

    public string ApplicationFilePath
    {
        get => _applicationFilePath;
        set
        {
            if (!Workspace.IsBusy)
            {
                if (SetProperty(ref _applicationFilePath, value))
                {
                    OnPropertyChanged(nameof(ApplicationFileDisplay));
                }
                OnProjectFirmwarePathChanged();
            }
        }
    }

    public int Progress
    {
        get => _progress;
        set
        {
            if (SetProperty(ref _progress, value))
            {
                OnPropertyChanged(nameof(ProgressText));
                OnPropertyChanged(nameof(DownloadStatusText));
                OnPropertyChanged(nameof(DownloadMonitorDetailText));
            }
        }
    }

    public DiagnosticStatusKind DownloadStatusKind
    {
        get => _downloadStatusKind;
        private set
        {
            if (SetProperty(ref _downloadStatusKind, value))
            {
                OnPropertyChanged(nameof(DownloadStatusText));
                OnPropertyChanged(nameof(DownloadMonitorDetailText));
            }
        }
    }

    public IReadOnlyList<ProjectFlowStep> ProjectFlowSteps
    {
        get => _projectFlowSteps;
        private set => SetProperty(ref _projectFlowSteps, value);
    }

    public string ProjectFlowNotice
    {
        get => _projectFlowNotice;
        private set => SetProperty(ref _projectFlowNotice, value);
    }

    public string BaudRateStatusText => Workspace.IsConnected
        ? $"{Workspace.SelectedBaudRate} / {Workspace.SelectedBaudRateMode}"
        : Workspace.SelectedBaudRateMode == WorkspaceViewModel.AutoBaudRateModeText ? "待自动搜索" : $"{Workspace.SelectedBaudRate} / {Workspace.SelectedBaudRateMode}";
    public string ConnectionSummaryText => Workspace.IsConnected
        ? $"{ConnectedDeviceText} / {ActiveProtocolText} / {Workspace.SelectedBaudRate}"
        : IsConnectionFailure ? "连接失败，请重试" : "等待设备连接";
    public string ConnectedDeviceText => _session.Connection?.DeviceInfo?.Model
        ?? Workspace.DetectedCanDeviceInfo?.Model
        ?? Workspace.SelectedDeviceType;
    public string ConnectionActionText => Workspace.IsConnected ? "断开设备" : "连接设备";
    public string DeviceStatusText => Workspace.IsConnected
        ? "设备在线"
        : IsConnectionFailure ? "连接失败" : "未连接";
    public DiagnosticStatusKind DeviceStatusKind => Workspace.IsConnected
        ? DiagnosticStatusKind.Success
        : IsConnectionFailure ? DiagnosticStatusKind.Error : DiagnosticStatusKind.Neutral;
    public string DownloadStatusText => DownloadStatusKind switch
    {
        DiagnosticStatusKind.Success => "已完成",
        DiagnosticStatusKind.Running => "下载中",
        DiagnosticStatusKind.Warning => "已取消",
        DiagnosticStatusKind.Error => "刷写失败",
        _ => Progress >= 100 ? "已完成" : "未开始"
    };

    public string DownloadMonitorDetailText => DownloadStatusKind switch
    {
        DiagnosticStatusKind.Running => ProgressText,
        DiagnosticStatusKind.Success => "100%",
        DiagnosticStatusKind.Warning => "已取消",
        DiagnosticStatusKind.Error => "请检查日志",
        _ => "等待刷写任务"
    };

    public string ProgressText => $"{Progress}%";
    public string FlashStartTimeText => _flashStartedAt?.ToString("HH:mm:ss", CultureInfo.InvariantCulture) ?? "—";

    public string FlashDurationText
    {
        get
        {
            if (_flashStartedAt is null)
            {
                return "—";
            }

            var elapsed = _flashStopwatch.Elapsed;
            return string.Create(CultureInfo.InvariantCulture,
                $"{(long)elapsed.TotalHours:00}:{elapsed.Minutes:00}:{elapsed.Seconds:00}");
        }
    }

    public string FlashPageProjectIdText => Workspace.WorkspaceDescription;

    private bool IsConnectionFailure => !Workspace.IsConnected
        && Workspace.StatusKind == DiagnosticStatusKind.Error
        && WorkspaceViewModel.ContainsAny(Workspace.StatusText, "connect failed", "connection failed", "连接失败");

    /// <summary>取消并等待会话命令退出，随后释放工作区持有的 CAN 连接。</summary>
    public ValueTask DisposeAsync() => new(_disposeTask ??= DisposeCoreAsync());

    private async Task DisposeCoreAsync()
    {
        _projectFirmwareCheck?.Cancel();
        try
        {
            await Task.WhenAll(ConnectCommand.CancelAndWaitAsync(), ToggleConnectionCommand.CancelAndWaitAsync(),
                StartFlashCommand.CancelAndWaitAsync());
        }
        finally
        {
            Workspace.SavedFlowChanged -= UpdateProjectFlowPreview;
            Workspace.ProjectSelectionCommitted -= LoadFirmwarePaths;
            Workspace.PropertyChanged -= OnWorkspaceChanged;
            Workspace.CommandsChanged -= RaiseCommandStates;
            StartFlashCommand.CanExecuteChanged -= OnFlashCommandStateChanged;
            _session.FrameReceived -= OnFrameReceived;
            _session.FrameSent -= OnFrameSent;
            try
            {
                await _session.DisposeAsync();
            }
            finally
            {
                Workspace.IsConnected = false;
            }
        }
    }

    private void ResetFlashProgress()
    {
        ResetProjectStepStatuses();
        FlashDiagnostics.Reset();
        Progress = 0;
        DownloadStatusKind = DiagnosticStatusKind.Neutral;
        UpdateProjectFlashReadiness();
        if (_flashStartedAt is null)
        {
            return;
        }

        _flashStartedAt = null;
        _flashStopwatch.Reset();
        OnPropertyChanged(nameof(FlashStartTimeText));
        OnPropertyChanged(nameof(FlashDurationText));
    }

    internal static void BrowseFirmware(Action<string> setPath)
    {
        var dialog = new OpenFileDialog
        {
            Filter = "Firmware files (*.s19;*.srec;*.mot;*.hex;*.bin)|*.s19;*.srec;*.mot;*.hex;*.bin|All files (*.*)|*.*",
            CheckFileExists = true
        };

        if (dialog.ShowDialog() == true)
        {
            setPath(dialog.FileName);
        }
    }

    internal void RaiseDeviceStatusProperties()
    {
        OnPropertyChanged(nameof(DeviceStatusText));
        OnPropertyChanged(nameof(DeviceStatusKind));
        OnPropertyChanged(nameof(ConnectionSummaryText));
    }

    private void RaiseConnectionDetailProperties()
    {
        OnPropertyChanged(nameof(BaudRateStatusText));
        OnPropertyChanged(nameof(ConnectionSummaryText));
        OnPropertyChanged(nameof(ConnectedDeviceText));
        OnPropertyChanged(nameof(RequestedProtocolText));
        OnPropertyChanged(nameof(ActiveProtocolText));
        OnPropertyChanged(nameof(ProtocolStatusText));
    }
    private bool CanConnect => _disposeTask is null && Workspace.CanChangeWorkspace
        && (!WorkspaceViewModel.IsFlashProjectsBuild || Workspace.HasSelectedProject);

    public string DriverFileDisplay => FilePathDisplayFormatter.GetFileName(DriverFilePath);
    public string ApplicationFileDisplay => FilePathDisplayFormatter.GetFileName(ApplicationFilePath);

    private void UpdateProjectFlowPreview(BootConfig? config, string emptyNotice = "当前 BOOT 配置没有流程节点。")
    {
        _savedFlow = config;
        ResetFlashProgress();
        ProjectFlowSteps = config?.Flow.Select(ProjectFlowStep.FromConfig).ToArray() ?? [];
        ProjectFlowNotice = ProjectFlowSteps.Count == 0 ? emptyNotice : string.Empty;
        UpdateProjectFlashConfiguration(config);
    }
    private CancellationTokenSource? _projectFirmwareCheck;
    private string _previewFlowFingerprint = string.Empty;
    private DiagnosticTransportOptions? _projectTransport;
    private uint? _projectBaudRate;
    private ProjectFlowStep? _runningProjectStep;
    private string _projectFlashTaskMessage = string.Empty;

    public IReadOnlyList<ProjectFlashFirmware> ProjectFirmwareFiles { get; private set; } = [];
    public bool HasProjectFlashFirmware => ProjectFirmwareFiles.Count > 0;
    public string ProjectFlashFirmwareEmptyText => ProjectFlowSteps.Count == 0
        ? ProjectFlowNotice
        : "当前流程无需选择固件文件。";

    public string ProjectFlashHeaderText => Workspace.SelectedProject is { } project
        ? $"项目 {project.ProjectName} · BOOT {Workspace.FlowConfigFileDisplay}"
        : string.Empty;

    public string ProjectFlashBusText => Workspace.SelectedProject is not { } project ? string.Empty
        : _projectTransport is null ? $"{project.CanProtocol} · {project.BaudRate}"
        : $"{project.CanProtocol} · {project.BaudRate} · {(_projectTransport.ExtendedFrame ? "扩展帧" : "标准帧")}";

    public string? ProjectFlashConfigurationError { get; private set; }
    public bool HasProjectFlashConfigurationError => ProjectFlashConfigurationError is not null;

    public string ProjectFlashDetailText => DownloadStatusKind != DiagnosticStatusKind.Neutral
        ? _projectFlashTaskMessage
        : ProjectFlashStartHint;

    public string ProjectFlashStartHint
    {
        get
        {
            if (ProjectFlowSteps.Count == 0)
            {
                return ProjectFlowNotice;
            }
            if (Workspace.IsBusy)
            {
                return StartFlashCommand.IsRunning ? "刷写任务进行中" : "设备操作进行中";
            }
            if (HasProjectFlashConfigurationError)
            {
                return "配置校验未通过，请查看刷写流程。";
            }
            if (ProjectFirmwareFiles.FirstOrDefault(file => file.StatusKind != DiagnosticStatusKind.Success) is { } file)
            {
                return file.StatusKind switch
                {
                    DiagnosticStatusKind.Error => $"请更换{file.Label}。",
                    DiagnosticStatusKind.Running => $"正在校验{file.Label}。",
                    _ => $"请选择{file.Label}。"
                };
            }
            return GetFlashConnectionIssue() ?? "已就绪，可以开始刷写。";
        }
    }

    private bool CanStartFlash() => _disposeTask is null && Workspace.CanChangeWorkspace
        && (Workspace.IsProjectWorkspace || Workspace.IsSystemAdministrator)
        && !HasProjectFlashConfigurationError && _projectTransport is not null
        && ProjectFirmwareFiles.All(file => file.StatusKind == DiagnosticStatusKind.Success)
        && GetFlashConnectionIssue() is null;

    private string? GetFlashConnectionIssue()
    {
        if (!Workspace.IsConnected || _session.Connection is not { } connection)
        {
            return "请连接设备。";
        }

        var protocol = CanProtocolExtensions.Parse(Workspace.SelectedProject?.CanProtocol);
        if (protocol == CanProtocol.Can && connection.ActiveProtocol == CanProtocol.CanFd)
        {
            return "项目要求经典 CAN，请断开后重新连接。";
        }
        if (protocol == CanProtocol.CanFd && connection.ActiveProtocol == CanProtocol.Can
            && (WorkspaceViewModel.IsFlashProjectsBuild || connection.DeviceInfo?.SupportsCanFd == true))
        {
            return connection.DeviceInfo?.SupportsCanFd == true
                ? "本次连接使用经典 CAN，请断开后按 CAN FD 项目重新连接。"
                : "请选择支持 CAN FD 的适配器，再重新连接。";
        }
        if (_projectBaudRate is { } projectBaudRate && projectBaudRate != connection.BaudRate)
        {
            return "连接波特率与当前项目不一致，请断开后重新连接。";
        }
        return null;
    }

    private void UpdateProjectFlashConfiguration(BootConfig? config)
    {
        _previewFlowFingerprint = config is null ? string.Empty : JsonSerializer.Serialize(config.Flow);
        _projectTransport = null;
        _projectBaudRate = null;
        ProjectFlashConfigurationError = null;
        if (Workspace.IsProjectFlowDraft)
        {
            ProjectFlashConfigurationError = "请先在流程配置中保存项目。";
        }
        else if (config is { Flow.Count: > 0 } && Workspace.SelectedProject is { } project)
        {
            var errors = _validator.ValidateAppFlow(config, project, out _).Where(issue => issue.Kind == FlashFlowIssueKind.Error)
                .Select(issue => issue.ToString()).ToList();
            try
            {
                var physical = ParseProjectCanId(project.PhysicalRequestId, "物理请求");
                var functional = ParseProjectCanId(project.FunctionalRequestId, "功能请求");
                var response = ParseProjectCanId(project.ResponseAddressId, "响应");
                _projectTransport = new()
                {
                    PhysicalRequestId = physical,
                    FunctionalRequestId = functional,
                    ResponseId = response,
                    ExtendedFrame = physical > WorkspaceViewModel.MaxStandardCanId || functional > WorkspaceViewModel.MaxStandardCanId || response > WorkspaceViewModel.MaxStandardCanId
                };
            }
            catch (InvalidDataException ex)
            {
                errors.Add(ex.Message);
            }

            if (WorkspaceViewModel.IsFlashProjectsBuild)
            {
                try
                {
                    _projectBaudRate = HexUtil.ParseBaudRate(project.BaudRate);
                    if (_projectBaudRate == 0)
                    {
                        errors.Add("项目 CAN 波特率必须大于零。");
                    }
                }
                catch (Exception ex) when (ex is FormatException or OverflowException)
                {
                    errors.Add("项目 CAN 波特率无效。");
                }
            }

            if (errors.Count > 0)
            {
                ProjectFlashConfigurationError = string.Join(Environment.NewLine, errors);
            }
        }

        OnPropertyChanged(nameof(ProjectFlashBusText));
        OnPropertyChanged(nameof(ProjectFlashConfigurationError));
        OnPropertyChanged(nameof(HasProjectFlashConfigurationError));
        OnPropertyChanged(nameof(ProjectFlashFirmwareEmptyText));
        UpdateProjectFlashOverview();
        _ = RefreshProjectFirmwareAsync();
    }

    private static uint ParseProjectCanId(string? value, string label)
    {
        if (!string.IsNullOrWhiteSpace(value))
        {
            try
            {
                var id = HexUtil.ParseUInt32(value);
                if (id <= WorkspaceViewModel.MaxExtendedCanId)
                {
                    return id;
                }
            }
            catch (Exception ex) when (ex is FormatException or OverflowException)
            {
                throw new InvalidDataException($"{label} CAN ID 格式无效。", ex);
            }
        }
        throw new InvalidDataException($"{label} CAN ID 必须填写有效的 29 位以内地址。");
    }

    private void OnProjectFirmwarePathChanged()
    {
        if (_savedFlow is not null)
        {
            ResetFlashProgress();
            _ = RefreshProjectFirmwareAsync();
        }
    }

    private async Task RefreshProjectFirmwareAsync()
    {
        _projectFirmwareCheck?.Cancel();
        var files = new List<ProjectFlashFirmware>(2);
        if (_savedFlow is { } config)
        {
            if (WorkspaceViewModel.RequiresDownloadStep(config, FlashStepKind.DownloadDriver))
            {
                var path = string.IsNullOrWhiteSpace(DriverFilePath) ? Workspace.SelectedProject?.DriveFilePath ?? string.Empty : DriverFilePath;
                files.Add(new(FirmwareImageKind.Driver, path, BrowseDriverCommand));
            }
            if (WorkspaceViewModel.RequiresDownloadStep(config, FlashStepKind.DownloadApplication))
            {
                var path = string.IsNullOrWhiteSpace(ApplicationFilePath) ? Workspace.SelectedProject?.FlashFilePath ?? string.Empty : ApplicationFilePath;
                files.Add(new(FirmwareImageKind.Application, path, BrowseApplicationCommand));
            }
        }

        SetProjectFlashFirmware(files.Select(file => file.HasFile
            ? file with { StatusKind = DiagnosticStatusKind.Running, StatusText = "校验中", StatusDetail = "正在校验文件。" }
            : MissingProjectFirmware(file)).ToArray());
        if (!files.Any(file => file.HasFile))
        {
            return;
        }

        // 路径或项目切换后，旧解析结果可能仍在返回；它们不能更新新任务的状态。
        using var check = new CancellationTokenSource();
        _projectFirmwareCheck = check;
        try
        {
            var validated = await Task.Run(() => CheckProjectFirmware(files, check.Token), check.Token);
            if (ReferenceEquals(_projectFirmwareCheck, check) && !check.IsCancellationRequested)
            {
                SetProjectFlashFirmware(validated.Select(result => result.Row).ToArray());
            }
        }
        catch (OperationCanceledException) when (check.IsCancellationRequested)
        {
        }
        finally
        {
            if (ReferenceEquals(_projectFirmwareCheck, check))
            {
                _projectFirmwareCheck = null;
            }
        }
    }

    private (ProjectFlashFirmware Row, FirmwareImage? Image)[] CheckProjectFirmware(
        IReadOnlyList<ProjectFlashFirmware> files, CancellationToken cancellationToken)
    {
        return files.Select(file =>
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (!file.HasFile)
            {
                return (MissingProjectFirmware(file), (FirmwareImage?)null);
            }

            try
            {
                if (!File.Exists(file.FilePath))
                {
                    throw new FileNotFoundException("文件不存在，请重新选择。", file.FilePath);
                }
                var image = Workspace.FirmwareLoader.Load(file.FilePath, file.Kind);
                if (image.Length == 0)
                {
                    throw new InvalidDataException("文件没有可刷写的数据。");
                }
                return (file with
                {
                    StatusKind = DiagnosticStatusKind.Success,
                    StatusText = "已校验",
                    StatusDetail = $"0x{image.StartAddress:X8} · {image.Length:N0} 字节"
                }, image);
            }
            catch (Exception ex) when (ex is IOException or InvalidDataException or UnauthorizedAccessException
                or ArgumentException or FormatException or OverflowException or NotSupportedException)
            {
                return (file with
                {
                    StatusKind = DiagnosticStatusKind.Error,
                    StatusText = "文件无效",
                    StatusDetail = ex.Message
                }, (FirmwareImage?)null);
            }
        }).ToArray();
    }

    private static ProjectFlashFirmware MissingProjectFirmware(ProjectFlashFirmware file) => file with
    {
        StatusKind = DiagnosticStatusKind.Warning,
        StatusText = "必选",
        StatusDetail = "请选择固件文件。"
    };

    private void SetProjectFlashFirmware(IReadOnlyList<ProjectFlashFirmware> files)
    {
        ProjectFirmwareFiles = files;
        OnPropertyChanged(nameof(ProjectFirmwareFiles));
        OnPropertyChanged(nameof(HasProjectFlashFirmware));
        UpdateProjectFlashReadiness();
        StartFlashCommand.RaiseCanExecuteChanged();
    }

    private void UpdateProjectFlashReadiness()
    {
        OnPropertyChanged(nameof(ProjectFlashStartHint));
        OnPropertyChanged(nameof(ProjectFlashDetailText));
        OnPropertyChanged(nameof(ProjectFlashQueueStatusKind));
        OnPropertyChanged(nameof(ProjectFlashQueueStatusText));
    }

    private void ResetProjectStepStatuses()
    {
        _runningProjectStep = null;
        ExecutingStepChanged?.Invoke(null);
        foreach (var step in ProjectFlowSteps)
        {
            step.SetStatus(DiagnosticStatusKind.Neutral);
        }
        ResetProjectFlashOverview();
    }

    private void ReportProjectFlashProgress(FlashProgress item)
    {
        // 传输权重取整可能在最后的 ECU 确认前到达 100%。
        Progress = Math.Clamp(item.Percent, 0, 99);
        var message = item.Message;
        if (item.StepIndex is { } index && index >= 0 && index < ProjectFlowSteps.Count)
        {
            var step = ProjectFlowSteps[index];
            var kind = item.IsStepComplete ? DiagnosticStatusKind.Success : DiagnosticStatusKind.Running;
            var statusChanged = step.StatusKind != kind;
            step.SetStatus(kind);
            _runningProjectStep = item.IsStepComplete ? null : step;
            if (TrackProjectFlashStage(step, item.DownloadPhase) || statusChanged)
            {
                UpdateProjectFlashOverview();
            }
            var detail = item.DownloadPhase.HasValue ? item.Message : step.Description;
            message = $"第 {step.Sequence} / {ProjectFlowSteps.Count} 步{(item.IsStepComplete ? "已完成" : "")} · {detail}";
        }

        ExecutingStepChanged?.Invoke(item.IsStepComplete ? null : item.StepId);
        SetProjectFlashTaskMessage(message, DiagnosticStatusKind.Running);
    }

    private void SetProjectFlashTaskMessage(string message, DiagnosticStatusKind kind)
    {
        if (_projectFlashTaskMessage == message && DownloadStatusKind == kind)
        {
            return;
        }

        _projectFlashTaskMessage = message;
        DownloadStatusKind = kind;
        UpdateProjectFlashReadiness();
        Workspace.SetStatus(message, kind);
    }

    private void CompleteProjectFlashTask(string message, DiagnosticStatusKind kind)
    {
        FlashDiagnostics.Finish(message, kind);
        if (_runningProjectStep is { } step)
        {
            step.SetStatus(kind, message);
            message = $"第 {step.Sequence} 步 {step.Description} · {message}";
            _runningProjectStep = null;
            UpdateProjectFlashOverview();
        }
        ExecutingStepChanged?.Invoke(null);
        SetProjectFlashTaskMessage(message, kind);
    }

    private void ApplyFlashNotifications(
        FlashRunNotifications notifications, IReadOnlyList<FlashStepConfig> flow, bool captureCommunication)
    {
        while (notifications.Pending.TryDequeue(out var update))
        {
            if (update.Progress is { } progress)
            {
                ReportProjectFlashProgress(progress);
                if (captureCommunication && progress.StepIndex is { } index)
                {
                    FlashDiagnostics.ReportNode(index, flow[index].Name, progress.IsStepComplete, update.Timestamp);
                }
            }
            else if (update.Communication is { } message)
            {
                FlashDiagnostics.AddCommunication(message);
            }
        }
    }

    public AsyncRelayCommand ConnectCommand { get; private set; } = null!;
    public AsyncRelayCommand ToggleConnectionCommand { get; private set; } = null!;
    public RelayCommand BrowseDriverCommand { get; private set; } = null!;
    public RelayCommand BrowseApplicationCommand { get; private set; } = null!;
    public AsyncRelayCommand StartFlashCommand { get; private set; } = null!;
    public RelayCommand CancelFlashCommand { get; private set; } = null!;

    private async Task StartFlashAsync(CancellationToken cancellationToken)
    {
        var connection = _session.Connection;
        var project = Workspace.SelectedProject;
        var projectTransport = _projectTransport;
        var bootFile = Workspace.SelectedBootConfig;
        if (connection is null || project is null || projectTransport is null || bootFile is null)
        {
            return;
        }
        var logProjectName = project.ProjectName;
        var firmwareFiles = ProjectFirmwareFiles;

        void AppendFlashLog(string message, string? displayMessage = null) =>
            Log.AppendLog(message, logProjectName, displayMessage, flashTask: true);

        var durationTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
        durationTimer.Tick += (_, _) => OnPropertyChanged(nameof(FlashDurationText));

        try
        {
            Workspace.IsBusy = true;
            ResetProjectStepStatuses();
            FlashDiagnostics.Reset("正在复查配置和固件…");
            Progress = 0;
            _flashStartedAt = DateTimeOffset.Now;
            _flashStopwatch.Restart();
            OnPropertyChanged(nameof(FlashStartTimeText));
            OnPropertyChanged(nameof(FlashDurationText));
            durationTimer.Start();
            SetProjectFlashTaskMessage("正在复查配置和固件", DiagnosticStatusKind.Running);
            AppendFlashLog("正在复查配置和固件。");

            var bootConfig = await Task.Run(() => Workspace.BootRepository.Load(bootFile), cancellationToken);
            // 使用与流程预览一致的执行顺序和参数。外部更新后由操作者重新加载并核对。
            if (!string.Equals(_previewFlowFingerprint, JsonSerializer.Serialize(bootConfig.Flow), StringComparison.Ordinal))
            {
                throw new InvalidOperationException(
                    "BOOT 流程文件已更新，请重新加载项目并核对刷写流程。");
            }

            var flowIssues = _validator.ValidateAppFlow(bootConfig, project, out var algorithms);
            var errors = flowIssues.Where(issue => issue.Kind == FlashFlowIssueKind.Error).ToArray();
            if (errors.Length > 0)
            {
                throw new InvalidDataException(string.Join(Environment.NewLine, errors));
            }

            foreach (var warning in flowIssues.Where(issue => issue.Kind == FlashFlowIssueKind.Warning))
            {
                AppendFlashLog($"流程提示：{warning}");
            }

            // 文件可能在首次校验后被替换。发送任何诊断请求前，从磁盘重新解析本次实际使用的内容。
            var firmware = await Task.Run(() => CheckProjectFirmware(firmwareFiles, cancellationToken), cancellationToken);
            SetProjectFlashFirmware(firmware.Select(item => item.Row).ToArray());
            foreach (var (row, image) in firmware)
            {
                if (image is null)
                {
                    throw new InvalidDataException($"{row.Label} · {row.StatusDetail}");
                }
                AppendFlashLog($"{row.Label}已加载 {row.FileName} · {row.StatusDetail}");
            }
            var firmwareSet = new FirmwareSet
            {
                Driver = firmware.FirstOrDefault(item => item.Row.Kind == FirmwareImageKind.Driver).Image,
                Application = firmware.FirstOrDefault(item => item.Row.Kind == FirmwareImageKind.Application).Image
            };
            cancellationToken.ThrowIfCancellationRequested();

            var options = new DiagnosticTransportOptions
            {
                PhysicalRequestId = projectTransport.PhysicalRequestId,
                FunctionalRequestId = projectTransport.FunctionalRequestId,
                ResponseId = projectTransport.ResponseId,
                ExtendedFrame = projectTransport.ExtendedFrame,
                Channel = uint.TryParse(Workspace.SelectedCanChannel, out var selectedChannel)
                    ? selectedChannel
                    : 0,
                FrameDataLength = connection.ActiveProtocol == CanProtocol.CanFd ? 64 : 8
            };

            var captureCommunication = Workspace.IsSystemAdministrator;
            var notifications = new FlashRunNotifications();
            var notificationTimer = new DispatcherTimer(DispatcherPriority.Background)
            {
                Interval = TimeSpan.FromMilliseconds(100)
            };
            notificationTimer.Tick += (_, _) => ApplyFlashNotifications(notifications, bootConfig.Flow, captureCommunication);
            notificationTimer.Start();
            FlashResult result;
            try
            {
                result = await _session.FlashAsync(
                    new FlashExecutionRequest(bootConfig, firmwareSet)
                    {
                        CommunicationProgress = captureCommunication ? notifications : null,
                        LogProgress = new Progress<string>(line =>
                        {
                            // 执行器的原始日志已带时间，紧凑列表把时间放在独立列。
                            var prefixEnd = line.StartsWith('[') ? line.IndexOf("] ", StringComparison.Ordinal) : -1;
                            AppendFlashLog(line, prefixEnd < 0 ? line : line[(prefixEnd + 2)..]);
                        })
                    },
                    options,
                    algorithms.Security,
                    algorithms.Crc,
                    notifications,
                    cancellationToken);
            }
            finally
            {
                notificationTimer.Stop();
                ApplyFlashNotifications(notifications, bootConfig.Flow, captureCommunication);
            }

            var resultMessage = result.Success
                ? "刷写完成"
                : string.IsNullOrWhiteSpace(result.UserMessage) ? "刷写失败" : result.UserMessage;
            CompleteProjectFlashTask(resultMessage, result.Success ? DiagnosticStatusKind.Success : DiagnosticStatusKind.Error);
            Progress = result.Success ? 100 : Progress;
        }
        catch (OperationCanceledException)
        {
            CompleteProjectFlashTask("刷写已取消", DiagnosticStatusKind.Warning);
            // 执行器会记录执行中的取消。预检期间取消时由这里补记。
            const string canceledLog = "刷写已取消。";
            if (Log.ProjectFlashLogEntries.All(entry => entry.DisplayMessage != canceledLog))
            {
                AppendFlashLog(canceledLog);
            }
        }
        catch (Exception ex)
        {
            CompleteProjectFlashTask(ex.Message, DiagnosticStatusKind.Error);
            AppendFlashLog($"刷写失败：{ex.Message}");
        }
        finally
        {
            durationTimer.Stop();
            _flashStopwatch.Stop();
            OnPropertyChanged(nameof(FlashDurationText));
            Workspace.IsBusy = false;
        }
    }

    private sealed class FlashRunNotifications : IProgress<FlashProgress>, IProgress<FlashCommunication>
    {
        // 进度与报文共用队列，批量刷新时先处理节点开始通知，再添加该节点的报文。
        public ConcurrentQueue<(FlashProgress? Progress, FlashCommunication? Communication, DateTimeOffset Timestamp)> Pending { get; } = new();

        public void Report(FlashProgress value) => Pending.Enqueue((value, null, DateTimeOffset.Now));

        public void Report(FlashCommunication value) => Pending.Enqueue((null, value, value.Timestamp));
    }

    private Task ToggleConnectionAsync(CancellationToken cancellationToken)
        => Workspace.IsConnected ? DisconnectAsync(cancellationToken) : ConnectAsync(cancellationToken);

    private async Task ConnectAsync(CancellationToken cancellationToken)
    {
        try
        {
            Workspace.IsBusy = true;
            if (Workspace.DetectedCanDeviceInfo is null)
            {
                await ProbeCanDeviceCoreAsync(cancellationToken);
            }

            var mode = Workspace.GetBaudRateSelectionMode();
            var candidates = ResolveBaudRateCandidates(mode);
            Exception? lastError = null;
            foreach (var baudRate in candidates)
            {
                cancellationToken.ThrowIfCancellationRequested();
                try
                {
                    await _session.ConnectAsync(CreateCanDeviceOptions(baudRate), cancellationToken);
                    if (mode != BaudRateSelectionMode.Auto
                        || string.Equals(Workspace.SelectedDeviceType, "Mock", StringComparison.OrdinalIgnoreCase)
                        || await _session.WaitForBusTrafficAsync(TimeSpan.FromMilliseconds(500), cancellationToken))
                    {
                        Workspace.SelectedBaudRate = baudRate;
                        break;
                    }

                    await _session.DisconnectAsync();
                }
                catch (Exception ex) when (ex is not OperationCanceledException)
                {
                    lastError = ex;
                    await _session.DisconnectAsync();
                }
            }

            if (_session.Connection is not { } connection)
            {
                throw lastError ?? new InvalidOperationException(
                    mode == BaudRateSelectionMode.Auto
                        ? "自动波特率搜索期间未监听到总线报文，请确认总线有通信，或改用指定/跟随项目模式。"
                        : "没有可用的 CAN 波特率。");
            }

            Workspace.IsConnected = true;
            Workspace.ApplyDetectedDeviceInfo(connection.DeviceInfo);
            Workspace.SetStatus("CAN 已连接", DiagnosticStatusKind.Success);
            var requestedProtocol = CanProtocolExtensions.Parse(Workspace.ActiveFlashConfiguration?.CanProtocol);
            if (requestedProtocol == CanProtocol.CanFd && connection.ActiveProtocol == CanProtocol.Can)
            {
                Log.AppendLog("当前适配器不支持 CAN FD，连接已回退为经典 CAN。");
            }

            Log.AppendLog($"CAN 已连接：{ConnectedDeviceText}，{Workspace.SelectedBaudRate}，{connection.ActiveProtocol.ToConfigValue()}，通道 {Workspace.SelectedCanChannel}");
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            await _session.DisconnectAsync();
            Workspace.IsConnected = false;
            Workspace.SetStatus("已取消连接设备", DiagnosticStatusKind.Neutral);
        }
        catch (Exception ex)
        {
            await _session.DisconnectAsync();
            Workspace.SetStatus("连接失败", DiagnosticStatusKind.Error);
            Log.AppendLog($"连接失败：{ex.Message}");
            Workspace.IsConnected = false;
        }
        finally
        {
            Workspace.IsBusy = false;
        }
    }

    private async Task DisconnectAsync(CancellationToken cancellationToken)
    {
        try
        {
            Workspace.IsBusy = true;
            await _session.DisconnectAsync(cancellationToken);

            Workspace.IsConnected = false;
            if (WorkspaceViewModel.IsFlashProjectsBuild && Workspace.SelectedProject is { } project)
            {
                Workspace.SelectedBaudRate = project.BaudRate;
            }
            Workspace.SetStatus("CAN 已断开", DiagnosticStatusKind.Neutral);
            Log.AppendLog("CAN 已断开。");
        }
        finally
        {
            Workspace.IsBusy = false;
        }
    }

    private CanDeviceOptions CreateCanDeviceOptions(string baudRate) => new()
    {
        DeviceType = Workspace.DetectedCanDeviceInfo is { DeviceType: > 0 } detected
            ? detected.DeviceType.ToString()
            : Workspace.SelectedDeviceType,
        DeviceIndex = Workspace.DetectedCanDeviceInfo?.DeviceIndex ?? 0,
        BaudRate = HexUtil.ParseBaudRate(baudRate),
        Channel = uint.TryParse(Workspace.SelectedCanChannel, out var channel) ? channel : 0,
        Protocol = CanProtocolExtensions.Parse(Workspace.ActiveFlashConfiguration?.CanProtocol),
        CanFdDataBaudRate = ParseFlexibleBaudRate(Workspace.SelectedCanFdDataBaudRate),
        UseBitRateSwitch = Workspace.UseBitRateSwitch
    };

    internal async Task ProbeCanDeviceCoreAsync(CancellationToken cancellationToken)
    {
        var info = await _session.ProbeAsync(Workspace.SelectedDeviceType, cancellationToken);
        cancellationToken.ThrowIfCancellationRequested();
        if (info is null)
        {
            Workspace.DetectedCanDeviceInfo = null;
            throw new InvalidOperationException("未检测到可用的 CAN 设备，请检查硬件连接和驱动。");
        }

        Workspace.ApplyDetectedDeviceInfo(info);
        Workspace.SetStatus("CAN 设备检测完成", DiagnosticStatusKind.Success);
        Log.AppendLog($"检测到 CAN 设备：{Workspace.DetectedDeviceText}，{Workspace.CanFdCapabilityText}");
    }

    private IReadOnlyList<string> ResolveBaudRateCandidates(BaudRateSelectionMode mode)
    {
        if (mode == BaudRateSelectionMode.Project)
        {
            if (Workspace.ActiveFlashConfiguration is null)
            {
                throw new InvalidOperationException("跟随项目波特率时必须先选择项目。");
            }

            return [Workspace.ActiveFlashConfiguration.BaudRate];
        }

        if (mode == BaudRateSelectionMode.Fixed)
        {
            return [Workspace.SelectedBaudRate];
        }

        return new[] { Workspace.ActiveFlashConfiguration?.BaudRate, Workspace.SelectedBaudRate }
            .Concat(Workspace.BaudRates)
            .Where(value => !string.IsNullOrWhiteSpace(value))
            .Select(value => value!)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToArray();
    }

    private static uint ParseFlexibleBaudRate(string value)
    {
        var normalized = value.Trim().ToUpperInvariant();
        if (normalized.EndsWith('M'))
        {
            return uint.Parse(normalized[..^1], System.Globalization.CultureInfo.InvariantCulture) * 1_000_000;
        }

        return HexUtil.ParseBaudRate(normalized);
    }


    private void InitializeProjectFlashCommands()
    {
        ConnectCommand = Workspace.CreateAsyncCommand(ConnectAsync, () => !Workspace.IsConnected && CanConnect);
        ToggleConnectionCommand = Workspace.CreateAsyncCommand(ToggleConnectionAsync,
            () => CanConnect || _disposeTask is null && Workspace.IsConnected && Workspace.CanChangeWorkspace);
        BrowseDriverCommand = Workspace.CreateCommand(() => BrowseFirmware(path => DriverFilePath = path), () => Workspace.CanChangeWorkspace);
        BrowseApplicationCommand = Workspace.CreateCommand(() => BrowseFirmware(path => ApplicationFilePath = path), () => Workspace.CanChangeWorkspace);
        StartFlashCommand = Workspace.CreateAsyncCommand(StartFlashAsync, CanStartFlash);
        CancelFlashCommand = Workspace.CreateCommand(() => StartFlashCommand.Cancel(), () => StartFlashCommand.IsRunning);
    }
    internal ProjectFlowStep? LastProjectFlashStep { get; private set; }
    private ProjectFlowStep? _projectDownloadStep;
    private FirmwareDownloadPhase? _projectDownloadPhase;
    private IReadOnlyList<ProjectFlashStage> _projectFlashStages = [];
    private string _projectFlashPackageProgressText = "0 / 0";
    public IReadOnlyList<ProjectFlashStage> ProjectFlashStages => _projectFlashStages;
    public string ProjectFlashPackageProgressText => _projectFlashPackageProgressText;

    public DiagnosticStatusKind ProjectFlashQueueStatusKind => DownloadStatusKind switch
    {
        not DiagnosticStatusKind.Neutral => DownloadStatusKind,
        _ when Workspace.IsBusy || ProjectFirmwareFiles.Any(file => file.StatusKind == DiagnosticStatusKind.Running)
            => DiagnosticStatusKind.Running,
        _ when HasProjectFlashConfigurationError || ProjectFirmwareFiles.Any(file => file.StatusKind == DiagnosticStatusKind.Error)
            => DiagnosticStatusKind.Error,
        _ when CanStartFlash() => DiagnosticStatusKind.Success,
        _ when Workspace.HasSelectedProject => DiagnosticStatusKind.Warning,
        _ => DiagnosticStatusKind.Neutral
    };

    public string ProjectFlashQueueStatusText => DownloadStatusKind switch
    {
        DiagnosticStatusKind.Running => "刷写中",
        not DiagnosticStatusKind.Neutral => DownloadStatusText,
        _ => ProjectFlashQueueStatusKind switch
        {
            DiagnosticStatusKind.Running => "准备中",
            DiagnosticStatusKind.Success => "已就绪",
            DiagnosticStatusKind.Neutral => "未开始",
            _ => "未就绪"
        }
    };

    private void ResetProjectFlashOverview()
    {
        LastProjectFlashStep = null;
        _projectDownloadStep = null;
        _projectDownloadPhase = null;
        Log.ProjectFlashLogEntries.Clear();
        UpdateProjectFlashOverview();
    }

    private bool TrackProjectFlashStage(ProjectFlowStep step, FirmwareDownloadPhase? phase)
    {
        LastProjectFlashStep = step;
        if (step.Kind == FlashStepKind.Uds || (_projectDownloadStep == step && _projectDownloadPhase == phase))
        {
            return false;
        }

        _projectDownloadStep = step;
        _projectDownloadPhase = phase;
        return true;
    }

    private void UpdateProjectFlashOverview()
    {
        var downloadSteps = ProjectFlowSteps.Where(step => step.Kind != FlashStepKind.Uds).ToArray();
        var crcSteps = ProjectFlowSteps.Where(step => step.CrcVariables.Count > 0).ToArray();
        var packages = downloadSteps.GroupBy(step => step.Kind).ToArray();
        var completed = packages.Count(package =>
        {
            var variable = package.Key == FlashStepKind.DownloadDriver ? "driver.crc" : "application.crc";
            var checks = crcSteps.Where(step => step.CrcVariables.Contains(variable)).ToArray();
            return package.All(step => step.StatusKind == DiagnosticStatusKind.Success)
                   && (!package.Any(step => !string.IsNullOrWhiteSpace(step.CrcAlgorithm)) || checks.Length > 0)
                   && checks.All(step => step.StatusKind == DiagnosticStatusKind.Success);
        });
        SetProperty(ref _projectFlashPackageProgressText, $"{completed} / {packages.Length}",
            nameof(ProjectFlashPackageProgressText));

        IReadOnlyList<ProjectFlashStage> stages = [];
        if (ProjectFlowSteps.Count > 0)
        {
            var sessionSteps = ProjectFlowSteps.Where(step => step.ServiceId is 0x10 or 0x27).ToArray();
            var (sessionService, sessionTitle) = (
                sessionSteps.Any(step => step.ServiceId == 0x10), sessionSteps.Any(step => step.ServiceId == 0x27)) switch
            {
                (true, false) => ("0x10", "会话控制"),
                (false, true) => ("0x27", "安全访问"),
                _ => ("0x10 / 0x27", "会话与安全解锁")
            };
            var eraseSteps = ProjectFlowSteps.Where(step => step.IsMemoryErase).ToArray();
            var crcService = string.Join(" / ", crcSteps.Select(step => step.RoutineId is { } routine
                ? $"0x31 ({routine:X4})" : step.ServiceId is { } service ? $"0x{service:X2}" : "—").Distinct());
            var crcAlgorithms = downloadSteps.Select(step => step.CrcAlgorithm?.Trim())
                .Where(algorithm => !string.IsNullOrEmpty(algorithm)).Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
            var crcTitle = crcSteps.Length > 0 && crcAlgorithms.Length == 1 ? $"{crcAlgorithms[0]} 校验" : "CRC 校验";
            var download = _projectDownloadStep ?? downloadSteps.FirstOrDefault();

            stages =
            [
                CreateNodeStage(sessionService, sessionTitle, sessionSteps),
                CreateNodeStage("0x31 (FF00)", "擦除目标内存", eraseSteps),
                CreateTransferStage("0x34", "请求下载协商", download, FirmwareDownloadPhase.RequestDownload),
                CreateTransferStage("0x36", "分块数据传输", download, FirmwareDownloadPhase.TransferData),
                CreateTransferStage("0x37", "退出数据传输", download, FirmwareDownloadPhase.RequestTransferExit),
                CreateNodeStage(crcSteps.Length > 0 ? crcService : "—", crcTitle, crcSteps)
            ];
        }

        if (!_projectFlashStages.SequenceEqual(stages))
        {
            _projectFlashStages = stages;
            OnPropertyChanged(nameof(ProjectFlashStages));
        }
    }

    private static ProjectFlashStage CreateNodeStage(
        string service, string title, IReadOnlyList<ProjectFlowStep> steps)
    {
        if (steps.Count == 0)
        {
            return new(service, title, DiagnosticStatusKind.Neutral, "未配置");
        }

        var kind = steps.Any(step => step.StatusKind == DiagnosticStatusKind.Error) ? DiagnosticStatusKind.Error
            : steps.Any(step => step.StatusKind == DiagnosticStatusKind.Warning) ? DiagnosticStatusKind.Warning
            : steps.Any(step => step.IsExecuting) ? DiagnosticStatusKind.Running
            : steps.All(step => step.StatusKind == DiagnosticStatusKind.Success) ? DiagnosticStatusKind.Success
            : DiagnosticStatusKind.Neutral;
        var statusText = kind == DiagnosticStatusKind.Neutral
                         && steps.Any(step => step.StatusKind == DiagnosticStatusKind.Success)
            ? "部分完成" : ProjectFlowStep.GetStatusText(kind);
        return new(service, title, kind, statusText);
    }

    private ProjectFlashStage CreateTransferStage(
        string service, string title, ProjectFlowStep? download, FirmwareDownloadPhase phase)
    {
        if (download is null)
        {
            return new(service, title, DiagnosticStatusKind.Neutral, "未配置");
        }

        // 多个地址块各自协商和退出，三个传输状态跟随当前地址块重新推进。
        var kind = download.StatusKind == DiagnosticStatusKind.Success
                   || _projectDownloadPhase is { } active && phase < active
            ? DiagnosticStatusKind.Success
            : phase == _projectDownloadPhase ? download.StatusKind : DiagnosticStatusKind.Neutral;
        return new(service, title, kind, ProjectFlowStep.GetStatusText(kind));
    }
}
