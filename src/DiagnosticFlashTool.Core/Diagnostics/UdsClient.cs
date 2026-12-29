namespace DiagnosticFlashTool.Core.Diagnostics;

internal delegate void UdsPayloadObserver(bool isResponse, ReadOnlyMemory<byte> payload, byte? timedOutServiceId = null);

/// <summary>通过 ISO-TP 发送 UDS 请求并等待响应。</summary>
/// <remarks>
/// 初次响应按 P2 等待。收到 <c>0x78</c> 后按 P2* 等待后续响应，并遵守配置的总超时。
/// </remarks>
public sealed class UdsClient
{
    private readonly IsoTpTransport _transport;
    private readonly SemaphoreSlim _requestGate = new(1, 1);

    public UdsClient(IsoTpTransport transport)
    {
        _transport = transport;
    }

    public async Task<UdsResponse> SendAsync(
        byte serviceId,
        IEnumerable<byte> parameters,
        UdsAddressing addressing,
        TimeSpan responseTimeout,
        TimeSpan pendingTimeout,
        CancellationToken cancellationToken)
    {
        return await SendAsync(
            serviceId,
            parameters,
            addressing,
            UdsTimingOptions.FromRequestTimeouts(responseTimeout, pendingTimeout),
            cancellationToken).ConfigureAwait(false);
    }

    public Task<UdsResponse> SendAsync(
        byte serviceId,
        IEnumerable<byte> parameters,
        UdsAddressing addressing,
        UdsTimingOptions timing,
        CancellationToken cancellationToken) =>
        SendAsync(serviceId, parameters, addressing, timing, cancellationToken, null);

    internal async Task<UdsResponse> SendAsync(
        byte serviceId,
        IEnumerable<byte> parameters,
        UdsAddressing addressing,
        UdsTimingOptions timing,
        CancellationToken cancellationToken,
        UdsPayloadObserver? observePayload)
    {
        await _requestGate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            timing.Validate();
            var request = new[] { serviceId }.Concat(parameters).ToArray();
            var response = await _transport.SendAndReceiveAsync(
                request, addressing, timing.P2ClientTimeout, cancellationToken, observePayload).ConfigureAwait(false);
            observePayload?.Invoke(isResponse: true, response);

            var deadline = timing.PendingOverallTimeout is { } overall
                ? DateTimeOffset.UtcNow + overall
                : DateTimeOffset.MaxValue;
            while (IsResponsePending(response))
            {
                var remaining = deadline - DateTimeOffset.UtcNow;
                if (remaining <= TimeSpan.Zero)
                {
                    throw new TimeoutException($"UDS Pending 响应等待超过 {timing.PendingOverallTimeout?.TotalMilliseconds:0} 毫秒。");
                }

                var waitTimeout = remaining < timing.P2StarClientTimeout
                    ? remaining
                    : timing.P2StarClientTimeout;
                response = await _transport.WaitForPayloadAsync(waitTimeout, cancellationToken).ConfigureAwait(false);
                observePayload?.Invoke(isResponse: true, response);
            }

            return UdsResponse.FromPayload(request, response);
        }
        catch (TimeoutException)
        {
            // 下载失败后可能立即补发 0x37，需在收尾请求之前按原服务记录超时。
            observePayload?.Invoke(isResponse: false, ReadOnlyMemory<byte>.Empty, serviceId);
            throw;
        }
        finally
        {
            _requestGate.Release();
        }
    }

    public Task<UdsResponse> SendRawAsync(
        byte[] request,
        UdsAddressing addressing,
        TimeSpan responseTimeout,
        TimeSpan pendingTimeout,
        CancellationToken cancellationToken)
    {
        if (request.Length == 0)
        {
            throw new ArgumentException("UDS 请求数据不能为空。", nameof(request));
        }

        return SendAsync(request[0], request.Skip(1), addressing, responseTimeout, pendingTimeout, cancellationToken);
    }

    public Task<UdsResponse> SendRawAsync(
        byte[] request,
        UdsAddressing addressing,
        UdsTimingOptions timing,
        CancellationToken cancellationToken) =>
        SendRawAsync(request, addressing, timing, cancellationToken, null);

    internal Task<UdsResponse> SendRawAsync(
        byte[] request,
        UdsAddressing addressing,
        UdsTimingOptions timing,
        CancellationToken cancellationToken,
        UdsPayloadObserver? observePayload)
    {
        if (request.Length == 0)
        {
            throw new ArgumentException("UDS 请求数据不能为空。", nameof(request));
        }

        return SendAsync(request[0], request.Skip(1), addressing, timing, cancellationToken, observePayload);
    }

    public async Task SendNoResponseAsync(
        byte serviceId,
        IEnumerable<byte> parameters,
        UdsAddressing addressing,
        CancellationToken cancellationToken)
    {
        await _requestGate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            var request = new[] { serviceId }.Concat(parameters).ToArray();
            await _transport.SendOnlyAsync(request, addressing, cancellationToken).ConfigureAwait(false);
        }
        finally
        {
            _requestGate.Release();
        }
    }

    private static bool IsResponsePending(byte[] payload)
    {
        return payload is [0x7F, _, 0x78, ..];
    }
}
