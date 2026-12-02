using DiagnosticFlashTool.Core.Algorithms;

namespace DiagnosticFlashTool.Application;

/// <summary>Echo-through seed-key stub for sessions using the Mock device.</summary>
/// <remarks>
/// Returns a copy of the supplied seed so offline tests can exercise the 0x27 request-seed and send-key pairing.
/// </remarks>
internal sealed class MockSeedKeyAlgorithm(string name) : ISeedKeyAlgorithm
{
    public string Name { get; } = name;

    public ValueTask<byte[]> ComputeKeyAsync(
        byte[] seed,
        IReadOnlyList<string> parameters,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(seed);
        cancellationToken.ThrowIfCancellationRequested();
        return new ValueTask<byte[]>(seed.ToArray());
    }
}
