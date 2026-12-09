namespace DiagnosticFlashTool.Core.Flashing;

/// <summary>报告一次刷写的总体进度和节点状态。</summary>
/// <remarks>
/// 节点事件可通过 <c>StepIndex</c> 关联 <c>flow</c> 中的具体位置。开始或结束等总体进度事件的步骤编号为空。
/// </remarks>
public sealed record FlashProgress(int Percent, string Message, int? StepId = null)
{
    /// <summary>节点在本次执行的 flow 数组中的位置，用于区分旧配置中可能重复的 StepId。</summary>
    public int? StepIndex { get; init; }

    /// <summary>整个节点已完成，包括传输退出和固件校验相关处理。</summary>
    public bool IsStepComplete { get; init; }

    /// <summary>正在执行的固件下载阶段。普通 UDS 节点和整个节点完成事件没有下载阶段。</summary>
    public FirmwareDownloadPhase? DownloadPhase { get; init; }
}

/// <summary>当前地址块的常规下载阶段，失败后的清理请求不计入进度。</summary>
public enum FirmwareDownloadPhase
{
    RequestDownload,
    TransferData,
    RequestTransferExit
}

public enum FlashFailureKind
{
    Validation,
    Configuration,
    Timeout,
    Protocol,
    Transport,
    SecurityAccess
}

/// <summary>封装一次刷写的执行结果。</summary>
/// <remarks>
/// 调用方可以结合用户提示与失败类别处理结果。<c>LogMessages</c> 提供本次执行产生的日志。
/// </remarks>
public sealed class FlashResult
{
    public bool Success { get; init; }
    public string UserMessage { get; init; } = string.Empty;
    public FlashFailureKind? FailureKind { get; init; }
    public IReadOnlyList<string> LogMessages { get; init; } = [];
}
