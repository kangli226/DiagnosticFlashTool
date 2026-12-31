using DiagnosticFlashTool.Core.Can;

namespace DiagnosticFlashTool.Infrastructure.Can;

/// <summary>创建设备收发实现和设备探测器。</summary>
/// <remarks>
/// 使用 <c>Mock</c> 设备可离线运行。ZLG 设备探测通过设备目录识别型号和原生类型编号。
/// </remarks>
public sealed class CanDeviceFactory
{
    internal Func<ICanDevice> CreateMock { get; init; } = static () => new MockCanDevice();

    public ICanDevice Create(string deviceType)
    {
        return string.Equals(deviceType, "Mock", StringComparison.OrdinalIgnoreCase)
            ? CreateMock()
            : new ZlgCanDevice();
    }

    public ICanDeviceProbe CreateProbe(string deviceType)
    {
        return ZlgDeviceCatalog.IsZlg(deviceType)
            ? new ZlgCanDeviceProbe()
            : new MockCanDeviceProbe();
    }

    /// <summary>提供离线模式下的 CAN 适配器探测结果。</summary>
    /// <remarks>
    /// 探测结果固定声明两个通道和 CAN FD 能力，并带回调用方指定的设备索引。
    /// </remarks>
    private sealed class MockCanDeviceProbe : ICanDeviceProbe
    {
        public Task<CanDeviceInfo?> ProbeAsync(string deviceType, uint deviceIndex = 0, CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();
            return Task.FromResult<CanDeviceInfo?>(new("Mock CAN/CANFD", "MOCK-0001", 2, true, 0, deviceIndex));
        }
    }
}
