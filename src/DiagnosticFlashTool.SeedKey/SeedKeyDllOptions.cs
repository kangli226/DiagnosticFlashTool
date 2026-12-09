namespace DiagnosticFlashTool.SeedKey;

/// <summary>Runtime settings for an ISO 22900/Vector-style Seed&amp;Key DLL.</summary>
/// <remarks>
/// The worker loads the vendor DLL in a process with the same architecture.
/// </remarks>
public sealed class SeedKeyDllOptions
{
    public string AlgorithmName { get; init; } = "ECU_DLL";
    public string DllPath { get; init; } = string.Empty;

    /// <summary>Worker executable path, absolute or relative to the application's base directory.</summary>
    /// <remarks>Leave this property null to select the worker by DLL architecture.</remarks>
    public string? WorkerPath { get; init; }

    public string EntryPoint { get; init; } = "GenerateKeyEx";
    public string CallingConvention { get; init; } = "cdecl";
    public uint SecurityLevel { get; init; } = 1;
    public string Variant { get; init; } = string.Empty;
    public string Options { get; init; } = string.Empty;
    public int TimeoutMs { get; init; } = 10_000;

    public SeedKeyDllOptions Validate()
    {
        if (string.IsNullOrWhiteSpace(DllPath))
        {
            throw new ArgumentException("Seed-key DLL path is required.", nameof(DllPath));
        }

        if (!File.Exists(DllPath))
        {
            throw new FileNotFoundException("Seed-key DLL was not found.", DllPath);
        }

        if (WorkerPath is not null && string.IsNullOrWhiteSpace(WorkerPath))
        {
            throw new ArgumentException("Seed-key worker path is required.", nameof(WorkerPath));
        }

        if (TimeoutMs <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(TimeoutMs), "Seed-key worker timeout must be greater than zero.");
        }

        if (!string.Equals(CallingConvention, "cdecl", StringComparison.OrdinalIgnoreCase)
            && !string.Equals(CallingConvention, "stdcall", StringComparison.OrdinalIgnoreCase))
        {
            throw new ArgumentException("Calling convention must be cdecl or stdcall.", nameof(CallingConvention));
        }

        return this;
    }

    public static uint ParseSecurityLevel(string? value, uint fallback = 1)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return fallback;
        }

        var text = value.Trim();
        if (text.StartsWith("0x", StringComparison.OrdinalIgnoreCase))
        {
            text = text[2..];
            return uint.Parse(text, System.Globalization.NumberStyles.HexNumber, System.Globalization.CultureInfo.InvariantCulture);
        }

        return uint.Parse(text, System.Globalization.NumberStyles.Integer, System.Globalization.CultureInfo.InvariantCulture);
    }
}
