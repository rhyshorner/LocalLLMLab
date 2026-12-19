using System.Diagnostics;
using System.Security.Cryptography;
using System.Text.Json;
using LocalLLMLab.Application.Connectivity;
using LocalLLMLab.Application.Inference;
using LocalLLMLab.Application.Processes;
using LocalLLMLab.Core.Inference;
using LocalLLMLab.Infrastructure.Connectivity;
using LocalLLMLab.Infrastructure.Inference;

namespace LocalLLMLab.AdapterChecks;

internal static class Program
{
    private static int Checks;
    private static string Root = "", Repository = "";
    private static RuntimeIdentity Runtime = null!;
    private static ModelLoadConfiguration Configuration = null!;
    private static readonly ProcessShutdownOptions Stop = new(TimeSpan.Zero, TimeSpan.FromSeconds(5));
    private static void Check(bool condition, string label)
    { if (!condition) throw new InvalidOperationException(label); Checks++; }
    private static GenerationRequest Request(int limit = 4, TimeSpan? timeout = null, uint? seed = 42) =>
        new([new(ConversationRole.System, "Answer briefly."), new(ConversationRole.User, "Count upwards from one.")], new(limit),
            new(0.2, 0.9, 40, 0.05, seed), timeout ?? TimeSpan.FromSeconds(10));
    private static async Task<IInferenceSession> Load(Fixture fixture)
    {
        var result = await new LlamaServerRuntime(Root, fixture).LoadAsync(Runtime, Configuration, TimeSpan.FromSeconds(5));
        Check(result.Succeeded, "fixture-load-" + result.Failure?.Code);
        return result.Value!;
    }
    private static void Failed<T>(InferenceOutcome<T> result, InferenceFailureCode code) where T : class
    {
        Check(!result.Succeeded && result.Failure?.Code == code, "failure-classification-" + result.Failure?.Code);
        Check(!result.ToString().Contains("PRIVATE_MARKER") && !result.ToString().Contains(Root), "private-failure");
    }

