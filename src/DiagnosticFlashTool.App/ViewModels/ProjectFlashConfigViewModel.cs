using System.Globalization;
using System.IO;
using System.Text.Json;
using DiagnosticFlashTool.Core.Configuration;
using DiagnosticFlashTool.Core.Util;

namespace DiagnosticFlashTool.App.ViewModels;

/// <summary>刷写项目的持久化默认值。临时固件选择由刷写会话独立管理。</summary>
public sealed class ProjectFlashConfigViewModel : ObservableObject, IWorkspaceEditor
{
    private sealed record Fields(string Protocol, string Baud, string Physical, string Functional, string Response,
        string P2, string P2Star, string S3, string Dll, string DriverSignature, string ApplicationSignature);

    private readonly Func<string, string, UnsavedChangesChoice> _confirmLeave;
    private ProjectConfigEntry? _project;
    private Fields? _baseline;
    private bool _loading;
    private string? _message;
    private DiagnosticStatusKind _messageKind;

    internal ProjectFlashConfigViewModel(WorkspaceViewModel workspace, RelayCommand returnToFlash,
        Func<string, string, UnsavedChangesChoice> confirmLeave)
    {
        Workspace = workspace;
        _confirmLeave = confirmLeave;
        ReturnToFirmwareFlashCommand = returnToFlash;
        SeedKeyDll = new(this, "Seed & Key DLL", Edited, dll: true);
        DriverSignature = new(this, "驱动签名", Edited);
        ApplicationSignature = new(this, "应用签名", Edited);
        SecurityFiles = [SeedKeyDll, DriverSignature, ApplicationSignature];
        SaveCommand = Workspace.CreateCommand(() => TrySave(), () => CanEdit && HasChanges);
        CancelCommand = Workspace.CreateCommand(Activate, () => CanEdit && HasChanges);
        Workspace.CommandsChanged += RefreshState;
        Workspace.ProjectSelectionCommitted += Activate;
    }

    public WorkspaceViewModel Workspace { get; }
    public RelayCommand ReturnToFirmwareFlashCommand { get; }
    public RelayCommand SaveCommand { get; }
    public RelayCommand CancelCommand { get; }
    public ProjectFlashConfigFile SeedKeyDll { get; }
    public ProjectFlashConfigFile DriverSignature { get; }
    public ProjectFlashConfigFile ApplicationSignature { get; }
    private IReadOnlyList<ProjectFlashConfigFile> SecurityFiles { get; }
    public bool CanEdit => Workspace.CanManageProjects && _project is not null && !Workspace.IsProjectFlowDraft;
    public bool CanEditBus => CanEdit && !Workspace.IsConnected;
    public bool HasChanges => !_loading && _baseline is not null && _baseline != Capture();
    public IReadOnlyList<string> AvailableBaudRates { get; private set; } = [];
    public string DllHint => $"首个外部算法 {_project?.SeedKeyDll?.AlgorithmName ?? "ECU_DLL"}，在流程配置中按名称引用。";
    public string StatusText => _project is null ? "请先选择项目"
        : !Workspace.CanConfigureProjects ? "独立版配置只读"
        : !Workspace.IsSystemAdministrator ? "普通用户只读，管理员可编辑"
        : Workspace.IsProjectFlowDraft ? "请先在流程配置中保存项目"
        : !Workspace.CanChangeWorkspace ? "设备操作或刷写中，配置只读"
        : _message ?? (HasChanges ? "有未保存的更改" : Workspace.IsConnected ? "断开连接后可修改协议和波特率" : "配置与项目一致");
    public DiagnosticStatusKind StatusKind => !CanEdit ? DiagnosticStatusKind.Neutral
        : _message is not null ? _messageKind : HasChanges ? DiagnosticStatusKind.Warning : DiagnosticStatusKind.Neutral;

    public string CanProtocol { get; set => SetField(ref field, value); } = "CAN";
    public string BaudRate { get; set => SetField(ref field, value); } = "500K";
    public string PhysicalRequestHex { get; set => SetField(ref field, value); } = string.Empty;
    public string FunctionalRequestHex { get; set => SetField(ref field, value); } = string.Empty;
    public string ResponseAddressHex { get; set => SetField(ref field, value); } = string.Empty;
    public string P2ClientMs { get; set => SetField(ref field, value); } = string.Empty;
    public string P2StarClientMs { get; set => SetField(ref field, value); } = string.Empty;
    public string S3ClientMs { get; set => SetField(ref field, value); } = string.Empty;

    public string FrameFormatText => !TryId(PhysicalRequestHex, out var physical)
        || !TryId(FunctionalRequestHex, out var functional) || !TryId(ResponseAddressHex, out var response)
        ? "请填写有效 CAN ID"
        : (physical | functional | response) > WorkspaceViewModel.MaxStandardCanId
            ? "扩展帧（29 位）" : "标准帧（11 位）";

