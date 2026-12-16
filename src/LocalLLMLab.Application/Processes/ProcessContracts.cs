namespace LocalLLMLab.Application.Processes;

/// <summary>Optional OS controls, without assumed production thresholds.</summary>
public sealed record ProcessResourceLimits(
    uint? ActiveProcessLimit = null,
    ulong? ProcessCommitBytes = null,
    ulong? JobCommitBytes = null,
    uint? CpuRateHundredthsPercent = null);

/// <summary>The expected digest must come from the caller's trusted artifact record.
/// Environment replaces inheritance; include the host SystemRoot explicitly.
/// Arguments and environment are private data and must not be diagnostic messages.</summary>
public sealed record ProcessLaunchRequest(
    string ExecutablePath,
    string ExpectedSha256,
    IReadOnlyList<string> Arguments,
    string WorkingDirectory,
    IReadOnlyDictionary<string, string> Environment,
    ProcessResourceLimits? Resources = null);

public sealed record ProcessShutdownOptions(TimeSpan GracePeriod, TimeSpan TerminationTimeout);
public sealed record ProcessShutdownResult(int ExitCode, bool Forced);

public interface IProcessLauncher
{
    Task<IOwnedProcess> StartAsync(ProcessLaunchRequest request, CancellationToken cancellationToken = default);
}

public interface IOwnedProcess : IAsyncDisposable
{
    int Id { get; }
    ProcessResourceLimits Resources { get; }
    /// <summary>Cancels observation only. Ownership still requires shutdown/disposal.</summary>
    Task<int> WaitForExitAsync(CancellationToken cancellationToken = default);
    /// <summary>The caller may request a runtime-specific graceful stop before calling this.
    /// Cancellation expedites forced cleanup; it never abandons the owned job.</summary>
    Task<ProcessShutdownResult> ShutdownAsync(ProcessShutdownOptions options, CancellationToken cancellationToken = default);
}

/// <summary>Safe to log: no executable path, arguments, environment or native output.</summary>
public sealed class ProcessLifecycleException(string stage, int? nativeErrorCode = null, string? priorStage = null) : Exception(
    nativeErrorCode is int code
        ? $"Contained process operation failed at {stage} (native error {code})."
        : $"Contained process operation failed at {stage}.")
{
    public string Stage { get; } = stage;
    public int? NativeErrorCode { get; } = nativeErrorCode;
    public string? PriorStage { get; } = priorStage;
}
