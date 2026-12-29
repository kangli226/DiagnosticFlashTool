namespace DiagnosticFlashTool.Core.Flashing;

/// <summary>一次刷写中的 UDS 收发载荷或超时记录。未关联节点的记录属于会话收尾。</summary>
public sealed record FlashCommunication(
    int? StepIndex, DateTimeOffset Timestamp, bool IsResponse, ReadOnlyMemory<byte> Payload)
{
    /// <summary>超时请求的服务号。此时 Payload 为空，IsResponse 不表示收发方向。</summary>
    public byte? TimedOutServiceId { get; init; }
}
