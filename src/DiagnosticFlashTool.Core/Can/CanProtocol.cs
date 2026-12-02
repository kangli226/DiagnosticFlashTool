namespace DiagnosticFlashTool.Core.Can;

public enum CanProtocol
{
    Can,
    CanFd
}

/// <summary>在 CAN 协议枚举与配置字符串之间转换。</summary>
/// <remarks>
/// 解析时忽略首尾空白与大小写。<c>CANFD</c> 表示 CAN FD，其余值按经典 CAN 处理。
/// </remarks>
public static class CanProtocolExtensions
{
    public static CanProtocol Parse(string? value)
    {
        return string.Equals(value?.Trim(), "CANFD", StringComparison.OrdinalIgnoreCase)
            || string.Equals(value?.Trim(), "CAN FD", StringComparison.OrdinalIgnoreCase)
            ? CanProtocol.CanFd
            : CanProtocol.Can;
    }

    public static string ToConfigValue(this CanProtocol protocol) =>
        protocol == CanProtocol.CanFd ? "CANFD" : "CAN";
}
