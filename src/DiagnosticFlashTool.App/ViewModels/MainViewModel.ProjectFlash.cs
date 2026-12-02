using System.IO;
using System.Text.Json;
using DiagnosticFlashTool.Core.Can;
using DiagnosticFlashTool.Core.Configuration;
using DiagnosticFlashTool.Core.Diagnostics;
using DiagnosticFlashTool.Core.Firmware;
using DiagnosticFlashTool.Core.Flashing;
using DiagnosticFlashTool.Core.Util;

namespace DiagnosticFlashTool.App.ViewModels;

// 按所选项目预览流程、校验所需固件，并将刷写进度更新到对应的流程步骤。
public sealed partial class MainViewModel
{
    private CancellationTokenSource? _projectFirmwareCheck;
    private string _previewFlowFingerprint = string.Empty;
    private DiagnosticTransportOptions? _projectTransport;
    private ProjectFlowStep? _runningProjectStep;
    private string _projectFlashTaskMessage = string.Empty;

    public IReadOnlyList<ProjectFlashFirmware> ProjectFirmwareFiles { get; private set; } = [];
    public bool HasProjectFlashFirmware => ProjectFirmwareFiles.Count > 0;
    public string ProjectFlashFirmwareEmptyText => ProjectFlowSteps.Count == 0
        ? ProjectFlowNotice
        : "当前流程无需选择固件文件。";

    public string ProjectFlashHeaderText => SelectedProject is { } project
        ? $"项目 {project.ProjectName} · BOOT {FlowConfigFileDisplay}"
        : string.Empty;

    public string ProjectFlashBusText => SelectedProject is not { } project ? string.Empty
        : _projectTransport is null ? $"{project.CanProtocol} · {project.BaudRate}"
        : $"{project.CanProtocol} · {project.BaudRate} · {(_projectTransport.ExtendedFrame ? "扩展帧" : "标准帧")}";

    public string? ProjectFlashConfigurationError { get; private set; }
    public bool HasProjectFlashConfigurationError => ProjectFlashConfigurationError is not null;

    public string ProjectFlashDetailText => DownloadStatusKind != DiagnosticStatusKind.Neutral
        ? _projectFlashTaskMessage
        : ProjectFlowSteps.Count > 0 ? ProjectFlashStartHint : string.Empty;

