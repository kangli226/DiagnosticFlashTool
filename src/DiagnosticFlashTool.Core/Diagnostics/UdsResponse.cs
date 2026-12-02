namespace DiagnosticFlashTool.Core.Diagnostics;

/// <summary>封装一次 UDS 请求及其响应。</summary>
/// <remarks>
/// 负响应可通过 NRC 定位原因。校验正响应时还会对照原请求的服务号。
/// </remarks>
public sealed class UdsResponse
{
    private UdsResponse(byte[] request, byte[] payload)
    {
        Request = request;
        Payload = payload;
    }

    public byte[] Request { get; }
    public byte[] Payload { get; }
    public bool IsNegative => Payload.Length >= 3 && Payload[0] == 0x7F;
    public byte? NegativeResponseCode => IsNegative ? Payload[2] : null;
    public byte? PositiveServiceId => !IsNegative && Payload.Length > 0 ? Payload[0] : null;

    public static UdsResponse FromPayload(byte[] request, byte[] payload) => new(request, payload);

    public void EnsurePositive()
    {
        if (Payload.Length == 0)
        {
            throw new InvalidOperationException("UDS 响应数据为空。");
        }

        if (IsNegative)
        {
            throw new InvalidOperationException($"UDS 否定响应：SID=0x{Payload[1]:X2}，NRC=0x{Payload[2]:X2}。");
        }

        if (Request.Length > 0 && Payload[0] != unchecked((byte)(Request[0] + 0x40)))
        {
            throw new InvalidOperationException($"UDS 响应 SID 0x{Payload[0]:X2} 与请求 0x{Request[0]:X2} 不匹配。");
        }
    }

    public override string ToString()
    {
        return string.Join(" ", Payload.Select(x => x.ToString("X2")));
    }
}
