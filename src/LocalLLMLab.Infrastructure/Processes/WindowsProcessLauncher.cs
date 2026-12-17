using System.Diagnostics;
using System.Runtime.ExceptionServices;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using LocalLLMLab.Application.Processes;

namespace LocalLLMLab.Infrastructure.Processes;

// Internal deterministic fault points verify partial-start cleanup without exposing native
// handle injection or an uncontained launch path to application consumers.
internal enum LaunchFault { None, InvalidAssignment, AfterCreate, Resume }

public sealed class WindowsProcessLauncher : IProcessLauncher
{
    private readonly TimeSpan _cleanupTimeout;
    private readonly LaunchFault _fault;
    private readonly Action<int>? _created;

    public WindowsProcessLauncher(TimeSpan? cleanupTimeout = null)
        : this(cleanupTimeout ?? TimeSpan.FromSeconds(5), LaunchFault.None, null) { }

    internal WindowsProcessLauncher(TimeSpan cleanupTimeout, LaunchFault fault, Action<int>? created)
    {
        ValidateTimeout(cleanupTimeout, false);
        _cleanupTimeout = cleanupTimeout; _fault = fault; _created = created;
    }

    public async Task<IOwnedProcess> StartAsync(ProcessLaunchRequest request, CancellationToken cancellationToken = default)
    {
        if (!OperatingSystem.IsWindows() || RuntimeInformation.ProcessArchitecture != Architecture.X64)
            throw new PlatformNotSupportedException("Contained process launch requires Windows x64.");
        ArgumentNullException.ThrowIfNull(request);
        // Snapshot mutable caller collections before asynchronous verification.
        string executable = ValidatePath(request.ExecutablePath, false);
        string directory = ValidatePath(request.WorkingDirectory, true);
        ArgumentNullException.ThrowIfNull(request.Arguments);
        ArgumentNullException.ThrowIfNull(request.Environment);
        if (request.ExpectedSha256 is not { Length: 64 } || request.ExpectedSha256.Any(c => !Uri.IsHexDigit(c)))
            throw new ArgumentException("A SHA-256 artifact identity is required.", nameof(request));
        string[] arguments = request.Arguments.ToArray();
        if (arguments.Any(a => a is null || a.Contains('\0'))) throw new ArgumentException("Invalid process argument.", nameof(request));
        string command = string.Join(' ', new[] { Quote(executable) }.Concat(arguments.Select(Quote)));
        if (command.Length >= 32767) throw new ArgumentException("Process command exceeds Windows limits.", nameof(request));
        string environment = BuildEnvironment(request.Environment);
        ProcessResourceLimits limits = request.Resources ?? new();
        ValidateResources(limits);

        FileStream? pinnedExecutable = null;
        KernelHandle? job = null, process = null, thread = null;
        WindowsOwnedProcess? owned = null;
        Exception? failure = null;
        string stage = "verify-executable";
        try
        {
            cancellationToken.ThrowIfCancellationRequested();
            // Deny replacement/write/delete while verified code is owned by this component.
            pinnedExecutable = new FileStream(executable, FileMode.Open, FileAccess.Read, FileShare.Read);
            byte[] hash = await SHA256.HashDataAsync(pinnedExecutable, cancellationToken).ConfigureAwait(false);
            if (!Convert.ToHexString(hash).Equals(request.ExpectedSha256, StringComparison.OrdinalIgnoreCase))
                throw new ProcessLifecycleException("executable-identity");
            cancellationToken.ThrowIfCancellationRequested();
            stage = "configure-job";
            job = WindowsNative.CreateJob(limits);
            stage = "create-contained-process";
            int id;
            (process, thread, id) = WindowsNative.CreateSuspended(job, executable, command, environment, directory, _fault == LaunchFault.InvalidAssignment);
            _created?.Invoke(id);
            WindowsNative.VerifyMembership(process, job);
            if (_fault == LaunchFault.AfterCreate) throw new ProcessLifecycleException("partial-start-test");
            cancellationToken.ThrowIfCancellationRequested();
            if (_fault == LaunchFault.Resume) throw new ProcessLifecycleException("resume-thread", 6);
            stage = "resume-thread";
            WindowsNative.Resume(thread);
            cancellationToken.ThrowIfCancellationRequested();
            thread.Dispose();
            if (thread.CloseError != 0) throw new ProcessLifecycleException("close-thread", thread.CloseError);
            thread = null;
            owned = new WindowsOwnedProcess(id, job, process, pinnedExecutable, limits, _cleanupTimeout);
            job = null; process = null; pinnedExecutable = null; // Ownership transferred exactly once.
        }
        catch (Exception error)
        {
            failure = error is OperationCanceledException or ProcessLifecycleException ? error : new ProcessLifecycleException(stage);
            if (job is not null)
            {
                try
                {
                    WindowsNative.Terminate(job);
                    if (!await WindowsOwnedProcess.WaitForEmptyAsync(job, _cleanupTimeout, CancellationToken.None).ConfigureAwait(false))
                        failure = new ProcessLifecycleException("startup-cleanup-timeout", priorStage: (failure as ProcessLifecycleException)?.Stage ?? stage);
                }
                catch (ProcessLifecycleException cleanup) { failure = new ProcessLifecycleException(cleanup.Stage, cleanup.NativeErrorCode, (failure as ProcessLifecycleException)?.Stage ?? stage); }
            }
        }
        finally
        {
            foreach (KernelHandle? handle in new[] { thread, process, job })
            {
                if (handle is null) continue;
                handle.Dispose();
                if (handle.CloseError != 0) failure = new ProcessLifecycleException("startup-close-handle", handle.CloseError, (failure as ProcessLifecycleException)?.Stage ?? stage);
            }
            if (pinnedExecutable is not null)
            {
                try { pinnedExecutable.Dispose(); }
                catch { failure = new ProcessLifecycleException("close-executable", priorStage: (failure as ProcessLifecycleException)?.Stage ?? stage); }
            }
        }
        if (failure is not null) ExceptionDispatchInfo.Capture(failure).Throw();
        return owned!;
    }

