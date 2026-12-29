using DiagnosticFlashTool.Core.Configuration;
using DiagnosticFlashTool.Core.Diagnostics;
using DiagnosticFlashTool.Core.Firmware;

namespace DiagnosticFlashTool.Core.Flashing;

/// <summary>表示一次执行 BOOT 刷写流程的请求。</summary>
/// <remarks>
/// 调用方提供已加载的流程与固件镜像。可覆盖默认 UDS 时序，并接收实时日志和通信记录。
/// </remarks>
public sealed record FlashExecutionRequest(
    BootConfig BootConfig,
    FirmwareSet FirmwareSet,
    UdsTimingOptions? Timing = null)
{
    /// <summary>可选的实时日志接收器；执行结果仍保留完整日志，取消时也会报告已产生的日志。</summary>
    public IProgress<string>? LogProgress { get; init; }

    /// <summary>按发生顺序接收 UDS 载荷（含 Pending）和请求超时。超时记录仅标明服务号，回调应快速返回。</summary>
    public IProgress<FlashCommunication>? CommunicationProgress { get; init; }
}
