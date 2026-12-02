namespace DiagnosticFlashTool.Core.Can;

/// <summary>描述探测到的 CAN 适配器。</summary>
/// <remarks>
/// 探测结果可用于显示型号、序列号与通道数。<c>SupportsCanFd</c> 表示该设备支持 CAN FD。
/// </remarks>
public sealed record CanDeviceInfo(
    string Model,
    string SerialNumber,
    uint ChannelCount,
    bool SupportsCanFd,
    uint DeviceType = 0,
    uint DeviceIndex = 0);
