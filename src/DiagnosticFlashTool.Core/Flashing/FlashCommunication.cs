namespace DiagnosticFlashTool.Core.Flashing;

/// <summary>一次刷写中完整发送或接收的 UDS 载荷。未关联节点的记录属于会话收尾。</summary>
public sealed record FlashCommunication(
    int? StepIndex, DateTimeOffset Timestamp, bool IsResponse, ReadOnlyMemory<byte> Payload);
