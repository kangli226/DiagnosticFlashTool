using DiagnosticFlashTool.App.Utilities;
using DiagnosticFlashTool.Core.Flashing;
using DiagnosticFlashTool.Core.Util;

namespace DiagnosticFlashTool.App.ViewModels;

public sealed class FlashCommunicationRow : ObservableObject
{
    private const int PreviewByteCount = 16;
    private readonly FlashCommunication _message;
    private string _timeText;

    public FlashCommunicationRow(FlashCommunication message, string nodeName)
    {
        _message = message;
        NodeName = nodeName;
        TimestampValue = message.Timestamp.LocalDateTime;
        Timestamp = CommunicationTimeFormatter.Absolute(TimestampValue);
        _timeText = Timestamp;
    }

    internal int HistoryIndex { get; init; }
    public DateTime TimestampValue { get; }
    public string Timestamp { get; }
    public string TimeText
    {
        get => _timeText;
        private set => SetProperty(ref _timeText, value);
    }

    public string NodeName { get; }
    public string Direction => IsTimeout ? "超时" : _message.IsResponse ? "RX" : "TX";
    public string FullDataText => HexUtil.ToHex(_message.Payload.ToArray());
    public bool IsTimeout => _message.TimedOutServiceId.HasValue;
    public bool IsNegativeResponse => _message.IsResponse && _message.Payload.Span is [0x7F, _, _, ..];
    public bool IsTesterPresent => _message.TimedOutServiceId == 0x3E || (_message.IsResponse
        ? _message.Payload.Span is [0x7E, ..] or [0x7F, 0x3E, ..]
        : _message.Payload.Span is [0x3E, ..]);
    public bool IsLongTransferData => !_message.IsResponse && _message.Payload.Length > PreviewByteCount
        && _message.Payload.Span[0] == 0x36;

    public string DataPreview
    {
        get
        {
            if (_message.TimedOutServiceId is { } serviceId)
            {
                return $"服务 0x{serviceId:X2} 通信超时";
            }

            var payload = _message.Payload;
            if (payload.Length <= PreviewByteCount)
            {
                return FullDataText;
            }

            var block = IsLongTransferData ? $"块 0x{payload.Span[1]:X2} · " : "";
            return $"{block}{payload.Length} 字节 · {HexUtil.ToHex(payload[..PreviewByteCount].ToArray())} …";
        }
    }

    internal void UpdateTimestampDisplay(bool useRelativeTime, DateTime? origin)
    {
        TimeText = useRelativeTime && origin is { } start
            ? CommunicationTimeFormatter.Relative(TimestampValue, start)
            : Timestamp;
    }
}