    internal static void ValidateTimeout(TimeSpan timeout, bool allowZero)
    {
        if (timeout < TimeSpan.Zero || (!allowZero && timeout == TimeSpan.Zero) || timeout.TotalMilliseconds > int.MaxValue)
            throw new ArgumentOutOfRangeException(nameof(timeout), "A finite supported timeout is required.");
    }

    private static void ValidateResources(ProcessResourceLimits limits)
    {
        if (limits.ActiveProcessLimit == 0 || limits.ProcessCommitBytes == 0 || limits.JobCommitBytes == 0 ||
            limits.CpuRateHundredthsPercent is 0 or > 10000 ||
            limits.ProcessCommitBytes is ulong p && p > (ulong)nuint.MaxValue ||
            limits.JobCommitBytes is ulong j && j > (ulong)nuint.MaxValue ||
            limits.ProcessCommitBytes is ulong a && limits.JobCommitBytes is ulong b && a > b)
            throw new ArgumentException("Invalid OS resource-control settings.", nameof(limits));
    }

    internal static string ValidatePath(string path, bool directory)
    {
        if (string.IsNullOrWhiteSpace(path) || !Path.IsPathFullyQualified(path) || path.StartsWith(@"\\", StringComparison.Ordinal) || path.Contains('\0') || path.IndexOf(':', 2) >= 0)
            throw new ArgumentException("An explicit local absolute path is required.");
        try
        {
            string full = Path.GetFullPath(path);
            if (directory ? !Directory.Exists(full) : !File.Exists(full)) throw new ProcessLifecycleException("required-path");
            for (string? cursor = full; cursor is not null; cursor = Path.GetDirectoryName(cursor))
                if ((File.GetAttributes(cursor) & FileAttributes.ReparsePoint) != 0) throw new ProcessLifecycleException("reparse-path");
            return full;
        }
        catch (ProcessLifecycleException) { throw; }
        catch { throw new ProcessLifecycleException("validate-path"); }
    }

    private static string BuildEnvironment(IReadOnlyDictionary<string, string> values)
    {
        var sorted = new SortedDictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach ((string key, string value) in values)
        {
            if (string.IsNullOrEmpty(key) || key.Contains('=') || key.Contains('\0') || value is null || value.Contains('\0') || !sorted.TryAdd(key, value))
                throw new ArgumentException("Invalid explicit process environment.", nameof(values));
        }
        if (!sorted.TryGetValue("SystemRoot", out string? root) || string.IsNullOrWhiteSpace(root))
            throw new ArgumentException("Explicit environment must include SystemRoot.", nameof(values));
        return string.Concat(sorted.Select(pair => pair.Key + "=" + pair.Value + '\0')) + '\0';
    }

    internal static string Quote(string argument)
    {
        var result = new StringBuilder("\"");
        int slashes = 0;
        foreach (char c in argument)
        {
            if (c == '\\') { slashes++; continue; }
            if (c == '"') result.Append('\\', slashes * 2 + 1).Append(c);
            else result.Append('\\', slashes).Append(c);
            slashes = 0;
        }
        return result.Append('\\', slashes * 2).Append('"').ToString();
    }
}

