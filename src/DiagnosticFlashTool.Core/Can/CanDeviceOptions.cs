namespace DiagnosticFlashTool.Core.Can;

/// <summary>指定打开 CAN 适配器使用的连接参数。</summary>
/// <remarks>
/// 设备索引和通道共同选择连接端口。CAN FD 连接还使用数据段速率和速率切换设置。
/// </remarks>
public sealed class CanDeviceOptions
{
    public string DeviceType { get; set; } = "Mock";
    public uint DeviceIndex { get; set; }
    public uint Channel { get; set; }
    public uint BaudRate { get; set; } = 500_000;
    public CanProtocol Protocol { get; set; } = CanProtocol.Can;
    public uint CanFdDataBaudRate { get; set; } = 2_000_000;
    public bool UseBitRateSwitch { get; set; } = true;
}
