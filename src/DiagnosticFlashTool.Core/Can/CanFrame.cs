namespace DiagnosticFlashTool.Core.Can;

/// <summary>统一表示经典 CAN 和 CAN FD 报文。</summary>
/// <remarks>
/// <c>Dlc</c> 取负载的实际字节数。帧格式、通道、时间戳和 CAN FD 标志随报文传递。
/// </remarks>
public sealed record CanFrame(
    uint Id,
    byte[] Data,
    uint Channel = 0,
    bool IsExtended = true,
    bool IsRemote = false,
    DateTimeOffset? Timestamp = null,
    bool IsCanFd = false,
    bool BitRateSwitch = false,
    bool ErrorStateIndicator = false)
{
    public int Dlc => Data.Length;

    public override string ToString()
    {
        var bytes = string.Join(" ", Data.Select(b => b.ToString("X2")));
        return $"CH{Channel} 0x{Id:X8} [{Dlc}] {bytes}";
    }
}
