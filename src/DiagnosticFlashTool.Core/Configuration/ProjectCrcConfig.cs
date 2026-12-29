using System.Text.Json.Serialization;

namespace DiagnosticFlashTool.Core.Configuration;

/// <summary>项目下载校验配置。多项式使用正向表示，省略最高项，各数值字符串为十六进制。</summary>
public sealed record ProjectCrcConfig
{
    [JsonPropertyName("AlgorithmName")]
    public string AlgorithmName { get; init; } = string.Empty;

    [JsonPropertyName("WidthBits")]
    public int WidthBits { get; init; } = 16;

    [JsonPropertyName("Polynomial")]
    public string Polynomial { get; init; } = "1021";

    [JsonPropertyName("InitialValue")]
    public string InitialValue { get; init; } = "FFFF";

    [JsonPropertyName("XorOut")]
    public string XorOut { get; init; } = "0000";

    [JsonPropertyName("ReflectInput")]
    public bool ReflectInput { get; init; }

    [JsonPropertyName("ReflectOutput")]
    public bool ReflectOutput { get; init; }

    [JsonPropertyName("Remark")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Remark { get; init; }
}
