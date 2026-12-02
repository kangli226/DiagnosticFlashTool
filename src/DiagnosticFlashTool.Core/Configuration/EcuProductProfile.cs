using System.Text.Json.Serialization;

namespace DiagnosticFlashTool.Core.Configuration;

/// <summary>描述随安装包发布的专用 ECU 配置。</summary>
/// <remarks>
/// 传输参数、时序、流程文件和固件槽位的默认值来自安装配置。用户修改保存在 <see cref="UserProductSettings"/> 中。
/// </remarks>
public sealed class EcuProductProfile
{
    [JsonPropertyName("productId")]
    public string ProductId { get; set; } = string.Empty;

    [JsonPropertyName("displayName")]
    public string DisplayName { get; set; } = string.Empty;

    [JsonPropertyName("integrationNote")]
    public string IntegrationNote { get; set; } = string.Empty;

    [JsonPropertyName("transport")]
    public ProductTransportConfig Transport { get; set; } = new();

    [JsonPropertyName("timing")]
    public ProductTimingConfig Timing { get; set; } = new();

    [JsonPropertyName("security")]
    public ProductSecurityConfig Security { get; set; } = new();

    [JsonPropertyName("flowFile")]
    public string FlowFile { get; set; } = string.Empty;

    [JsonPropertyName("firmware")]
    public List<ProductFirmwareSlotConfig> Firmware { get; set; } = [];
}

/// <summary>描述专用 ECU 的 CAN 连接和诊断寻址。</summary>
/// <remarks>
/// 请求与响应标识符在配置中使用文本表示。ISO-TP 流控的最小间隔按毫秒记录。
/// </remarks>
public sealed class ProductTransportConfig
{
    [JsonPropertyName("bus")]
    public string Bus { get; set; } = "CAN";

    [JsonPropertyName("extendedFrame")]
    public bool ExtendedFrame { get; set; }

    [JsonPropertyName("physicalRequestId")]
    public string PhysicalRequestId { get; set; } = "0x18DA5535";

    [JsonPropertyName("functionalRequestId")]
    public string FunctionalRequestId { get; set; } = "0x18DA55FF";

    [JsonPropertyName("responseId")]
    public string ResponseId { get; set; } = "0x18DA3555";

    [JsonPropertyName("baudRate")]
    public uint BaudRate { get; set; } = 500_000;

    [JsonPropertyName("channel")]
    public uint Channel { get; set; }

    [JsonPropertyName("deviceType")]
    public string DeviceType { get; set; } = "Mock";

    [JsonPropertyName("deviceIndex")]
    public uint DeviceIndex { get; set; }

    [JsonPropertyName("flowControlBlockSize")]
    public int FlowControlBlockSize { get; set; } = 0x0A;

    [JsonPropertyName("flowControlStMinMs")]
    public int FlowControlStMinMs { get; set; } = 10;
}

/// <summary>定义专用 ECU 的 UDS 时序默认值。</summary>
/// <remarks>
/// 所有超时和周期以毫秒配置。创建会话时使用产品默认值及用户覆盖值生成运行时设置。
/// </remarks>
public sealed class ProductTimingConfig
{
    [JsonPropertyName("p2ClientMs")]
    public int P2ClientMs { get; set; } = 1000;

    [JsonPropertyName("p2StarClientMs")]
    public int P2StarClientMs { get; set; } = 6000;

    [JsonPropertyName("s3ServerTimeoutMs")]
    public int S3ServerTimeoutMs { get; set; } = 5000;

    [JsonPropertyName("testerPresentIntervalMs")]
    public int TesterPresentIntervalMs { get; set; } = 2000;

    [JsonPropertyName("pendingOverallTimeoutMs")]
    public int PendingOverallTimeoutMs { get; set; } = 120_000;
}

/// <summary>定义专用 ECU 的安全访问提供程序。</summary>
/// <remarks>
/// 使用供应商 DLL 时，入口函数、调用约定和 Worker 路径可由产品配置提供默认值。
/// </remarks>
public sealed class ProductSecurityConfig
{
    [JsonPropertyName("provider")]
    public string Provider { get; set; } = "dll";

    [JsonPropertyName("algorithmName")]
    public string AlgorithmName { get; set; } = "ECU_DLL";

    [JsonPropertyName("entryPoint")]
    public string EntryPoint { get; set; } = "GenerateKeyEx";

    [JsonPropertyName("callingConvention")]
    public string CallingConvention { get; set; } = "cdecl";

    [JsonPropertyName("securityLevel")]
    public string SecurityLevel { get; set; } = "0x01";

    [JsonPropertyName("variant")]
    public string Variant { get; set; } = string.Empty;

    [JsonPropertyName("options")]
    public string Options { get; set; } = string.Empty;

    [JsonPropertyName("workerFile")]
    public string WorkerFile { get; set; } = "DiagnosticFlashTool.SeedKeyWorker.exe";
}

/// <summary>定义专用工具的一项固件输入。</summary>
/// <remarks>
/// 槽位指定镜像类型和是否必选。加载 BIN 文件时可使用槽位配置的备用装载地址。
/// </remarks>
public sealed class ProductFirmwareSlotConfig
{
    [JsonPropertyName("id")]
    public string Id { get; set; } = string.Empty;

    [JsonPropertyName("kind")]
    public string Kind { get; set; } = "Application";

    [JsonPropertyName("displayName")]
    public string DisplayName { get; set; } = string.Empty;

    [JsonPropertyName("required")]
    public bool Required { get; set; } = true;

    [JsonPropertyName("fallbackAddress")]
    public string? FallbackAddress { get; set; }
}

/// <summary>记录专用工具的用户运行设置。</summary>
/// <remarks>
/// 可空字段提供设备、固件、安全访问和时序的用户覆盖值。缺省时由产品配置提供相应默认值。
/// </remarks>
public sealed class UserProductSettings
{
    [JsonPropertyName("deviceType")]
    public string? DeviceType { get; set; }

    [JsonPropertyName("deviceIndex")]
    public uint? DeviceIndex { get; set; }

    [JsonPropertyName("channel")]
    public uint? Channel { get; set; }

    [JsonPropertyName("baudRate")]
    public uint? BaudRate { get; set; }

    [JsonPropertyName("driverFilePath")]
    public string? DriverFilePath { get; set; }

    [JsonPropertyName("applicationFilePaths")]
    public List<string> ApplicationFilePaths { get; set; } = [];

    [JsonPropertyName("securityDllPath")]
    public string? SecurityDllPath { get; set; }

    [JsonPropertyName("algorithmName")]
    public string? AlgorithmName { get; set; }

    [JsonPropertyName("entryPoint")]
    public string? EntryPoint { get; set; }

    [JsonPropertyName("callingConvention")]
    public string? CallingConvention { get; set; }

    [JsonPropertyName("securityLevel")]
    public string? SecurityLevel { get; set; }

    [JsonPropertyName("variant")]
    public string? Variant { get; set; }

    [JsonPropertyName("options")]
    public string? Options { get; set; }

    [JsonPropertyName("p2ClientMs")]
    public int? P2ClientMs { get; set; }

    [JsonPropertyName("p2StarClientMs")]
    public int? P2StarClientMs { get; set; }

    [JsonPropertyName("s3ServerTimeoutMs")]
    public int? S3ServerTimeoutMs { get; set; }

    [JsonPropertyName("testerPresentIntervalMs")]
    public int? TesterPresentIntervalMs { get; set; }

    [JsonPropertyName("pendingOverallTimeoutMs")]
    public int? PendingOverallTimeoutMs { get; set; }
}