    public string ProjectFlashStartHint
    {
        get
        {
            if (ProjectFlowSteps.Count == 0)
            {
                return ProjectFlowNotice;
            }
            if (IsBusy)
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

    private bool CanStartFlash() => !IsBusy && (IsProjectWorkspace || IsSystemAdministrator)
        && !HasProjectFlashConfigurationError && _projectTransport is not null
        && ProjectFirmwareFiles.All(file => file.StatusKind == DiagnosticStatusKind.Success)
        && GetFlashConnectionIssue() is null;

    private string? GetFlashConnectionIssue()
    {
        if (!IsConnected || _canDevice is null)
        {
            return "请连接设备。";
        }

        var protocol = CanProtocolExtensions.Parse(SelectedProject?.CanProtocol);
        if (protocol == CanProtocol.Can && _canDevice.ActiveProtocol == CanProtocol.CanFd)
        {
            return "项目要求经典 CAN，请断开后重新连接。";
        }
        if (protocol == CanProtocol.CanFd && _canDevice.ActiveProtocol == CanProtocol.Can
            && _canDevice.DeviceInfo?.SupportsCanFd == true)
        {
            return "本次连接使用经典 CAN，请断开后按 CAN FD 项目重新连接。";
        }
        return null;
    }

    private void UpdateProjectFlashConfiguration(BootConfig? config)
    {
        _previewFlowFingerprint = config is null ? string.Empty : JsonSerializer.Serialize(config.Flow);
        _projectTransport = null;
        ProjectFlashConfigurationError = null;
        if (IsProjectFlowDraft)
        {
            ProjectFlashConfigurationError = "请先在流程配置中保存项目。";
        }
        else if (config is { Flow.Count: > 0 } && SelectedProject is { } project)
        {
            var errors = ValidateAppFlow(config).Where(issue => issue.Kind == FlashFlowIssueKind.Error)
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
                    ExtendedFrame = physical > MaxStandardCanId || functional > MaxStandardCanId || response > MaxStandardCanId
                };
            }
            catch (InvalidDataException ex)
            {
                errors.Add(ex.Message);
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
        _ = RefreshProjectFirmwareAsync();
    }

    private static uint ParseProjectCanId(string? value, string label)
    {
        if (!string.IsNullOrWhiteSpace(value))
        {
            try
            {
                var id = HexUtil.ParseUInt32(value);
                if (id <= MaxExtendedCanId)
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
        if (_loadedFlowConfig is not null)
        {
            ResetFlashProgress();
            _ = RefreshProjectFirmwareAsync();
        }
    }

    private async Task RefreshProjectFirmwareAsync()
    {
        _projectFirmwareCheck?.Cancel();
        var files = new List<ProjectFlashFirmware>(2);
        if (_loadedFlowConfig is { } config)
        {
            if (RequiresDownloadStep(config, FlashStepKind.DownloadDriver))
            {
                var path = string.IsNullOrWhiteSpace(DriverFilePath) ? SelectedProject?.DriveFilePath ?? string.Empty : DriverFilePath;
                files.Add(new(FirmwareImageKind.Driver, path, BrowseDriverCommand));
            }
            if (RequiresDownloadStep(config, FlashStepKind.DownloadApplication))
            {
                var path = string.IsNullOrWhiteSpace(ApplicationFilePath) ? SelectedProject?.FlashFilePath ?? string.Empty : ApplicationFilePath;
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
                var image = _firmwareLoader.Load(file.FilePath, file.Kind);
                if (image.Length == 0)
                {
                    throw new InvalidDataException("文件没有可刷写的数据。");
                }
                return (file with
                {
                    StatusKind = DiagnosticStatusKind.Success,
                    StatusText = "已校验",
                    StatusDetail = $"{image.Length:N0} 字节 · 起始地址 0x{image.StartAddress:X8}"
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
    }

    private void ResetProjectStepStatuses()
    {
        _runningProjectStep = null;
        CurrentExecutingStepId = null;
        foreach (var step in ProjectFlowSteps)
        {
            step.SetStatus(DiagnosticStatusKind.Neutral);
        }
    }

    private void ReportProjectFlashProgress(FlashProgress item)
    {
        Progress = Math.Clamp(item.Percent, 0, 100);
        if (item.StepIndex is { } index && index >= 0 && index < ProjectFlowSteps.Count)
        {
            var step = ProjectFlowSteps[index];
            step.SetStatus(item.IsStepComplete ? DiagnosticStatusKind.Success : DiagnosticStatusKind.Running);
            _runningProjectStep = item.IsStepComplete ? null : step;
        }

        CurrentExecutingStepId = item.IsStepComplete ? null : item.StepId;
        SetProjectFlashTaskMessage(item.Message, DiagnosticStatusKind.Running);
    }

    private void SetProjectFlashTaskMessage(string message, DiagnosticStatusKind kind)
    {
        _projectFlashTaskMessage = message;
        DownloadStatusKind = kind;
        OnPropertyChanged(nameof(ProjectFlashDetailText));
        SetStatus(message, kind);
    }

    private void CompleteProjectFlashTask(string message, DiagnosticStatusKind kind)
    {
        if (_runningProjectStep is { } step)
        {
            step.SetStatus(kind, message);
            message = $"第 {step.Sequence} 步 {step.Description} · {message}";
            _runningProjectStep = null;
        }
        CurrentExecutingStepId = null;
        SetProjectFlashTaskMessage(message, kind);
    }
}
