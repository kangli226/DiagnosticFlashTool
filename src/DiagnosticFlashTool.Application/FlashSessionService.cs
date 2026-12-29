using DiagnosticFlashTool.Core.Algorithms;
using DiagnosticFlashTool.Core.Can;
using DiagnosticFlashTool.Core.Diagnostics;
using DiagnosticFlashTool.Core.Firmware;
using DiagnosticFlashTool.Core.Flashing;
using DiagnosticFlashTool.Infrastructure.Can;

namespace DiagnosticFlashTool.Application;

/// <summary>Coordinates device lifetime, ISO-TP/UDS transport, Tester Present and the Core flash executor.</summary>
/// <remarks>
/// The service can be hosted by a WPF shell. Connect before flashing and reconnect after changing the active CAN connection settings.
/// </remarks>
public sealed class FlashSessionService : IAsyncDisposable
{
    public sealed record ConnectionInfo(CanDeviceInfo? DeviceInfo, CanProtocol ActiveProtocol, uint BaudRate);

    private readonly CanDeviceFactory _deviceFactory;
    private readonly FirmwareLoader _firmwareLoader;
    private readonly SemaphoreSlim _operationGate = new(1, 1);
    private readonly Lock _disposeLock = new();
    private ICanDevice? _device;
    private CanDeviceOptions? _connectedOptions;
    private volatile bool _closing;
    private Task? _disposeTask;

    public FlashSessionService(
        CanDeviceFactory? deviceFactory = null,
        FirmwareLoader? firmwareLoader = null)
    {
        _deviceFactory = deviceFactory ?? new CanDeviceFactory();
        _firmwareLoader = firmwareLoader ?? new FirmwareLoader();
    }

    public event EventHandler<CanFrame>? FrameReceived;
    public event EventHandler<CanFrame>? FrameSent;

    public bool IsConnected => _device?.IsOpen == true;
    public ConnectionInfo? Connection { get; private set; }

