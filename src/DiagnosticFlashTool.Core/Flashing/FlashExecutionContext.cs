using DiagnosticFlashTool.Core.Diagnostics;

namespace DiagnosticFlashTool.Core.Flashing;

/// <summary>保存单次刷写执行中的可变状态。</summary>
/// <remarks>
/// 运行时固件变量、当前诊断会话时序和日志都在本次执行中维护。日志可通过接收器实时上报。
/// </remarks>
internal sealed class FlashExecutionContext
{
    private readonly Dictionary<string, ulong> _runtimeVariables = new(StringComparer.OrdinalIgnoreCase);
    private readonly HashSet<string> _pendingCrcVerifications = new(StringComparer.OrdinalIgnoreCase);
    private readonly IProgress<string>? _logProgress;

    public FlashExecutionContext(FlashExecutionRequest request)
    {
        _logProgress = request.LogProgress;
        if (request.CommunicationProgress is { } communication)
        {
            // 按请求传入观察器，避免并发的 Tester Present 归入当前流程节点。
            ObservePayload = (isResponse, payload, timedOutServiceId) =>
                communication.Report(new(StepIndex, DateTimeOffset.Now, isResponse, payload)
                {
                    TimedOutServiceId = timedOutServiceId
                });
        }
    }

    public int? StepIndex { get; set; }

    public UdsPayloadObserver? ObservePayload { get; }

    public UdsTimingOptions ConfiguredTiming { get; private set; } = new();

    public UdsTimingOptions EffectiveTiming { get; set; } = new();

    public byte[] LastSeed { get; set; } = [];

    public bool NonDefaultSessionActive { get; set; }

    public List<string> Logs { get; } = [];

    public IReadOnlyDictionary<string, ulong> RuntimeVariables => _runtimeVariables;

    public IReadOnlyCollection<string> PendingCrcVerifications => _pendingCrcVerifications;

    public void ConfigureTiming(UdsTimingOptions timing)
    {
        ConfiguredTiming = timing;
        EffectiveTiming = timing;
    }

    public void ResetEffectiveTiming()
    {
        EffectiveTiming = ConfiguredTiming;
    }

    public void SetFirmwareRuntimeValues(string prefix, uint startAddress, uint length, uint crc)
    {
        _runtimeVariables[$"{prefix}.start"] = startAddress;
        _runtimeVariables[$"{prefix}.length"] = length;
        _runtimeVariables[$"{prefix}.crc"] = crc;
        _pendingCrcVerifications.Add(prefix);
    }

    public void ConfirmCrcVariables(IEnumerable<string> referencedVariables)
    {
        foreach (var variable in referencedVariables)
        {
            if (variable.EndsWith(".crc", StringComparison.OrdinalIgnoreCase))
            {
                _pendingCrcVerifications.Remove(variable[..^4]);
            }
        }
    }

    public void WriteLog(string message)
    {
        var line = $"[{DateTime.Now:HH:mm:ss}] {message}";
        Logs.Add(line);
        _logProgress?.Report(line);
    }
}
