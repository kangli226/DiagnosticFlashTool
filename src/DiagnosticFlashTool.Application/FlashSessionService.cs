using DiagnosticFlashTool.Core.Algorithms;
using DiagnosticFlashTool.Core.Can;
using DiagnosticFlashTool.Core.Diagnostics;
using DiagnosticFlashTool.Core.Firmware;
using DiagnosticFlashTool.Core.Flashing;
using DiagnosticFlashTool.Infrastructure.Can;
using DiagnosticFlashTool.Infrastructure.Security;

namespace DiagnosticFlashTool.Application;

/// <summary>Coordinates device lifetime, ISO-TP/UDS transport, Tester Present and the Core flash executor.</summary>
/// <remarks>
/// The service can be hosted by a WPF shell. Connect before flashing and reconnect after changing the active CAN connection settings.
/// </remarks>
public sealed class FlashSessionService : IAsyncDisposable
{
    private readonly CanDeviceFactory _deviceFactory;
    private readonly FirmwareLoader _firmwareLoader;
    private readonly SemaphoreSlim _operationGate = new(1, 1);
    private ICanDevice? _device;
    private CanDeviceOptions? _connectedOptions;
    private bool _disposed;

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

    public async Task ConnectAsync(CanDeviceOptions options, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(options);
        await _operationGate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            ThrowIfDisposed();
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
                _device = device;
                _connectedOptions = CopyConnectionOptions(options);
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
            await DisconnectCoreAsync(cancellationToken).ConfigureAwait(false);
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
            ThrowIfDisposed();
            var device = _device;
            if (device is null || !device.IsOpen)
            {
                throw new InvalidOperationException("CAN 设备尚未连接。");
            }

            if (!ConnectionMatches(options.Device, _connectedOptions))
            {
                throw new InvalidOperationException("刷写参数与当前 CAN 连接不一致，请断开设备后重新连接。");
            }

            if (device is MockCanDevice mockDevice)
            {
                mockDevice.ConfigureTransport(options.Transport);
            }

            var firmwareSet = await Task.Run(
                () => LoadFirmwareSet(options),
                cancellationToken).ConfigureAwait(false);
            using var transport = new IsoTpTransport(device, options.Transport);
            var udsClient = new UdsClient(transport);
            var algorithms = options.CreateAlgorithmRegistry();

            var testerPresent = CreateTesterPresentScheduler(udsClient, options.Timing);
            testerPresent?.Start();
            try
            {
                IFlashFlowExecutor executor = new FlashFlowExecutor(udsClient, algorithms);
                return await executor.ExecuteAsync(
                    new FlashExecutionRequest(
                        options.BootConfig,
                        firmwareSet,
                        options.Timing),
                    progress,
                    cancellationToken).ConfigureAwait(false);
            }
            finally
            {
                if (testerPresent is not null)
                {
                    await testerPresent.DisposeAsync().ConfigureAwait(false);
                }
            }
        }
        finally
        {
            _operationGate.Release();
        }
    }

    public async ValueTask DisposeAsync()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        await _operationGate.WaitAsync().ConfigureAwait(false);
        try
        {
            await DisconnectCoreAsync(CancellationToken.None).ConfigureAwait(false);
        }
        finally
        {
            _operationGate.Release();
            _operationGate.Dispose();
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

    private static TesterPresentScheduler? CreateTesterPresentScheduler(UdsClient udsClient, UdsTimingOptions timing)
    {
        if (timing.TesterPresentIntervalMs <= 0)
        {
            return null;
        }

        return new TesterPresentScheduler(
            udsClient,
            TimeSpan.FromMilliseconds(timing.TesterPresentIntervalMs),
            UdsAddressing.Physical);
    }

    private async Task DisconnectCoreAsync(CancellationToken cancellationToken)
    {
        var device = _device;
        _device = null;
        _connectedOptions = null;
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

    private void ThrowIfDisposed()
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
    }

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
