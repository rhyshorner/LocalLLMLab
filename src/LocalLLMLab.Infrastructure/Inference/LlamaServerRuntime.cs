using System.Globalization;
using LocalLLMLab.Application.Connectivity;
using LocalLLMLab.Application.Inference;
using LocalLLMLab.Application.Processes;
using LocalLLMLab.Core.Inference;
using LocalLLMLab.Infrastructure.Connectivity;
using LocalLLMLab.Infrastructure.Processes;

namespace LocalLLMLab.Infrastructure.Inference;

/// <summary>Windows CPU-only managed adapter for the assessed llama.cpp b12858 protocol.</summary>
public sealed class LlamaServerRuntime : IInferenceRuntime
{
    private static readonly SemaphoreSlim ModelSlot = new(1, 1);
    private readonly string _workingRoot;
    private readonly IProtectedLocalProcessLauncher _launcher;
    public LlamaServerRuntime(string workingRoot) : this(workingRoot, new WindowsLoopbackLauncher()) { }
    internal LlamaServerRuntime(string workingRoot, IProtectedLocalProcessLauncher launcher)
    { _workingRoot = workingRoot; _launcher = launcher; }

    public async Task<InferenceOutcome<IInferenceSession>> LoadAsync(RuntimeIdentity runtime, ModelLoadConfiguration configuration,
        TimeSpan startupTimeout, CancellationToken cancellationToken = default)
    {
        if (!ModelSlot.Wait(0)) return Failed(InferenceFailureCode.SessionBusy, CleanupOutcome.NotRequired);
        FileStream? executable = null, model = null;
        IProtectedLocalSession? endpoint = null;
        LlamaServerSession? session = null;
        string? directory = null;
        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        try
        {
            ArgumentNullException.ThrowIfNull(runtime);
            ArgumentNullException.ThrowIfNull(configuration);
            WindowsProcessLauncher.ValidateTimeout(startupTimeout, false);
            deadline.CancelAfter(startupTimeout);
            deadline.Token.ThrowIfCancellationRequested();
            string root = VerifiedArtifact.LocalPath(_workingRoot, true);
            executable = await VerifiedArtifact.OpenAsync(runtime.Executable, false, deadline.Token).ConfigureAwait(false);
            model = await VerifiedArtifact.OpenAsync(configuration.Model.Artifact, true, deadline.Token).ConfigureAwait(false);
            directory = Path.Combine(root, "session-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(directory);
            var environment = new Dictionary<string, string>
            {
                ["SystemRoot"] = Environment.GetFolderPath(Environment.SpecialFolder.Windows),
                ["TEMP"] = directory, ["TMP"] = directory
            };
            foreach (string name in new[] { "LLAMA_CACHE", "HF_HOME", "XDG_CACHE_HOME", "LOCALAPPDATA", "APPDATA" })
            {
                string cache = Path.Combine(directory, name);
                Directory.CreateDirectory(cache);
                environment[name] = cache;
            }
            static string Number(int value) => value.ToString(CultureInfo.InvariantCulture);
            string[] arguments = ["--model", Path.GetFullPath(configuration.Model.Artifact.Path), "--offline", "--device", "none",
                "--gpu-layers", "0", "--ctx-size", Number(configuration.Context.Tokens), "--threads", Number(configuration.Cpu.Threads),
                "--threads-batch", Number(configuration.Cpu.BatchThreads), "--parallel", "1", "--no-webui", "--no-warmup",
                "--fit", "off", "--no-context-shift", "--batch-size", "128", "--ubatch-size", "128", "--timeout", "2147483"];
            // Fixed batch sizes are execution granularity, not model capacity or host resource budgets.
            endpoint = await _launcher.StartAsync(new(runtime.Executable.Path, runtime.Executable.Sha256, arguments, directory, environment),
                new(StartupTimeout: startupTimeout, RequestTimeout: TimeSpan.FromMilliseconds(int.MaxValue), MaximumResponseBytes: 4 * 1024 * 1024), deadline.Token).ConfigureAwait(false);
            if (endpoint is not IManagedLocalSession managed) throw new AdapterFault(InferenceFailureCode.UnsupportedCapability);
            session = new(runtime, configuration, managed, executable, model, directory, () => ModelSlot.Release());
            endpoint = null; executable = null; model = null; directory = null;
            await session.InitialiseAsync(deadline.Token).ConfigureAwait(false);
            deadline.Token.ThrowIfCancellationRequested();
            session.ObserveExit();
            return InferenceOutcome<IInferenceSession>.Success(session);
        }
        catch (Exception error)
        {
            bool cleaned = Classify(error) != InferenceFailureCode.CleanupFailed;
            if (session is not null) cleaned = (await session.InvalidateAsync().ConfigureAwait(false)) == CleanupOutcome.Completed;
            else
            {
                try { if (endpoint is not null) await endpoint.DisposeAsync().ConfigureAwait(false); } catch { cleaned = false; }
                try { executable?.Dispose(); model?.Dispose(); } catch { cleaned = false; }
                // Never recursively delete runtime-created data. The directory is dedicated to this session.
                try
                {
                    if (directory is not null)
                    {
                        foreach (string cache in new[] { "LLAMA_CACHE", "HF_HOME", "XDG_CACHE_HOME", "LOCALAPPDATA", "APPDATA" })
                            Directory.Delete(Path.Combine(directory, cache), recursive: false);
                        Directory.Delete(directory, recursive: false);
                    }
                }
                catch (IOException) { /* Empty cache directories remain; not an ownership/credential failure. */ }
                catch { cleaned = false; }
                if (cleaned) ModelSlot.Release(); // Uncertain cleanup deliberately retains the single-model gate.
            }
            var code = cancellationToken.IsCancellationRequested ? InferenceFailureCode.Cancelled : deadline.IsCancellationRequested
                ? InferenceFailureCode.DeadlineExceeded : Classify(error);
            return Failed(code, cleaned ? CleanupOutcome.Completed : CleanupOutcome.Failed);
        }
    }

    internal static InferenceFailureCode Classify(Exception error) => error switch
    {
        AdapterFault fault => fault.Code,
        ArgumentException => InferenceFailureCode.InvalidConfiguration,
        EndpointSecurityException { Stage: "startup-timeout" or "request-timeout" } => InferenceFailureCode.DeadlineExceeded,
        EndpointSecurityException { Stage: "owned-listener-missing" } => InferenceFailureCode.RuntimeExited,
        EndpointSecurityException endpoint when endpoint.Stage.StartsWith("stream-", StringComparison.Ordinal) || endpoint.Stage == "response-too-large" => InferenceFailureCode.InvalidRuntimeResponse,
        EndpointSecurityException { Stage: "startup-cleanup" or "owned-process-cleanup" or "credential-cleanup" } => InferenceFailureCode.CleanupFailed,
        EndpointSecurityException => InferenceFailureCode.TransportFailure,
        _ => InferenceFailureCode.InvalidRuntimeResponse
    };
    private static InferenceOutcome<IInferenceSession> Failed(InferenceFailureCode code, CleanupOutcome cleanup) =>
        InferenceOutcome<IInferenceSession>.Failed(new(code, InferenceOperation.Load, cleanup));
}
