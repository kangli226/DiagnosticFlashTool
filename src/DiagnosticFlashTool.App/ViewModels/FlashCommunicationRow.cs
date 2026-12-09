using DiagnosticFlashTool.Core.Flashing;
using DiagnosticFlashTool.Core.Util;

namespace DiagnosticFlashTool.App.ViewModels;

public sealed class FlashCommunicationRow(FlashCommunication message, string nodeName)
{
    private const int PreviewByteCount = 16;

    public string TimeText => message.Timestamp.ToString("HH:mm:ss.fff");
    public string NodeName { get; } = nodeName;
    public string Direction => message.IsResponse ? "RX" : "TX";
    public string FullDataText => HexUtil.ToHex(message.Payload.ToArray());
    public bool IsNegativeResponse => message.IsResponse && message.Payload.Span is [0x7F, ..];
    public bool IsTesterPresent => message.IsResponse
        ? message.Payload.Span is [0x7E, ..] or [0x7F, 0x3E, ..]
        : message.Payload.Span is [0x3E, ..];

    public string DataPreview
    {
        get
        {
            var payload = message.Payload;
            if (payload.Length <= PreviewByteCount)
            {
                return FullDataText;
            }

            var block = !message.IsResponse && payload.Span is [0x36, var counter, ..] ? $"块 0x{counter:X2} · " : "";
            return $"{block}{payload.Length} 字节 · {HexUtil.ToHex(payload[..PreviewByteCount].ToArray())} …";
        }
    }
}
