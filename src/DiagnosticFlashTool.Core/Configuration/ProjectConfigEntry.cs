using System.ComponentModel;
using System.Text.Json.Serialization;
using DiagnosticFlashTool.Core.Diagnostics;
using DiagnosticFlashTool.Core.Firmware;
using DiagnosticFlashTool.Core.Flashing;

namespace DiagnosticFlashTool.Core.Configuration;

/// <summary>表示项目配置文件中的一个项目。</summary>
/// <remarks>
/// 项目关联通信参数、BOOT 文件和固件路径。按 BOOT 流程刷新文件状态后会通知界面绑定。
/// </remarks>
public sealed class ProjectConfigEntry : INotifyPropertyChanged
{
    private FirmwareFileStatus _driverFileStatus = new(
        FirmwareFileState.RequirementUnknown, "尚未检查 BOOT 配置和 Driver 文件。");
    private FirmwareFileStatus _applicationFileStatus = new(
        FirmwareFileState.RequirementUnknown, "尚未检查 BOOT 配置和 App 文件。");

    public event PropertyChangedEventHandler? PropertyChanged;

    [JsonPropertyName("ProjectName")]
    public string ProjectName { get; set; } = string.Empty;

    [JsonPropertyName("CanProtocol")]
    public string CanProtocol { get; set; } = "CAN";

    [JsonPropertyName("BaudRate")]
    public string BaudRate { get; set; } = "500K";

    [JsonPropertyName("PhysicalRequestId")]
    public string PhysicalRequestId { get; set; } = "0x18DA5535";

    [JsonPropertyName("FunctionalRequestId")]
    public string FunctionalRequestId { get; set; } = "0x18DA55FF";

    [JsonPropertyName("ResponseAddressId")]
    public string ResponseAddressId { get; set; } = "0x18DA3555";

    [JsonPropertyName("BootConfigFile")]
    public string BootConfigFile { get; set; } = string.Empty;

    [JsonPropertyName("DriveFilePath")]
    public string DriveFilePath { get; set; } = string.Empty;

    [JsonPropertyName("FlashFilePath")]
    public string FlashFilePath { get; set; } = string.Empty;

