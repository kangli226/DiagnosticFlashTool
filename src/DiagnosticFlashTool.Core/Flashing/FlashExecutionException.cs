namespace DiagnosticFlashTool.Core.Flashing;

/// <summary>表示可以转换为刷写失败结果的故障。</summary>
/// <remarks>
/// 通过 <c>FailureKind</c> 将失败类别交给流程执行器。包装底层错误时可同时保留原始异常。
/// </remarks>
internal sealed class FlashExecutionException(
    FlashFailureKind failureKind,
    string message,
    Exception? innerException = null) : Exception(message, innerException)
{
    public FlashFailureKind FailureKind { get; } = failureKind;
}