    private static async Task Synthetic()
    {
        var fixture = new Fixture();
        var owner = new LlamaServerRuntime(Root, fixture);
        var loaded = await owner.LoadAsync(Runtime, Configuration, TimeSpan.FromSeconds(5));
        Check(loaded.Succeeded, "initial-load");
        await using (var session = loaded.Value!)
        {
            var arguments = fixture.Launch!.Arguments;
            Check(arguments.Contains("--offline") && arguments.Contains("--no-context-shift") && !arguments.Contains("--predict"), "launch-policy");
            Check(arguments[4] == "none" && arguments[6] == "0" && arguments[10] == "2" && arguments[12] == "3", "cpu-translation");
            Check(fixture.Launch.Environment.Keys.All(k => !k.StartsWith("LLAMA_ARG_")) && !fixture.Launch.Environment.ContainsKey("PATH"), "controlled-environment");
            Check(fixture.Options!.StartupTimeout == TimeSpan.FromSeconds(5), "startup-deadline");
            Check(session.ObservedContext?.Tokens == 64 && session.State == RuntimeSessionState.Ready, "ready-observed-context");
            Check(session.Capabilities[RuntimeCapability.Tokenisation] == CapabilityAvailability.Available &&
                session.Capabilities[RuntimeCapability.Streaming] == CapabilityAvailability.Unverified, "capability-evidence");
            Failed(await owner.LoadAsync(Runtime, Configuration, TimeSpan.FromSeconds(1)), InferenceFailureCode.SessionBusy);
            Failed(await new LlamaServerRuntime(Root).LoadAsync(Runtime, Configuration, TimeSpan.FromSeconds(1)), InferenceFailureCode.SessionBusy);
            try { using var write = new FileStream(Configuration.Model.Artifact.Path, FileMode.Open, FileAccess.Write, FileShare.ReadWrite); throw new InvalidOperationException("model-write-pin"); }
            catch (IOException) { Checks++; }
            var generated = await session.GenerateAsync(Request());
            Check(generated.Succeeded && generated.Value!.Content == "PRIVATE_MARKER" && generated.Value.ObservedOutputTokens == 2 && generated.Value.ObservedPromptTokens == 8, "typed-success");
            Check(!generated.ToString().Contains("PRIVATE_MARKER"), "private-success");
            using var body = JsonDocument.Parse(fixture.Requests.Last().JsonBody!);
            Check(body.RootElement.GetProperty("prompt").EnumerateArray().Select(t => t.GetInt32()).SequenceEqual(Enumerable.Range(10, 8)), "same-token-prompt");
            Check(body.RootElement.GetProperty("n_predict").GetInt32() == 4 && !body.RootElement.TryGetProperty("max_tokens", out _), "sole-request-limit");
            Check(!body.RootElement.GetProperty("stream").GetBoolean() && body.RootElement.GetProperty("seed").GetUInt32() == 42, "generation-settings");
            fixture.PromptCount = 61;
            int before = fixture.Requests.Count(r => r.Path == "/completion");
            Failed(await session.GenerateAsync(Request()), InferenceFailureCode.ContextCapacityExceeded);
            Check(fixture.Requests.Count(r => r.Path == "/completion") == before && session.State == RuntimeSessionState.Ready, "admission-before-generation");
            fixture.PromptCount = 60;
            Check((await session.GenerateAsync(Request())).Succeeded, "exact-reservation-boundary");
            fixture.PromptCount = 8;
            Failed(await session.GenerateAsync(Request(timeout: TimeSpan.FromDays(30))), InferenceFailureCode.InvalidConfiguration);
            Failed(await session.GenerateAsync(Request(seed: uint.MaxValue)), InferenceFailureCode.UnsupportedCapability);
            Failed(await session.GenerateAsync(new(Request().Messages, new(4), new(double.MaxValue, 1, 0, 0), TimeSpan.FromSeconds(1))), InferenceFailureCode.UnsupportedCapability);
            Check((await session.GenerateAsync(Request(seed: null))).Succeeded, "explicit-random-seed");
            var stopped = await Task.WhenAll(session.StopAsync(Stop), session.StopAsync(Stop), session.DisposeAsync().AsTask().ContinueWith(_ => InferenceOutcome<ProcessShutdownResult>.Success(new(0, true))));
            Check(stopped.All(r => r.Succeeded) && fixture.Stops == 1 && fixture.Disposals == 1 && session.State == RuntimeSessionState.Stopped, "concurrent-stop-dispose");
            Failed(await session.GenerateAsync(Request()), InferenceFailureCode.InvalidSessionState);
        }
        foreach (var mode in new[] { "transport", "bad-json", "truncated", "excess", "prompt-mismatch", "bad-stop" })
        {
            var broken = new Fixture { Mode = mode };
            await using var session = await Load(broken);
            var outcome = await session.GenerateAsync(Request());
            Failed(outcome, mode == "transport" ? InferenceFailureCode.TransportFailure : InferenceFailureCode.InvalidRuntimeResponse);
            Check(outcome.Failure!.Cleanup == CleanupOutcome.Completed && session.State == RuntimeSessionState.Faulted && broken.Disposals == 1, "fault-invalidation");
        }
        foreach (bool timeout in new[] { false, true })
        {
            var waiting = new Fixture { Mode = "wait" };
            await using var session = await Load(waiting);
            using var cancellation = new CancellationTokenSource();
            var active = session.GenerateAsync(Request(timeout: TimeSpan.FromMilliseconds(timeout ? 100 : 5000)), cancellation.Token);
            await waiting.Started.Task.WaitAsync(TimeSpan.FromSeconds(2));
            Failed(await session.GenerateAsync(Request()), InferenceFailureCode.SessionBusy);
            if (!timeout) cancellation.Cancel();
            var outcome = await active.WaitAsync(TimeSpan.FromSeconds(3));
            Failed(outcome, timeout ? InferenceFailureCode.DeadlineExceeded : InferenceFailureCode.Cancelled);
            Check(outcome.Failure!.Cleanup == CleanupOutcome.Completed && waiting.Stops == 1 && waiting.Disposals == 1, "bounded-cancel-cleanup");
            Failed(await session.GenerateAsync(Request()), InferenceFailureCode.InvalidSessionState);
        }
        var exited = new Fixture { Mode = "exit" };
        await using (var session = await Load(exited))
        {
            var outcome = await session.GenerateAsync(Request());
            Check(!outcome.Succeeded && outcome.Failure!.Cleanup == CleanupOutcome.Completed && session.State == RuntimeSessionState.Faulted, "runtime-exit-cleanup");
        }
        var stopping = new Fixture { Mode = "wait" };
        await using (var session = await Load(stopping))
        {
            var active = session.GenerateAsync(Request());
            await stopping.Started.Task;
            await Task.WhenAll(session.StopAsync(Stop), session.DisposeAsync().AsTask());
            Check(!(await active).Succeeded && stopping.Disposals == 1, "stop-active-generation");
        }
        var idleExit = new Fixture();
        await using (var session = await Load(idleExit))
        {
            idleExit.Exit.TrySetResult(1);
            for (int i = 0; i < 100 && idleExit.Disposals == 0; i++) await Task.Delay(10);
            Check(session.State == RuntimeSessionState.Faulted && idleExit.Disposals == 1, "idle-exit-monitor");
        }
        foreach (string mode in new[] { "build", "startup" })
        {
            var rejected = new Fixture { Mode = mode };
            Failed(await new LlamaServerRuntime(Root, rejected).LoadAsync(Runtime, Configuration, TimeSpan.FromSeconds(5)),
                mode == "build" ? InferenceFailureCode.UnsupportedCapability : InferenceFailureCode.TransportFailure);
            Check(mode == "startup" || rejected.Disposals == 1, "startup-cleanup");
        }
        var mismatch = new Fixture { ObservedContext = 32 };
        Failed(await new LlamaServerRuntime(Root, mismatch).LoadAsync(Runtime, Configuration, TimeSpan.FromSeconds(5)), InferenceFailureCode.InvalidConfiguration);
        var startupWait = new Fixture { BeforeStart = token => Task.Delay(Timeout.Infinite, token) };
        Failed(await new LlamaServerRuntime(Root, startupWait).LoadAsync(Runtime, Configuration, TimeSpan.FromMilliseconds(50)), InferenceFailureCode.DeadlineExceeded);
        var invalid = new Fixture();
        var adapter = new LlamaServerRuntime(Root, invalid);
        Failed(await adapter.LoadAsync(Runtime, Configuration, TimeSpan.FromDays(30)), InferenceFailureCode.InvalidConfiguration);
        using (var cancelled = new CancellationTokenSource())
        {
            cancelled.Cancel();
            Failed(await adapter.LoadAsync(Runtime, Configuration, TimeSpan.FromSeconds(1), cancelled.Token), InferenceFailureCode.Cancelled);
        }
        var incorrect = new ModelLoadConfiguration(new(new(Configuration.Model.Artifact.Path, new string('0', 64))), Configuration.Context, Configuration.Cpu);
        Failed(await adapter.LoadAsync(Runtime, incorrect, TimeSpan.FromSeconds(1)), InferenceFailureCode.ArtifactIntegrity);
        var absent = new ModelLoadConfiguration(new(new(Path.Combine(Root, "absent.gguf"), new string('0', 64))), Configuration.Context, Configuration.Cpu);
        Failed(await adapter.LoadAsync(Runtime, absent, TimeSpan.FromSeconds(1)), InferenceFailureCode.ArtifactUnavailable);
        Check(invalid.Launch is null, "invalid-before-launch");
        Console.WriteLine($"PASS synthetic adapter checks: {Checks} assertions.");
    }