internal sealed class WindowsOwnedProcess : IOwnedProcess
{
    private readonly object _gate = new();
    private readonly KernelHandle _job, _process;
    private readonly FileStream _executable;
    private readonly TimeSpan _cleanupTimeout;
    private readonly CancellationTokenSource _expedite = new();
    private readonly Task<int> _exit;
    private Task<ProcessShutdownResult>? _shutdown;
    private Task? _dispose;
    private bool _sourceDisposed;
    public int Id { get; }
    public ProcessResourceLimits Resources { get; }
    internal bool IsRunning => WindowsNative.IsRunning(_process);

    internal WindowsOwnedProcess(int id, KernelHandle job, KernelHandle process, FileStream executable, ProcessResourceLimits resources, TimeSpan cleanupTimeout)
    {
        Id = id; _job = job; _process = process; _executable = executable; Resources = resources; _cleanupTimeout = cleanupTimeout;
        _exit = WindowsNative.ObserveExitAsync(process);
    }

    public Task<int> WaitForExitAsync(CancellationToken cancellationToken = default) => _exit.WaitAsync(cancellationToken);

    public async Task<ProcessShutdownResult> ShutdownAsync(ProcessShutdownOptions options, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(options);
        WindowsProcessLauncher.ValidateTimeout(options.GracePeriod, true);
        WindowsProcessLauncher.ValidateTimeout(options.TerminationTimeout, false);
        Task<ProcessShutdownResult> shutdown;
        lock (_gate) shutdown = _shutdown ??= StopCoreAsync(options);
        using var registration = cancellationToken.Register(Expedite);
        ProcessShutdownResult result = await shutdown.ConfigureAwait(false);
        cancellationToken.ThrowIfCancellationRequested();
        return result;
    }

    private void Expedite()
    {
        lock (_gate) if (!_sourceDisposed) _expedite.Cancel();
    }

    private async Task<ProcessShutdownResult> StopCoreAsync(ProcessShutdownOptions options)
    {
        bool empty = false;
        try { empty = await WaitForEmptyAsync(_job, options.GracePeriod, _expedite.Token).ConfigureAwait(false); }
        catch (OperationCanceledException) { }
        bool forced = !empty;
        if (!empty)
        {
            WindowsNative.Terminate(_job);
            if (!await WaitForEmptyAsync(_job, options.TerminationTimeout, CancellationToken.None).ConfigureAwait(false))
                throw new ProcessLifecycleException("shutdown-timeout");
        }
        try { return new(await _exit.WaitAsync(options.TerminationTimeout).ConfigureAwait(false), forced); }
        catch (TimeoutException) { throw new ProcessLifecycleException("exit-observation-timeout"); }
    }

    internal static async Task<bool> WaitForEmptyAsync(KernelHandle job, TimeSpan timeout, CancellationToken token)
    {
        var timer = Stopwatch.StartNew();
        do
        {
            token.ThrowIfCancellationRequested();
            if (WindowsNative.Active(job) == 0) return true;
            TimeSpan remaining = timeout - timer.Elapsed;
            if (remaining <= TimeSpan.Zero) return false;
            await Task.Delay(TimeSpan.FromMilliseconds(Math.Min(20, remaining.TotalMilliseconds)), token).ConfigureAwait(false);
        } while (true);
    }

    public ValueTask DisposeAsync()
    {
        lock (_gate)
        {
            if (_dispose is null)
            {
                Expedite();
                _shutdown ??= StopCoreAsync(new(TimeSpan.Zero, _cleanupTimeout));
                _dispose = DisposeCoreAsync(_shutdown);
            }
            return new ValueTask(_dispose);
        }
    }

    private async Task DisposeCoreAsync(Task<ProcessShutdownResult> shutdown)
    {
        Exception? failure = null;
        try { await shutdown.ConfigureAwait(false); }
        catch (Exception error) { failure = error; }
        finally
        {
            // Closing the last job handle is also the fallback when explicit termination fails.
            foreach (KernelHandle handle in new[] { _job, _process })
            {
                handle.Dispose();
                if (handle.CloseError != 0) failure = new ProcessLifecycleException("dispose-handle", handle.CloseError, (failure as ProcessLifecycleException)?.Stage);
            }
            try { _executable.Dispose(); }
            catch { failure = new ProcessLifecycleException("close-executable", priorStage: (failure as ProcessLifecycleException)?.Stage); }
            lock (_gate) { _sourceDisposed = true; _expedite.Dispose(); }
        }
        if (failure is not null) ExceptionDispatchInfo.Capture(failure).Throw();
    }
}