    /// <summary>UDS 首次响应等待上限，单位为毫秒。省略时沿用执行器默认值。</summary>
    [JsonPropertyName("P2ClientMs")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public int? P2ClientMs { get; set; }

    /// <summary>收到 NRC 0x78 后的响应等待上限，单位为毫秒。省略时沿用执行器默认值。</summary>
    [JsonPropertyName("P2StarClientMs")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public int? P2StarClientMs { get; set; }

    /// <summary>Tester Present 周期，单位为毫秒。省略或为零时不启用周期保活。</summary>
    [JsonPropertyName("TesterPresentIntervalMs")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public int? TesterPresentIntervalMs { get; set; }

    [JsonPropertyName("DriverSignaturePath")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? DriverSignaturePath { get; set; }

    [JsonPropertyName("ApplicationSignaturePath")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? ApplicationSignaturePath { get; set; }

    // 桌面工具原先未启动周期保活，旧项目和只修改文件的项目都保持此行为。
    private static readonly UdsTimingOptions DefaultTiming = new() { TesterPresentIntervalMs = 0 };

    public UdsTimingOptions CreateFlashTiming() => new()
    {
        P2ClientMs = P2ClientMs ?? DefaultTiming.P2ClientMs,
        P2StarClientMs = P2StarClientMs ?? DefaultTiming.P2StarClientMs,
        TesterPresentIntervalMs = TesterPresentIntervalMs ?? DefaultTiming.TesterPresentIntervalMs
    };

    /// <summary>复制项目及最近的文件检查结果，编辑时不共享列表和界面订阅。</summary>
    public ProjectConfigEntry CreateEditableCopy()
    {
        var copy = (ProjectConfigEntry)MemberwiseClone();
        copy.PropertyChanged = null;
        copy.AdditionalSeedKeyDlls = AdditionalSeedKeyDlls?.ToList();
        copy.CrcAlgorithms = CrcAlgorithms?.ToList();
        return copy;
    }

    [JsonPropertyName("SeedKeyDll")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public ProjectSeedKeyDllConfig? SeedKeyDll { get; set; }

    // 旧项目仍用 SeedKeyDll 存放首条配置，避免仅有一条时改变文件结构。
    [JsonPropertyName("AdditionalSeedKeyDlls")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public List<ProjectSeedKeyDllConfig>? AdditionalSeedKeyDlls { get; set; }

    [JsonPropertyName("CrcAlgorithms")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public List<ProjectCrcConfig>? CrcAlgorithms { get; set; }

    public IEnumerable<ProjectSeedKeyDllConfig> GetSeedKeyDlls()
    {
        if (SeedKeyDll is not null)
        {
            yield return SeedKeyDll;
        }
        foreach (var dll in AdditionalSeedKeyDlls ?? [])
        {
            yield return dll;
        }
    }

    [JsonIgnore]
    public bool IsDriverFileConfigured => !string.IsNullOrWhiteSpace(DriveFilePath);

    [JsonIgnore]
    public bool IsDriverFileRequired => _driverFileStatus.IsRequired;

    [JsonIgnore]
    public bool IsDriverFileAvailable => _driverFileStatus.IsAvailable;

    [JsonIgnore]
    public bool IsDriverFileError => _driverFileStatus.IsError;

    [JsonIgnore]
    public bool IsDriverFileMissing => _driverFileStatus.State == FirmwareFileState.Missing;

    [JsonIgnore]
    public string DriverFileStatusIcon => _driverFileStatus.Icon;

    [JsonIgnore]
    public string DriverFileStatusText => _driverFileStatus.Text;

    [JsonIgnore]
    public bool IsApplicationFileConfigured => !string.IsNullOrWhiteSpace(FlashFilePath);

    [JsonIgnore]
    public bool IsApplicationFileRequired => _applicationFileStatus.IsRequired;

    [JsonIgnore]
    public bool IsApplicationFileAvailable => _applicationFileStatus.IsAvailable;

    [JsonIgnore]
    public bool IsApplicationFileError => _applicationFileStatus.IsError;

    [JsonIgnore]
    public bool IsApplicationFileMissing => _applicationFileStatus.State == FirmwareFileState.Missing;

    [JsonIgnore]
    public string ApplicationFileStatusIcon => _applicationFileStatus.Icon;

    [JsonIgnore]
    public string ApplicationFileStatusText => _applicationFileStatus.Text;

    public void RefreshFirmwareFileStatuses(
        BootConfig? bootConfig,
        FirmwareLoader firmwareLoader,
        string? bootConfigError = null)
    {
        if (bootConfig is null)
        {
            var reason = string.IsNullOrWhiteSpace(bootConfigError)
                ? "BOOT 配置无法读取。"
                : bootConfigError.Trim();
            _driverFileStatus = new(
                FirmwareFileState.RequirementUnknown, $"BOOT 配置无效，无法判断 Driver 文件要求：{reason}");
            _applicationFileStatus = new(
                FirmwareFileState.RequirementUnknown, $"BOOT 配置无效，无法判断 App 文件要求：{reason}");
        }
        else
        {
            var driverRequired = RequiresDownloadStep(bootConfig, FlashStepKind.DownloadDriver);
            var applicationRequired = RequiresDownloadStep(bootConfig, FlashStepKind.DownloadApplication);
            _driverFileStatus = CheckFirmwareFile(
                driverRequired,
                DriveFilePath,
                FirmwareImageKind.Driver,
                "Driver",
                firmwareLoader);
            _applicationFileStatus = CheckFirmwareFile(
                applicationRequired,
                FlashFilePath,
                FirmwareImageKind.Application,
                "App",
                firmwareLoader);
        }

        // 先更新两份结果，让界面收到通知时能读到同一次检查的状态。
        PropertyChanged?.Invoke(this, new(nameof(IsDriverFileConfigured)));
        PropertyChanged?.Invoke(this, new(nameof(IsDriverFileRequired)));
        PropertyChanged?.Invoke(this, new(nameof(IsDriverFileAvailable)));
        PropertyChanged?.Invoke(this, new(nameof(IsDriverFileError)));
        PropertyChanged?.Invoke(this, new(nameof(IsDriverFileMissing)));
        PropertyChanged?.Invoke(this, new(nameof(DriverFileStatusIcon)));
        PropertyChanged?.Invoke(this, new(nameof(DriverFileStatusText)));

        PropertyChanged?.Invoke(this, new(nameof(IsApplicationFileConfigured)));
        PropertyChanged?.Invoke(this, new(nameof(IsApplicationFileRequired)));
        PropertyChanged?.Invoke(this, new(nameof(IsApplicationFileAvailable)));
        PropertyChanged?.Invoke(this, new(nameof(IsApplicationFileError)));
        PropertyChanged?.Invoke(this, new(nameof(IsApplicationFileMissing)));
        PropertyChanged?.Invoke(this, new(nameof(ApplicationFileStatusIcon)));
        PropertyChanged?.Invoke(this, new(nameof(ApplicationFileStatusText)));
    }

    public override string ToString() => ProjectName;

    private static bool RequiresDownloadStep(BootConfig bootConfig, FlashStepKind expectedKind)
    {
        return bootConfig.Flow.Any(step =>
            FlashStepTypes.TryParse(step.StepType, out var kind) && kind == expectedKind);
    }

    private static FirmwareFileStatus CheckFirmwareFile(
        bool isRequired,
        string? path,
        FirmwareImageKind kind,
        string label,
        FirmwareLoader firmwareLoader)
    {
        if (!isRequired)
        {
            return new(FirmwareFileState.NotRequired, $"BOOT 配置未包含 {label} 下载步骤。");
        }

        if (string.IsNullOrWhiteSpace(path))
        {
            return new(FirmwareFileState.Missing, $"BOOT 配置需要 {label} 文件，但项目未选择文件。");
        }

        if (!File.Exists(path))
        {
            return new(FirmwareFileState.Missing, $"{label} 文件不存在：{path}");
        }

        try
        {
            var image = firmwareLoader.Load(path, kind);
            return image.Length > 0
                ? new(FirmwareFileState.Available, $"{label} 文件可用：{path}")
                : new(FirmwareFileState.Invalid, $"{label} 文件无有效数据：{path}");
        }
        catch (Exception ex)
        {
            return new(FirmwareFileState.Invalid, $"{label} 文件无效：{path}（{ex.Message}）");
        }
    }

    private enum FirmwareFileState
    {
        RequirementUnknown,
        NotRequired,
        Available,
        Missing,
        Invalid
    }

    private readonly record struct FirmwareFileStatus(FirmwareFileState State, string Text)
    {
        public bool IsRequired => State is FirmwareFileState.Available or FirmwareFileState.Missing or FirmwareFileState.Invalid;
        public bool IsAvailable => State == FirmwareFileState.Available;
        public bool IsError => State is FirmwareFileState.RequirementUnknown or FirmwareFileState.Missing or FirmwareFileState.Invalid;

        public string Icon => State switch
        {
            FirmwareFileState.NotRequired => "-",
            FirmwareFileState.Available => "✓",
            _ => "×"
        };
    }
}