    private sealed class RecordingLauncher : IProtectedLocalProcessLauncher
    {
        internal IManagedLocalSession? Endpoint;
        internal string? Credential;
        internal TaskCompletionSource Generating = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public async Task<IProtectedLocalSession> StartAsync(ProcessLaunchRequest runtime, LocalEndpointOptions? options = null, CancellationToken cancellationToken = default)
        {
            var endpoint = (ProtectedLocalSession)await new WindowsLoopbackLauncher().StartAsync(runtime, options, cancellationToken);
            Endpoint = endpoint; Credential = endpoint.CredentialFilePath;
            return new RecordingSession(endpoint, Generating);
        }
    }

    private sealed class RecordingSession(IManagedLocalSession inner, TaskCompletionSource generating) : IManagedLocalSession
    {
        public int ProcessId => inner.ProcessId;
        public int Port => inner.Port;
        public Task<LocalReply> SendAsync(LocalRequest request, CancellationToken cancellationToken = default)
        {
            var reply = inner.SendAsync(request, cancellationToken);
            if (request.Path == "/completion") generating.TrySetResult();
            return reply;
        }
        public Task<int> WaitForExitAsync(CancellationToken cancellationToken = default) => inner.WaitForExitAsync(cancellationToken);
        public IAsyncEnumerable<string> StreamAsync(LocalRequest request, CancellationToken cancellationToken = default) => inner.StreamAsync(request, cancellationToken);
        public Task<ProcessShutdownResult> ShutdownAsync(ProcessShutdownOptions options, CancellationToken cancellationToken = default) => inner.ShutdownAsync(options, cancellationToken);
        public ValueTask DisposeAsync() => inner.DisposeAsync();
    }