    private void SetField(ref string storage, string? value,
        [System.Runtime.CompilerServices.CallerMemberName] string? name = null)
    {
        if (SetProperty(ref storage, value ?? string.Empty, name))
        {
            Edited();
        }
    }

    private Fields Capture() => new(CanProtocol, BaudRate, PhysicalRequestHex, FunctionalRequestHex, ResponseAddressHex,
        P2ClientMs, P2StarClientMs, S3ClientMs, SeedKeyDll.FilePath,
        DriverSignature.FilePath, ApplicationSignature.FilePath);

    internal void Activate()
    {
        _loading = true;
        _message = null;
        _project = Workspace.SelectedProject;
        var project = _project ?? new ProjectConfigEntry();
        var timing = project.CreateFlashTiming();
        AvailableBaudRates = Workspace.BaudRates.Contains(project.BaudRate)
            ? Workspace.BaudRates : [.. Workspace.BaudRates, project.BaudRate];
        OnPropertyChanged(nameof(AvailableBaudRates));
        CanProtocol = project.CanProtocol;
        BaudRate = project.BaudRate;
        PhysicalRequestHex = DisplayId(project.PhysicalRequestId);
        FunctionalRequestHex = DisplayId(project.FunctionalRequestId);
        ResponseAddressHex = DisplayId(project.ResponseAddressId);
        P2ClientMs = timing.P2ClientMs.ToString(CultureInfo.InvariantCulture);
        P2StarClientMs = timing.P2StarClientMs.ToString(CultureInfo.InvariantCulture);
        S3ClientMs = timing.TesterPresentIntervalMs.ToString(CultureInfo.InvariantCulture);
        SeedKeyDll.FilePath = project.SeedKeyDll?.DllPath ?? string.Empty;
        DriverSignature.FilePath = project.DriverSignaturePath ?? string.Empty;
        ApplicationSignature.FilePath = project.ApplicationSignaturePath ?? string.Empty;
        _baseline = _project is null ? null : Capture();
        _loading = false;
        OnPropertyChanged(nameof(DllHint));
        OnPropertyChanged(nameof(FrameFormatText));
        RefreshState();
    }

    private void Edited()
    {
        if (_loading)
        {
            return;
        }
        _message = null;
        OnPropertyChanged(nameof(FrameFormatText));
        RefreshState();
    }

    private void RefreshState()
    {
        OnPropertyChanged(nameof(CanEdit));
        OnPropertyChanged(nameof(CanEditBus));
        OnPropertyChanged(nameof(HasChanges));
        OnPropertyChanged(nameof(StatusText));
        OnPropertyChanged(nameof(StatusKind));
        SaveCommand.RaiseCanExecuteChanged();
        CancelCommand.RaiseCanExecuteChanged();
        foreach (var file in SecurityFiles)
        {
            file.BrowseCommand.RaiseCanExecuteChanged();
            file.RemoveCommand.RaiseCanExecuteChanged();
        }
    }

    bool IWorkspaceEditor.HasPendingChanges => HasChanges;

    bool IWorkspaceEditor.TryPrepareToLeave(string action, out Action? discardChanges)
    {
        var choice = _confirmLeave($"{_project?.ProjectName} 的刷写配置", action);
        discardChanges = choice == UnsavedChangesChoice.Discard ? Activate : null;
        return choice == UnsavedChangesChoice.Discard || choice == UnsavedChangesChoice.Save && TrySave();
    }

