using System.Text.Json;
using System.Text.Json.Serialization;

namespace DiagnosticFlashTool.SeedKey;

/// <summary>Represents a single-line JSON request to SeedKeyWorker.</summary>
/// <remarks>
/// The seed is encoded as hexadecimal text so the binary input is independent of process architecture and stream encoding.
/// </remarks>
public sealed class SeedKeyWorkerRequest
{
    [JsonPropertyName("dllPath")]
    public string DllPath { get; init; } = string.Empty;

    [JsonPropertyName("entryPoint")]
    public string EntryPoint { get; init; } = "GenerateKeyEx";

    [JsonPropertyName("callingConvention")]
    public string CallingConvention { get; init; } = "cdecl";

    [JsonPropertyName("seedHex")]
    public string SeedHex { get; init; } = string.Empty;

    [JsonPropertyName("securityLevel")]
    public uint SecurityLevel { get; init; }

    [JsonPropertyName("variant")]
    public string Variant { get; init; } = string.Empty;

    [JsonPropertyName("options")]
    public string Options { get; init; } = string.Empty;

    [JsonPropertyName("timeoutMs")]
    public int TimeoutMs { get; init; } = 10_000;
}

/// <summary>表示 Seed&amp;Key Worker 的单次执行结果。</summary>
/// <remarks>
/// 成功时通过 <c>KeyHex</c> 返回十六进制密钥。失败时通过 <c>Error</c> 返回错误信息。
/// </remarks>
public sealed class SeedKeyWorkerResponse
{
    [JsonPropertyName("success")]
    public bool Success { get; init; }

    [JsonPropertyName("keyHex")]
    public string? KeyHex { get; init; }

    [JsonPropertyName("error")]
    public string? Error { get; init; }
}

internal static class SeedKeyWorkerProtocol
{
    internal static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true,
        WriteIndented = false
    };

    internal static string FormatHex(byte[] bytes) => BitConverter.ToString(bytes).Replace('-', ' ');

    internal static byte[] ParseHex(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return [];
        }

        // Older workers and clients use spaced hexadecimal bytes.
        var text = value.Trim().Replace("0x", "", StringComparison.OrdinalIgnoreCase)
            .Replace(',', ' ').Replace('-', ' ');
        var parts = text.Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        if (parts.Length > 1)
        {
            return parts.Select(part => Convert.ToByte(part, 16)).ToArray();
        }

        return Convert.FromHexString(text.Length % 2 == 0 ? text : "0" + text);
    }
}
