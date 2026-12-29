using System.Text.Json.Serialization;

namespace DiagnosticFlashTool.Core.Configuration;

/// <summary>配置当前项目使用的供应商 Seed&amp;Key DLL。</summary>
public sealed record ProjectSeedKeyDllConfig
{
    /// <summary>DLL 文件路径。相对路径以包含该项目的 projects.json 所在目录为基准。</summary>
    [JsonPropertyName("DllPath")]
    public string DllPath { get; init; } = string.Empty;

    [JsonPropertyName("AlgorithmName")]
    public string AlgorithmName { get; init; } = "ECU_DLL";

    [JsonPropertyName("EntryPoint")]
    public string EntryPoint { get; init; } = "GenerateKeyEx";

    [JsonPropertyName("CallingConvention")]
    public string CallingConvention { get; init; } = "cdecl";

    [JsonPropertyName("SecurityLevel")]
    public string? SecurityLevel { get; init; }

    [JsonPropertyName("Variant")]
    public string Variant { get; init; } = string.Empty;

    [JsonPropertyName("Options")]
    public string Options { get; init; } = string.Empty;

    [JsonPropertyName("Remark")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Remark { get; init; }

    [JsonPropertyName("TimeoutMs")]
    public int TimeoutMs { get; init; } = 10_000;
}
