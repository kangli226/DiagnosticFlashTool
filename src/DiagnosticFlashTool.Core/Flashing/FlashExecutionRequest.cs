using DiagnosticFlashTool.Core.Configuration;
using DiagnosticFlashTool.Core.Diagnostics;
using DiagnosticFlashTool.Core.Firmware;

namespace DiagnosticFlashTool.Core.Flashing;

/// <summary>表示一次执行 BOOT 刷写流程的请求。</summary>
/// <remarks>
/// 调用方提供已加载的流程与固件镜像。可覆盖默认 UDS 时序，并设置实时日志接收器。
/// </remarks>
public sealed record FlashExecutionRequest(
    BootConfig BootConfig,
    FirmwareSet FirmwareSet,
    UdsTimingOptions? Timing = null)
{
    /// <summary>可选的实时日志接收器；执行结果仍保留完整日志，取消时也会报告已产生的日志。</summary>
    public IProgress<string>? LogProgress { get; init; }
}