    private static void VerifyCleanup(RecordingLauncher launcher)
    {
        int pid = launcher.Endpoint!.ProcessId, port = launcher.Endpoint.Port;
        Check(!WindowsTcpOwnership.Snapshot().Any(r => r.State == 2 && r.Port == port && r.ProcessId == pid), "pinned-listener-cleanup");
        Check(!File.Exists(launcher.Credential), "pinned-credential-cleanup");
        try { using var process = Process.GetProcessById(pid); Check(process.HasExited, "pinned-process-cleanup"); }
        catch (ArgumentException) { Checks++; }
    }

    private static async Task Integration()
    {
        string executable = Path.Combine(Repository, "runtimes", "llama.cpp-b12858", "llama-server.exe");
        string model = Path.Combine(Repository, "models", "qwen2.5-0.5b-instruct-q4_k_m.gguf");
        var runtime = new RuntimeIdentity(new(executable, "aee31eb6860c9a12a98b72f35a579001581db513c94db13f8b1e29cb91b12801"));
        var configuration = new ModelLoadConfiguration(new(new(model, "74a4da8c9fdbcd15bd1f6d01d621410d31c6fc00986f5eb687824e7b93d7a9db")), new(1024), new(2, 2));
        var launcher = new RecordingLauncher();
        var adapter = new LlamaServerRuntime(Root, launcher);
        var loaded = await adapter.LoadAsync(runtime, configuration, TimeSpan.FromSeconds(45));
        Check(loaded.Succeeded, "pinned-load-" + loaded.Failure?.Code);
        await using (var session = loaded.Value!)
        {
            using var offline = new ConnectivityPolicy(); offline.SetOffline(true);
            foreach (int limit in new[] { 4, 8 })
            {
                var result = await session.GenerateAsync(Request(limit));
                Check(result.Succeeded, "pinned-generate-" + result.Failure?.Code);
                Check(result.Value!.ObservedOutputTokens is >= 0 && result.Value.ObservedOutputTokens <= limit, "pinned-output-bound");
                Console.WriteLine($"OBSERVED pinned generation: requested limit={limit}; prompt tokens={result.Value.ObservedPromptTokens}; output tokens={result.Value.ObservedOutputTokens}; termination={result.Value.TerminationReason}.");
            }
            var stopped = await session.StopAsync(Stop);
            Check(stopped.Succeeded, "pinned-stop");
            Console.WriteLine($"OBSERVED pinned stop: exit={stopped.Value!.ExitCode}; forced={stopped.Value.Forced}.");
        }
        VerifyCleanup(launcher);
        using (var unlocked = new FileStream(model, FileMode.Open, FileAccess.Read, FileShare.None)) { Checks++; }
        Console.WriteLine("PASS pinned typed load/generate/stop; owned process, listener, credential and artifact pins released.");
        var cancellationLauncher = new RecordingLauncher();
        var second = await new LlamaServerRuntime(Root, cancellationLauncher).LoadAsync(runtime, configuration, TimeSpan.FromSeconds(45));
        Check(second.Succeeded, "pinned-reload");
        await using (var session = second.Value!)
        {
            using var cancellation = new CancellationTokenSource();
            var active = session.GenerateAsync(Request(128), cancellation.Token);
            await cancellationLauncher.Generating.Task.WaitAsync(TimeSpan.FromSeconds(5));
            await Task.Delay(40);
            cancellation.Cancel();
            var outcome = await active.WaitAsync(TimeSpan.FromSeconds(12));
            Failed(outcome, InferenceFailureCode.Cancelled);
            Check(outcome.Failure!.Cleanup == CleanupOutcome.Completed && session.State == RuntimeSessionState.Faulted, "pinned-cancellation-invalidation");
            Failed(await session.GenerateAsync(Request()), InferenceFailureCode.InvalidSessionState);
        }
        VerifyCleanup(cancellationLauncher);
        Console.WriteLine("PASS pinned in-flight cancellation invalidates and terminates owned session; process/listener/credential cleanup verified.");
    }