    public async Task<CanDeviceInfo?> ProbeAsync(string deviceType, CancellationToken cancellationToken = default)
    {
        await _operationGate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            ThrowIfClosing();
            return await _deviceFactory.CreateProbe(deviceType)
                .ProbeAsync(deviceType, cancellationToken: cancellationToken).ConfigureAwait(false);
        }
        finally
        {
            _operationGate.Release();
        }
    }

    public async Task ConnectAsync(CanDeviceOptions options, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(options);
        await _operationGate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            ThrowIfClosing();
            if (IsConnected)
            {
                if (ConnectionMatches(options, _connectedOptions))
                {
                    return;
                }

                throw new InvalidOperationException("CAN 连接参数已改变，请断开设备后重新连接。");
            }

            if (_device is not null)
            {
                await DisconnectCoreAsync(CancellationToken.None).ConfigureAwait(false);
            }

            var device = _deviceFactory.Create(options.DeviceType);
            device.FrameReceived += ForwardFrameReceived;
            device.FrameSent += ForwardFrameSent;
            try
            {
                await device.OpenAsync(options, cancellationToken).ConfigureAwait(false);
                _connectedOptions = CopyConnectionOptions(options);
                Connection = new(device.DeviceInfo, device.ActiveProtocol, options.BaudRate);
                _device = device;
            }
            catch
            {
                device.FrameReceived -= ForwardFrameReceived;
                device.FrameSent -= ForwardFrameSent;
                await device.DisposeAsync().ConfigureAwait(false);
                throw;
            }
        }
        finally
        {
            _operationGate.Release();
        }
    }

    public async Task DisconnectAsync(CancellationToken cancellationToken = default)
    {
        await _operationGate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            ThrowIfClosing();
            await DisconnectCoreAsync(cancellationToken).ConfigureAwait(false);
        }
        finally
        {
            _operationGate.Release();
        }
    }

    public async Task SendFrameAsync(CanFrame frame, CancellationToken cancellationToken = default)
    {
        await _operationGate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            await GetConnectedDevice().SendAsync(frame, cancellationToken).ConfigureAwait(false);
        }
        finally
        {
            _operationGate.Release();
        }
    }

    public async Task<bool> WaitForBusTrafficAsync(TimeSpan timeout, CancellationToken cancellationToken = default)
    {
        await _operationGate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            var device = GetConnectedDevice();
            var received = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            void OnTraffic(object? sender, CanFrame frame) => received.TrySetResult();

            device.FrameReceived += OnTraffic;
            try
            {
                await received.Task.WaitAsync(timeout, cancellationToken).ConfigureAwait(false);
                return true;
            }
            catch (TimeoutException)
            {
                return false;
            }
            finally
            {
                device.FrameReceived -= OnTraffic;
            }
        }
        finally
        {
            _operationGate.Release();
        }
    }

    public async Task<FlashResult> FlashAsync(
        FlashSessionOptions options,
        IProgress<FlashProgress>? progress = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(options);
        options.Validate();

        await _operationGate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            var device = GetConnectedDevice();
            if (!ConnectionMatches(options.Device, _connectedOptions))
            {
                throw new InvalidOperationException("刷写参数与当前 CAN 连接不一致，请断开设备后重新连接。");
            }

            var firmwareSet = await Task.Run(
                () => LoadFirmwareSet(options),
                cancellationToken).ConfigureAwait(false);
            var request = new FlashExecutionRequest(options.BootConfig, firmwareSet, options.Timing);
            return await ExecuteFlashAsync(device, request, options.Transport, options.CreateAlgorithmRegistry(),
                progress, cancellationToken).ConfigureAwait(false);
        }
        finally
        {
            _operationGate.Release();
        }
    }

    /// <summary>执行宿主已校验并加载的刷写请求。</summary>
    /// <remarks>调用方负责校验项目配置和加载固件。未提供时序时沿用 Core 的默认时序。</remarks>
    public Task<FlashResult> FlashAsync(
        FlashExecutionRequest request,
        DiagnosticTransportOptions transport,
        SeedKeyAlgorithmRegistry algorithms,
        IProgress<FlashProgress>? progress = null,
        CancellationToken cancellationToken = default) =>
        FlashAsync(request, transport, algorithms, null, progress, cancellationToken);

    /// <summary>使用宿主预检时解析的同一组安全访问与下载校验算法执行刷写。</summary>
    public async Task<FlashResult> FlashAsync(
        FlashExecutionRequest request,
        DiagnosticTransportOptions transport,
        SeedKeyAlgorithmRegistry algorithms,
        CrcAlgorithmRegistry? crcAlgorithms,
        IProgress<FlashProgress>? progress,
        CancellationToken cancellationToken)
    {
        await _operationGate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            var device = GetConnectedDevice();
            if (transport.Channel != _connectedOptions!.Channel)
            {
                throw new InvalidOperationException("诊断传输通道必须与已连接的 CAN 通道一致。");
            }

            return await ExecuteFlashAsync(device, request, transport, algorithms, progress, cancellationToken, crcAlgorithms)
                .ConfigureAwait(false);
        }
        finally
        {
            _operationGate.Release();
        }
    }

    private static async Task<FlashResult> ExecuteFlashAsync(
        ICanDevice device,
        FlashExecutionRequest request,
        DiagnosticTransportOptions options,
        SeedKeyAlgorithmRegistry algorithms,
        IProgress<FlashProgress>? progress,
        CancellationToken cancellationToken,
        CrcAlgorithmRegistry? crcAlgorithms = null)
    {
        if (device is MockCanDevice mockDevice)
        {
            mockDevice.ConfigureTransport(options);
        }

        using var transport = new IsoTpTransport(device, options);
        var udsClient = new UdsClient(transport);
        await using var testerPresent = request.Timing is { TesterPresentIntervalMs: > 0 } timing
            ? new TesterPresentScheduler(udsClient, TimeSpan.FromMilliseconds(timing.TesterPresentIntervalMs), UdsAddressing.Physical)
            : null;
        testerPresent?.Start();

        var executor = new FlashFlowExecutor(udsClient, algorithms, crcAlgorithms);
        return await executor.ExecuteAsync(request, progress, cancellationToken).ConfigureAwait(false);
    }

    public ValueTask DisposeAsync()
    {
        lock (_disposeLock)
        {
            _closing = true;
            return new(_disposeTask ??= DisposeCoreAsync());
        }
    }

    private async Task DisposeCoreAsync()
    {
        await _operationGate.WaitAsync().ConfigureAwait(false);
        try
        {
            await DisconnectCoreAsync(CancellationToken.None).ConfigureAwait(false);
        }
        finally
        {
            // 已排队的调用仍需进入操作门并检查关闭状态。
            _operationGate.Release();
        }
    }

    private FirmwareSet LoadFirmwareSet(FlashSessionOptions options)
    {
        FirmwareImage? driver = null;
        if (!string.IsNullOrWhiteSpace(options.DriverFilePath))
        {
            driver = _firmwareLoader.Load(options.DriverFilePath, FirmwareImageKind.Driver, options.DriverFallbackAddress);
        }

        var applications = options.ApplicationFilePaths
            .Where(path => !string.IsNullOrWhiteSpace(path))
            .Select(path => _firmwareLoader.Load(path, FirmwareImageKind.Application, options.ApplicationFallbackAddress))
            .ToList();

        return new FirmwareSet
        {
            Driver = driver,
            Applications = applications
        };
    }

    private async Task DisconnectCoreAsync(CancellationToken cancellationToken)
    {
        var device = _device;
        _device = null;
        _connectedOptions = null;
        Connection = null;
        if (device is null)
        {
            return;
        }

        device.FrameReceived -= ForwardFrameReceived;
        device.FrameSent -= ForwardFrameSent;
        try
        {
            await device.CloseAsync(cancellationToken).ConfigureAwait(false);
        }
        finally
        {
            await device.DisposeAsync().ConfigureAwait(false);
        }
    }

    private void ForwardFrameReceived(object? sender, CanFrame frame) => FrameReceived?.Invoke(this, frame);

    private void ForwardFrameSent(object? sender, CanFrame frame) => FrameSent?.Invoke(this, frame);

    private ICanDevice GetConnectedDevice()
    {
        ThrowIfClosing();
        return _device is { IsOpen: true } device
            ? device
            : throw new InvalidOperationException("CAN 设备尚未连接。");
    }

    private void ThrowIfClosing() => ObjectDisposedException.ThrowIf(_closing, this);

    private static CanDeviceOptions CopyConnectionOptions(CanDeviceOptions options)
    {
        return new CanDeviceOptions
        {
            DeviceType = options.DeviceType,
            DeviceIndex = options.DeviceIndex,
            Channel = options.Channel,
            BaudRate = options.BaudRate,
            Protocol = options.Protocol,
            CanFdDataBaudRate = options.CanFdDataBaudRate,
            UseBitRateSwitch = options.UseBitRateSwitch
        };
    }

    private static bool ConnectionMatches(CanDeviceOptions current, CanDeviceOptions? connected)
    {
        return connected is not null
            && string.Equals(current.DeviceType, connected.DeviceType, StringComparison.OrdinalIgnoreCase)
            && current.DeviceIndex == connected.DeviceIndex
            && current.Channel == connected.Channel
            && current.BaudRate == connected.BaudRate
            && current.Protocol == connected.Protocol
            && current.CanFdDataBaudRate == connected.CanFdDataBaudRate
            && current.UseBitRateSwitch == connected.UseBitRateSwitch;
    }
}
