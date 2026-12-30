using System.IO;
using DiagnosticFlashTool.Core.Configuration;
using DiagnosticFlashTool.App.Utilities;

namespace DiagnosticFlashTool.App.ViewModels;

/// <summary>维护项目配置表单的编辑草稿。</summary>
/// <remarks>
/// <c>Load</c> 将已有配置复制到表单。<c>CreateProject</c> 校验输入，失败时返回空值和可显示的原因。
/// </remarks>
public sealed class ProjectEditorViewModel : ObservableObject
{
    private sealed record EditableFields(string ProjectName, string CanProtocol, string BaudRate, string PhysicalRequestId,
        string FunctionalRequestId, string ResponseAddressId, string BootConfigFile, string DriverFilePath, string ApplicationFilePath);

    private string _projectName = string.Empty;
    private string _canProtocol = "CAN";
    private string _baudRate = "500K";
    private string _physicalRequestId = "0x18DA5535";
    private string _functionalRequestId = "0x18DA55FF";
    private string _responseAddressId = "0x18DA3555";
    private string _bootConfigFile = string.Empty;
    private string _driverFilePath = string.Empty;
    private string _applicationFilePath = string.Empty;
    private bool _isDriverFileRequired;
    private bool _isApplicationFileRequired;
    private EditableFields? _baseline;

    internal bool HasChanges => _baseline is not null && _baseline != CaptureFields();

    public string ProjectName
    {
        get => _projectName;
        set => SetProperty(ref _projectName, value);
    }

    public string CanProtocol
    {
        get => _canProtocol;
        set => SetProperty(ref _canProtocol, value);
    }

    public string BaudRate
    {
        get => _baudRate;
        set => SetProperty(ref _baudRate, value);
    }

    public string PhysicalRequestId
    {
        get => _physicalRequestId;
        set => SetProperty(ref _physicalRequestId, value);
    }

    public string FunctionalRequestId
    {
        get => _functionalRequestId;
        set => SetProperty(ref _functionalRequestId, value);
    }

    public string ResponseAddressId
    {
        get => _responseAddressId;
        set => SetProperty(ref _responseAddressId, value);
    }

    public string BootConfigFile
    {
        get => _bootConfigFile;
        set => SetProperty(ref _bootConfigFile, value);
    }

    public string DriverFilePath
    {
        get => _driverFilePath;
        set
        {
            if (SetProperty(ref _driverFilePath, value))
            {
                OnPropertyChanged(nameof(DriverFileDisplay));
            }
        }
    }

    public string ApplicationFilePath
    {
        get => _applicationFilePath;
        set
        {
            if (SetProperty(ref _applicationFilePath, value))
            {
                OnPropertyChanged(nameof(ApplicationFileDisplay));
            }
        }
    }

    public string DriverFileDisplay
    {
        get => FilePathDisplayFormatter.GetFileName(DriverFilePath);
        set => DriverFilePath = UpdateFileName(DriverFilePath, value);
    }

    public string ApplicationFileDisplay
    {
        get => FilePathDisplayFormatter.GetFileName(ApplicationFilePath);
        set => ApplicationFilePath = UpdateFileName(ApplicationFilePath, value);
    }

    public bool IsDriverFileRequired
    {
        get => _isDriverFileRequired;
        private set => SetProperty(ref _isDriverFileRequired, value);
    }

    public bool IsApplicationFileRequired
    {
        get => _isApplicationFileRequired;
        private set => SetProperty(ref _isApplicationFileRequired, value);
    }

    public bool ShowFirmwareFields => IsDriverFileRequired || IsApplicationFileRequired;

    public void SetFirmwareRequirements(bool requiresDriverFile, bool requiresApplicationFile)
    {
        IsDriverFileRequired = requiresDriverFile;
        IsApplicationFileRequired = requiresApplicationFile;
        OnPropertyChanged(nameof(ShowFirmwareFields));
    }

    public void Load(ProjectConfigEntry project)
    {
        ProjectName = project.ProjectName;
        CanProtocol = project.CanProtocol;
        BaudRate = project.BaudRate;
        PhysicalRequestId = project.PhysicalRequestId;
        FunctionalRequestId = project.FunctionalRequestId;
        ResponseAddressId = project.ResponseAddressId;
        BootConfigFile = project.BootConfigFile;
        DriverFilePath = project.DriveFilePath;
        ApplicationFilePath = project.FlashFilePath;
        _baseline = CaptureFields();
    }

    private EditableFields CaptureFields() => new(ProjectName, CanProtocol, BaudRate, PhysicalRequestId,
        FunctionalRequestId, ResponseAddressId, BootConfigFile, DriverFilePath, ApplicationFilePath);

    public ProjectConfigEntry? CreateProject(out string validationMessage)
    {
        if (string.IsNullOrWhiteSpace(ProjectName))
        {
            validationMessage = "项目名称不能为空。";
            return null;
        }

        if (!string.Equals(CanProtocol, "CAN", StringComparison.OrdinalIgnoreCase)
            && !string.Equals(CanProtocol, "CANFD", StringComparison.OrdinalIgnoreCase))
        {
            validationMessage = "CAN 协议只能选择 CAN 或 CANFD。";
            return null;
        }

        if (string.IsNullOrWhiteSpace(PhysicalRequestId)
            || string.IsNullOrWhiteSpace(FunctionalRequestId)
            || string.IsNullOrWhiteSpace(ResponseAddressId))
        {
            validationMessage = "请完整填写物理请求、功能请求和响应地址。";
            return null;
        }

        if (string.IsNullOrWhiteSpace(BootConfigFile))
        {
            validationMessage = "请选择 BOOT 配置。";
            return null;
        }

        validationMessage = string.Empty;
        return new ProjectConfigEntry
        {
            ProjectName = ProjectName.Trim(),
            CanProtocol = string.Equals(CanProtocol, "CANFD", StringComparison.OrdinalIgnoreCase) ? "CANFD" : "CAN",
            BaudRate = BaudRate,
            PhysicalRequestId = PhysicalRequestId.Trim(),
            FunctionalRequestId = FunctionalRequestId.Trim(),
            ResponseAddressId = ResponseAddressId.Trim(),
            BootConfigFile = BootConfigFile,
            DriveFilePath = IsDriverFileRequired ? DriverFilePath.Trim() : string.Empty,
            FlashFilePath = IsApplicationFileRequired ? ApplicationFilePath.Trim() : string.Empty
        };
    }

    private static string UpdateFileName(string currentPath, string? displayValue)
    {
        var value = displayValue?.Trim() ?? string.Empty;
        if (string.IsNullOrWhiteSpace(value))
        {
            return string.Empty;
        }

        try
        {
            if (Path.IsPathRooted(value)
                || value.Contains(Path.DirectorySeparatorChar)
                || value.Contains(Path.AltDirectorySeparatorChar))
            {
                return value;
            }

            var directory = Path.GetDirectoryName(currentPath);
            return string.IsNullOrWhiteSpace(directory)
                ? value
                : Path.Combine(directory, value);
        }
        catch
        {
            return value;
        }
    }
}