    private static async Task CleanupFailure()
    {
        var fixture = new Fixture { Mode = "cleanup" };
        var session = await Load(fixture);
        var stopped = await session.StopAsync(Stop);
        Failed(stopped, InferenceFailureCode.CleanupFailed);
        Check(stopped.Failure!.Cleanup == CleanupOutcome.Failed && session.State == RuntimeSessionState.Faulted, "cleanup-failure-visible");
        try { await session.DisposeAsync(); throw new InvalidOperationException("cleanup-failure-silenced"); }
        catch (InvalidOperationException error) when (error.Message == "Managed inference cleanup failed.") { Checks++; }
        Failed(await new LlamaServerRuntime(Root, new Fixture()).LoadAsync(Runtime, Configuration, TimeSpan.FromSeconds(1)), InferenceFailureCode.SessionBusy);
        Console.WriteLine("PASS uncertain cleanup retains single-model gate (synthetic failure; no native process).");
    }

    public static async Task<int> Main(string[] args)
    {
        Repository = Path.GetFullPath(args[0]);
        Root = Path.Combine(Repository, "temp", "adapter-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(Root);
        string executable = Path.Combine(Root, "llama-server.exe"), model = Path.Combine(Root, "fixture.gguf");
        File.WriteAllBytes(executable, "fixture executable bytes"u8.ToArray());
        File.WriteAllBytes(model, "GGUF fixture model bytes"u8.ToArray());
        Runtime = new(new(executable, Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(executable)))));
        Configuration = new(new(new(model, Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(model))))), new(64), new(2, 3));
        try
        {
            await Synthetic();
            if (args.Contains("--runtime")) await Integration();
            await CleanupFailure();
            Check(!Directory.EnumerateFiles(Root, "*.key", SearchOption.AllDirectories).Any(), "all-credentials-cleaned");
            Console.WriteLine($"PASS total: {Checks} assertions.");
            return 0;
        }
        catch (Exception error)
        {
            Console.WriteLine(error is InvalidOperationException ? "FAIL " + error.Message : "FAIL check exception type=" + error.GetType().Name);
            return 1;
        }
    }
}
