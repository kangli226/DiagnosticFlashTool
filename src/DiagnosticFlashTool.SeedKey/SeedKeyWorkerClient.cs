using System.Diagnostics;
using System.Reflection.PortableExecutable;
using System.Text.Json;

namespace DiagnosticFlashTool.SeedKey;

/// <summary>Invokes the architecture-selected SeedKeyWorker process to generate a key.</summary>
/// <remarks>
/// The process boundary isolates vendor DLL crashes and architecture mismatches from the host.
/// Cancellation or timeout during the request triggers an attempt to terminate the worker.
/// </remarks>
public sealed class SeedKeyWorkerClient
{
    private const string WorkerExecutableName = "DiagnosticFlashTool.SeedKeyWorker.exe";

    public async Task<byte[]> ComputeKeyAsync(
        SeedKeyDllOptions options,
        byte[] seed,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(options);
        ArgumentNullException.ThrowIfNull(seed);
        options.Validate();

        var dllPath = Path.GetFullPath(options.DllPath);
        var dllMachine = ReadPeMachine(dllPath);
        var workerPath = ResolveWorkerPath(options.WorkerPath, dllMachine, dllPath);
        if (!File.Exists(workerPath))
        {
            throw new FileNotFoundException("Seed-key worker executable was not found.", workerPath);
        }

        EnsureArchitectureCompatible(dllMachine, dllPath, workerPath);

        var request = new SeedKeyWorkerRequest
        {
            DllPath = dllPath,
            EntryPoint = options.EntryPoint,
            CallingConvention = options.CallingConvention,
            SeedHex = SeedKeyWorkerProtocol.FormatHex(seed),
            SecurityLevel = options.SecurityLevel,
            Variant = options.Variant,
            Options = options.Options,
            TimeoutMs = options.TimeoutMs
        };

        var startInfo = new ProcessStartInfo
        {
            FileName = workerPath,
            WorkingDirectory = Path.GetDirectoryName(workerPath) ?? AppContext.BaseDirectory,
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardInput = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true
        };

        var requestJson = JsonSerializer.Serialize(request, SeedKeyWorkerProtocol.JsonOptions);
        cancellationToken.ThrowIfCancellationRequested();
        using var process = new Process { StartInfo = startInfo, EnableRaisingEvents = true };
        if (!process.Start())
        {
            throw new InvalidOperationException("Unable to start SeedKeyWorker.");
        }

        using var timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeoutCts.CancelAfter(options.TimeoutMs);

        string responseJson;
        string stderr;
        try
        {
            // Drain both pipes while the worker runs. WaitAsync also bounds a blocked pipe read.
            var stdoutTask = process.StandardOutput.ReadToEndAsync();
            var stderrTask = process.StandardError.ReadToEndAsync();
            var requestTask = WriteRequestAsync(process.StandardInput, requestJson, timeoutCts.Token);
            var exitTask = process.WaitForExitAsync(timeoutCts.Token);
            await Task.WhenAll(requestTask, stdoutTask, stderrTask, exitTask)
                .WaitAsync(timeoutCts.Token).ConfigureAwait(false);
            responseJson = await stdoutTask.ConfigureAwait(false);
            stderr = await stderrTask.ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (timeoutCts.IsCancellationRequested)
        {
            TryTerminate(process);
            cancellationToken.ThrowIfCancellationRequested();
            throw new TimeoutException($"Seed-key worker timeout after {options.TimeoutMs} ms.");
        }
        catch
        {
            TryTerminate(process);
            throw;
        }

        if (string.IsNullOrWhiteSpace(responseJson))
        {
            throw new InvalidOperationException(string.IsNullOrWhiteSpace(stderr)
                ? "Seed-key worker returned no response."
                : $"Seed-key worker failed: {stderr.Trim()}");
        }

        SeedKeyWorkerResponse response;
        try
        {
            response = JsonSerializer.Deserialize<SeedKeyWorkerResponse>(responseJson, SeedKeyWorkerProtocol.JsonOptions)
                ?? throw new InvalidDataException("Seed-key worker returned an empty response.");
        }
        catch (JsonException ex)
        {
            throw new InvalidDataException("Seed-key worker returned invalid JSON.", ex);
        }

        if (!response.Success)
        {
            throw new InvalidOperationException(response.Error ?? "Seed-key DLL failed to generate a key.");
        }

        if (process.ExitCode != 0)
        {
            throw new InvalidOperationException($"Seed-key worker returned success but exited with code {process.ExitCode}.");
        }

        if (string.IsNullOrWhiteSpace(response.KeyHex))
        {
            throw new InvalidDataException("Seed-key worker response did not contain a key.");
        }

        return SeedKeyWorkerProtocol.ParseHex(response.KeyHex);
    }

    private static async Task WriteRequestAsync(StreamWriter writer, string requestJson, CancellationToken cancellationToken)
    {
        await writer.WriteLineAsync(requestJson.AsMemory(), cancellationToken).ConfigureAwait(false);
        await writer.FlushAsync(cancellationToken).ConfigureAwait(false);
        writer.Close();
    }

    private static string ResolveWorkerPath(string? configuredPath, Machine? dllMachine, string dllPath)
    {
        if (configuredPath is not null)
        {
            return Path.GetFullPath(configuredPath, AppContext.BaseDirectory);
        }

        var runtimeIdentifier = dllMachine switch
        {
            Machine.I386 => "win-x86",
            Machine.Amd64 => "win-x64",
            Machine machine => throw new NotSupportedException(
                $"Automatic worker selection supports x86 and x64 Seed-key DLLs. Found {DescribeMachine(machine)}."),
            null => throw new BadImageFormatException("Unable to read the Seed-key DLL architecture.", dllPath)
        };
        var workerPath = Path.Combine(AppContext.BaseDirectory, "SeedKeyWorker", runtimeIdentifier, WorkerExecutableName);
        if (File.Exists(workerPath))
        {
            return workerPath;
        }

        // Existing deployments may have the worker next to the application executable.
        var legacyPath = Path.Combine(AppContext.BaseDirectory, WorkerExecutableName);
        return File.Exists(legacyPath) && ReadPeMachine(legacyPath) == dllMachine ? legacyPath : workerPath;
    }

    private static void EnsureArchitectureCompatible(Machine? dllMachine, string dllPath, string workerPath)
    {
        var workerMachine = ReadPeMachine(workerPath);
        if (dllMachine is null || workerMachine is null || dllMachine == workerMachine)
        {
            return;
        }

        throw new BadImageFormatException(
            $"Seed-key DLL architecture {DescribeMachine(dllMachine.Value)} does not match worker architecture {DescribeMachine(workerMachine.Value)}.",
            dllPath);
    }

    private static Machine? ReadPeMachine(string path)
    {
        try
        {
            using var stream = File.OpenRead(path);
            using var reader = new PEReader(stream);
            return reader.PEHeaders.PEHeader is null ? null : reader.PEHeaders.CoffHeader.Machine;
        }
        catch (Exception ex) when (ex is IOException or BadImageFormatException)
        {
            return null;
        }
    }

    private static string DescribeMachine(Machine machine)
    {
        return machine switch
        {
            Machine.I386 => "x86",
            Machine.Amd64 => "x64",
            Machine.Arm64 => "ARM64",
            _ => $"0x{(ushort)machine:X4}"
        };
    }

    private static void TryTerminate(Process process)
    {
        try
        {
            if (!process.HasExited)
            {
                process.Kill(entireProcessTree: true);
            }
        }
        catch
        {
            // The timeout/cancellation is the authoritative failure.
        }
    }
}
