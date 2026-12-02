namespace DiagnosticFlashTool.Core.Diagnostics;

/// <summary>为 ISO-TP 提供 CAN 传输参数。</summary>
/// <remarks>
/// 物理请求、功能请求与 ECU 响应使用独立标识符。接收端根据配置通告流控块长与最小帧间隔。
/// </remarks>
public sealed class DiagnosticTransportOptions
{
    public uint PhysicalRequestId { get; set; } = 0x18DA5535;
    public uint FunctionalRequestId { get; set; } = 0x18DA55FF;
    public uint ResponseId { get; set; } = 0x18DA3555;
    public uint Channel { get; set; }
    public bool ExtendedFrame { get; set; } = true;
    public int FrameDataLength { get; set; } = 8;
    public int FlowControlBlockSize { get; set; } = 0x0A;
    public int FlowControlStMinMs { get; set; } = 10;
}