    private bool TrySave()
    {
        var index = _project is null ? -1 : Workspace.Projects.IndexOf(_project);
        if (!CanEdit || _project is null || !ReferenceEquals(_project, Workspace.SelectedProject) || index < 0)
        {
            return false;
        }
        if (!CanEditBus && (_project.CanProtocol != CanProtocol || _project.BaudRate != BaudRate))
        {
            return Error("请先断开设备再修改协议或波特率。");
        }
        if (!Workspace.CanProtocols.Contains(CanProtocol) || !ValidBaudRate(BaudRate))
        {
            return Error("请选择有效的 CAN 协议和波特率。");
        }
        if (!TryId(PhysicalRequestHex, out var physical) || !TryId(FunctionalRequestHex, out var functional)
            || !TryId(ResponseAddressHex, out var response))
        {
            return Error("三个 CAN ID 均须为 0 到 1FFFFFFF 的十六进制数。");
        }
        if (!int.TryParse(P2ClientMs, out var p2) || p2 <= 0 || !int.TryParse(P2StarClientMs, out var p2Star) || p2Star <= 0)
        {
            return Error("P2 和 P2* 必须为正整数，单位为毫秒。");
        }
        if (!int.TryParse(S3ClientMs, out var s3) || s3 < 0 || s3 >= _project.CreateFlashTiming().S3ServerTimeoutMs)
        {
            return Error($"S3 Client 须为 0 至 {_project.CreateFlashTiming().S3ServerTimeoutMs - 1} 毫秒，0 表示关闭保活。");
        }

        var edited = _project.CreateEditableCopy();
        edited.CanProtocol = CanProtocol;
        edited.BaudRate = BaudRate;
        var baseline = _baseline!;
        if (PhysicalRequestHex != baseline.Physical) edited.PhysicalRequestId = $"0x{physical:X}";
        if (FunctionalRequestHex != baseline.Functional) edited.FunctionalRequestId = $"0x{functional:X}";
        if (ResponseAddressHex != baseline.Response) edited.ResponseAddressId = $"0x{response:X}";
        if (P2ClientMs != baseline.P2) edited.P2ClientMs = p2;
        if (P2StarClientMs != baseline.P2Star) edited.P2StarClientMs = p2Star;
        if (S3ClientMs != baseline.S3) edited.TesterPresentIntervalMs = s3;
        if (DriverSignature.FilePath != baseline.DriverSignature)
            edited.DriverSignaturePath = DriverSignature.HasFile ? DriverSignature.FilePath : null;
        if (ApplicationSignature.FilePath != baseline.ApplicationSignature)
            edited.ApplicationSignaturePath = ApplicationSignature.HasFile ? ApplicationSignature.FilePath : null;

        if (DriverSignature.HasFile && DriverSignature.FilePath != baseline.DriverSignature && !File.Exists(DriverSignature.FilePath)
            || ApplicationSignature.HasFile && ApplicationSignature.FilePath != baseline.ApplicationSignature && !File.Exists(ApplicationSignature.FilePath))
        {
            return Error("找不到签名文件，请重新选择或移除。");
        }

        try
        {
            edited.CreateFlashTiming().Validate();
            if (SeedKeyDll.FilePath != baseline.Dll)
            {
                var dll = (_project.SeedKeyDll ?? new ProjectSeedKeyDllConfig()) with { DllPath = SeedKeyDll.FilePath };
                var entry = new ProjectAlgorithm(dll.AlgorithmName, false, dll);
                if (_project.SeedKeyDll is null && ProjectAlgorithm.List(_project).Any(entry.SameKey))
                {
                    return Error("ECU_DLL 已存在，请在算法管理中更换文件。");
                }
                entry.CreateDll(Workspace.ProjectConfigPath, out _);
                edited.SeedKeyDll = dll;
            }
            Workspace.ProjectRepository.SaveFlashConfiguration(_project, edited);
        }
        catch (Exception ex) when (ProjectAlgorithm.IsConfigError(ex) || ex is InvalidDataException or JsonException or InvalidOperationException)
        {
            return Error($"保存失败，{ProjectAlgorithm.Describe(ex)}");
        }

        Workspace.ReplaceProject(index, edited, keepSessionFirmware: true);
        Workspace.SetStatus("刷写配置已保存", DiagnosticStatusKind.Success);
        Workspace.Log.AppendLog($"已保存项目「{edited.ProjectName}」的刷写配置。");
        _message = "刷写配置已保存";
        _messageKind = DiagnosticStatusKind.Success;
        RefreshState();
        return true;
    }

    private bool Error(string message)
    {
        _message = message;
        _messageKind = DiagnosticStatusKind.Error;
        RefreshState();
        return false;
    }

    private static bool ValidBaudRate(string value)
    {
        try
        {
            return !string.IsNullOrWhiteSpace(value) && HexUtil.ParseBaudRate(value) > 0;
        }
        catch (Exception ex) when (ex is FormatException or OverflowException)
        {
            return false;
        }
    }

    private static string DisplayId(string? raw)
    {
        if (string.IsNullOrWhiteSpace(raw)) return string.Empty;
        try
        {
            // 已有 JSON 中无 0x 前缀的地址按十进制读取，输入框统一显示十六进制。
            return HexUtil.ParseUInt32(raw).ToString("X", CultureInfo.InvariantCulture);
        }
        catch (Exception ex) when (ex is FormatException or OverflowException)
        {
            return raw;
        }
    }

    private static bool TryId(string value, out uint id)
    {
        var text = value.Trim();
        if (text.StartsWith("0x", StringComparison.OrdinalIgnoreCase)) text = text[2..];
        return uint.TryParse(text, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out id)
            && id <= WorkspaceViewModel.MaxExtendedCanId;
    }
}
