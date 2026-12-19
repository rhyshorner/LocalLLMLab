using System.Diagnostics;
using System.Runtime.CompilerServices;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using LocalLLMLab.Application.Connectivity;
using LocalLLMLab.Application.Inference;
using LocalLLMLab.Application.Processes;
using LocalLLMLab.Core.Inference;
using LocalLLMLab.Infrastructure.Connectivity;
using LocalLLMLab.Infrastructure.Inference;
using Fixture = LocalLLMLab.AdapterChecks.Fixture;

namespace LocalLLMLab.StreamingChecks;

internal static class Program
{
    private static int Checks, Produced;
    private static string Repository = "", Root = "", Hash = "", Step = "parser";
    private static RuntimeIdentity Runtime = null!;
    private static ModelLoadConfiguration Configuration = null!;
    private static readonly ProcessShutdownOptions Stop = new(TimeSpan.Zero, TimeSpan.FromSeconds(5));
    private static void Check(bool condition, string label)
    { if (!condition) throw new InvalidOperationException(label); Checks++; }
    private static GenerationRequest Request(TimeSpan? timeout = null, int limit = 4) => new(
        [new(ConversationRole.User, "Count upwards from one, separated by commas.")], new(limit),
        new(0.2, 0.9, 40, 0.05, 42), timeout ?? TimeSpan.FromSeconds(10));

    private sealed class Fragmented(byte[] bytes, int fragment = 1) : MemoryStream(bytes)
    {
        public override ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default) =>
            base.ReadAsync(buffer[..Math.Min(fragment, buffer.Length)], cancellationToken);
    }
    private static async Task<List<string>> Parse(byte[] bytes, int maximum = 4 * 1024 * 1024)
    {
        using var stream = new Fragmented(bytes);
        var data = new List<string>();
        await foreach (string item in BoundedSseReader.ReadAsync(stream, maximum, "SECRET_CREDENTIAL")) data.Add(item);
        return data;
    }
    private static async Task ParserRejected(byte[] bytes, string stage, int maximum = 4 * 1024 * 1024)
    {
        try { await Parse(bytes, maximum); throw new InvalidOperationException("parser-accepted-invalid"); }
        catch (EndpointSecurityException error)
        {
            Check(error.Stage == stage, "parser-stage-" + error.Stage);
            Check(!error.ToString().Contains("PRIVATE_MARKER") && !error.ToString().Contains("SECRET_CREDENTIAL"), "parser-private-failure");
        }
    }
    private static async Task ParserChecks()
    {
        Check(!new GenerationStreamEvent.Text("PRIVATE_MARKER").ToString().Contains("PRIVATE_MARKER"), "private-text-format");
        var parsed = await Parse(Encoding.UTF8.GetBytes(": keepalive\r\n\r\ndata: é😀\r\ndata: more\r\n\r\ndata: last\n\n"));
        Check(parsed.SequenceEqual(new[] { "é😀\nmore", "last" }), "fragmented-utf8-and-sse");
        await ParserRejected(Encoding.UTF8.GetBytes("data: PRIVATE_MARKER\n"), "stream-truncated-event");
        await ParserRejected(Encoding.UTF8.GetBytes("data: PRIVATE_MARKER"), "stream-truncated-event");
        await ParserRejected([.. "data: "u8, 0xff, 0x0a, 0x0a], "stream-invalid-utf8");
        await ParserRejected(Encoding.UTF8.GetBytes("event: unexpected\n\n"), "stream-unexpected-field");
        await ParserRejected(Encoding.UTF8.GetBytes("data: SECRET_CREDENTIAL\n\n"), "credential-in-response");
        await ParserRejected(Encoding.UTF8.GetBytes("data: " + new string('x', 65536) + "\n\n"), "stream-event-too-large");
        await ParserRejected(Encoding.UTF8.GetBytes(string.Concat(Enumerable.Repeat(": comment\n\n", 100))), "response-too-large", 100);
        Console.WriteLine("PASS bounded SSE parser, fragmented UTF-8/framing, strict decoding, credential redaction and byte limits.");
    }

    private static async IAsyncEnumerable<string> Events(Fixture fixture, string mode, LocalRequest request,
        [EnumeratorCancellation] CancellationToken token)
    {
        using var body = JsonDocument.Parse(request.JsonBody!);
        Check(body.RootElement.GetProperty("stream").GetBoolean() && body.RootElement.GetProperty("n_predict").GetInt32() > 0, "stream-bound-translation");
        Check(body.RootElement.GetProperty("prompt").EnumerateArray().Select(t => t.GetInt32()).SequenceEqual(Enumerable.Range(10, fixture.PromptCount)), "stream-exact-prompt");
        foreach (string chunk in new[] { "PRIVATE_", "MARKER", "é😀" })
        {
            Interlocked.Increment(ref Produced);
            yield return JsonSerializer.Serialize(new { content = chunk, stop = false });
            if (mode == "exit") fixture.Exit.TrySetResult(1);
            if (mode is "wait" or "exit") await Task.Delay(Timeout.Infinite, token);
        }
        if (mode == "missing") yield break;
        if (mode == "malformed") { yield return "PRIVATE_MARKER"; yield break; }
        if (mode == "done-only") { yield return "[DONE]"; yield break; }
        var terminal = JsonNode.Parse((await fixture.SendAsync(request, token)).Content)!;
        terminal["content"] = "";
        if (mode == "count") terminal["tokens_predicted"] = 100;
        if (mode == "settings") terminal["generation_settings"]!["top_k"] = 9;
        yield return terminal.ToJsonString();
        if (mode == "duplicate") yield return terminal.ToJsonString();
    }

    private static async Task<(IInferenceSession Session, Fixture Fixture)> Load(string mode = "ok", int prompt = 8)
    {
        var fixture = new Fixture { PromptCount = prompt };
        fixture.Streaming = (request, token) => Events(fixture, mode, request, token);
        var loaded = await new LlamaServerRuntime(Root, fixture).LoadAsync(Runtime, Configuration, TimeSpan.FromSeconds(5));
        Check(loaded.Succeeded, "stream-fixture-load");
        return (loaded.Value!, fixture);
    }
    private static async Task<GenerationStreamEvent.Terminal> Drain(IAsyncEnumerable<GenerationStreamEvent> stream)
    {
        GenerationStreamEvent.Terminal? terminal = null;
        await foreach (var item in stream)
        {
            Check(terminal is null, "event-after-terminal");
            Check(!item.ToString()!.Contains("PRIVATE_MARKER"), "stream-private-format");
            if (item is GenerationStreamEvent.Terminal end) terminal = end;
        }
        Check(terminal is not null, "terminal-required");
        return terminal!;
    }
    private static void Failure(GenerationStreamEvent.Terminal terminal, InferenceFailureCode code, bool cleaned = true)
    {
        Check(!terminal.Outcome.Succeeded && terminal.Outcome.Failure!.Code == code, "stream-failure-" + terminal.Outcome.Failure?.Code);
        if (cleaned) Check(terminal.Outcome.Failure!.Cleanup == CleanupOutcome.Completed, "stream-failure-cleanup");
    }

    private static async Task AdapterChecks()
    {
        var good = await Load();
        await using (var session = good.Session)
        {
            var parts = new List<string>();
            GenerationResult? result = null;
            await foreach (var item in session.GenerateStreamingAsync(Request()))
            {
                if (item is GenerationStreamEvent.Text text) parts.Add(text.Content);
                else result = ((GenerationStreamEvent.Terminal)item).Outcome.Value;
            }
            Check(result is not null && result.Content == string.Concat(parts) && result.Content == "PRIVATE_MARKERé😀", "reconstructed-stream-text");
            Check(parts.Count == 3 && result!.ObservedOutputTokens == 2, "chunks-are-not-tokens");
            Check(result!.ObservedPromptTokens == 8 && session.State == RuntimeSessionState.Ready, "terminal-counts-and-ready");
            Check(session.Capabilities[RuntimeCapability.Streaming] == CapabilityAvailability.Available, "observed-stream-capability");
            Check((await session.GenerateAsync(Request())).Succeeded, "nonstream-after-stream");
            await using var delivery = session.GenerateStreamingAsync(Request()).GetAsyncEnumerator();
            for (int i = 0; i < 3; i++) Check(await delivery.MoveNextAsync() && delivery.Current is GenerationStreamEvent.Text, "pending-delivery-text");
            await Task.Delay(20);
            Check(session.State == RuntimeSessionState.Generating && (await session.GenerateAsync(Request())).Failure?.Code == InferenceFailureCode.SessionBusy, "pending-terminal-blocks-overlap");
            Check(await delivery.MoveNextAsync() && delivery.Current is GenerationStreamEvent.Terminal end && end.Outcome.Succeeded, "pending-terminal-completes");
            Check(session.State == RuntimeSessionState.Ready, "delivery-releases-scheduler");
        }
        var admission = await Load(prompt: 61);
        await using (var session = admission.Session)
        {
            Failure(await Drain(session.GenerateStreamingAsync(Request())), InferenceFailureCode.ContextCapacityExceeded, false);
            Check(session.State == RuntimeSessionState.Ready, "stream-admission-keeps-ready");
        }
        foreach (string mode in new[] { "missing", "malformed", "done-only", "count", "settings", "duplicate" })
        {
            var loaded = await Load(mode);
            await using var session = loaded.Session;
            Failure(await Drain(session.GenerateStreamingAsync(Request())), InferenceFailureCode.InvalidRuntimeResponse);
            Check(session.State == RuntimeSessionState.Faulted && loaded.Fixture.Stops == 1 && loaded.Fixture.Disposals == 1, "bad-stream-invalidates");
        }
        var busy = await Load("wait");
        await using (var session = busy.Session)
        {
            using var cancel = new CancellationTokenSource();
            await using var enumerator = session.GenerateStreamingAsync(Request(), cancel.Token).GetAsyncEnumerator();
            Check(await enumerator.MoveNextAsync() && enumerator.Current is GenerationStreamEvent.Text, "incremental-before-terminal");
            Check((await session.GenerateAsync(Request())).Failure?.Code == InferenceFailureCode.SessionBusy, "stream-blocks-nonstream");
            Failure(await Drain(session.GenerateStreamingAsync(Request())), InferenceFailureCode.SessionBusy, false);
            cancel.Cancel();
            Check(await enumerator.MoveNextAsync(), "cancel-terminal-present");
            Failure((GenerationStreamEvent.Terminal)enumerator.Current, InferenceFailureCode.Cancelled);
            Check(!await enumerator.MoveNextAsync(), "cancel-stream-ends");
        }
        var abandoned = await Load("wait");
        await using (var session = abandoned.Session)
        {
            var enumerator = session.GenerateStreamingAsync(Request()).GetAsyncEnumerator();
            Check(await enumerator.MoveNextAsync(), "early-dispose-first-text");
            await enumerator.DisposeAsync();
            Check(session.State == RuntimeSessionState.Faulted && abandoned.Fixture.Disposals == 1, "early-dispose-cleanup");
        }
        var slow = await Load();
        await using (var session = slow.Session)
        {
            Produced = 0;
            await using var enumerator = session.GenerateStreamingAsync(Request(TimeSpan.FromMilliseconds(200))).GetAsyncEnumerator();
            Check(await enumerator.MoveNextAsync(), "slow-first-chunk");
            await Task.Delay(350);
            Check(Produced <= 3, "bounded-prefetch");
            Check(session.State == RuntimeSessionState.Faulted && slow.Fixture.Disposals == 1, "paused-consumer-deadline-cleanup");
            GenerationStreamEvent.Terminal? terminal = null;
            while (await enumerator.MoveNextAsync()) if (enumerator.Current is GenerationStreamEvent.Terminal end) terminal = end;
            Failure(terminal!, InferenceFailureCode.DeadlineExceeded);
        }
        var precancel = await Load();
        await using (var session = precancel.Session)
        {
            using var cancel = new CancellationTokenSource(); cancel.Cancel();
            Failure(await Drain(session.GenerateStreamingAsync(Request(), cancel.Token)), InferenceFailureCode.Cancelled);
        }
        var exiting = await Load("exit");
        await using (var session = exiting.Session)
        {
            var terminal = await Drain(session.GenerateStreamingAsync(Request()));
            Check(!terminal.Outcome.Succeeded && terminal.Outcome.Failure!.Cleanup == CleanupOutcome.Completed && session.State == RuntimeSessionState.Faulted, "stream-runtime-exit");
        }
        var concurrent = await Load("wait");
        await using (var session = concurrent.Session)
        {
            await using var enumerator = session.GenerateStreamingAsync(Request()).GetAsyncEnumerator();
            Check(await enumerator.MoveNextAsync(), "concurrent-first-chunk");
            await Task.WhenAll(session.StopAsync(Stop), session.DisposeAsync().AsTask());
            Check(await enumerator.MoveNextAsync(), "concurrent-terminal");
            Check(!((GenerationStreamEvent.Terminal)enumerator.Current).Outcome.Succeeded && concurrent.Fixture.Disposals == 1, "concurrent-stop-cleanup");
        }
        var nonstream = await Load();
        nonstream.Fixture.Mode = "wait";
        await using (var session = nonstream.Session)
        {
            using var cancel = new CancellationTokenSource();
            var active = session.GenerateAsync(Request(), cancel.Token);
            await nonstream.Fixture.Started.Task;
            Failure(await Drain(session.GenerateStreamingAsync(Request())), InferenceFailureCode.SessionBusy, false);
            cancel.Cancel(); await active;
        }
        Console.WriteLine("PASS streaming adapter admission, terminal validation, scheduling, backpressure, cancellation/disposal, exit and concurrent stop.");
    }

    private static async Task TransportChecks()
    {
        var environment = new Dictionary<string, string> { ["SystemRoot"] = Environment.GetFolderPath(Environment.SpecialFolder.Windows) };
        foreach (string mode in new[] { "stream-ok", "stream-secret", "stream-truncated", "stream-event-limit", "stream-total-limit", "stream-type", "stream-wait" })
        {
            Step = mode;
            string directory = Path.Combine(Root, mode); Directory.CreateDirectory(directory);
            var request = new ProcessLaunchRequest(Environment.ProcessPath!, Hash, ["fixture", mode], directory, environment);
            var endpoint = (ProtectedLocalSession)await new WindowsLoopbackLauncher().StartAsync(request,
                new(StartupTimeout: TimeSpan.FromSeconds(5), RequestTimeout: TimeSpan.FromSeconds(5), MaximumResponseBytes: mode == "stream-total-limit" ? 512 : 4 * 1024 * 1024));
            string credential = endpoint.CredentialFilePath;
            int port = endpoint.Port;
            try
            {
                var stream = endpoint.StreamAsync(new("/completion", LocalRequestMethod.Post, "{\"n_predict\":4,\"stream\":true}"));
                if (mode == "stream-wait")
                {
                    await using var enumerator = stream.GetAsyncEnumerator();
                    Check(await enumerator.MoveNextAsync(), "protected-first-event");
                    await Task.WhenAll(endpoint.DisposeAsync().AsTask(), endpoint.DisposeAsync().AsTask());
                }
                else
                {
                    try
                    {
                        int count = 0;
                        await foreach (string payload in stream) { count++; Check(payload.Contains("é😀"), "protected-utf8"); }
                        Check(mode == "stream-ok" && count == 1, "protected-stream-failure-required");
                    }
                    catch (EndpointSecurityException error)
                    {
                        string expected = mode switch
                        {
                            "stream-secret" => "credential-in-response", "stream-truncated" => "stream-truncated-event",
                            "stream-event-limit" => "stream-event-too-large", "stream-total-limit" => "response-too-large", "stream-type" => "stream-response-type",
                            _ => "unexpected"
                        };
                        Check(error.Stage == expected && !error.ToString().Contains(File.ReadAllText(credential).Trim()), "protected-stream-safe-failure-" + error.Stage);
                    }
                }
            }
            finally { await endpoint.DisposeAsync(); }
            Check(!File.Exists(credential) && !WindowsTcpOwnership.Snapshot().Any(row => row.State == 2 && row.Port == port), "protected-stream-cleanup");
        }
        Console.WriteLine("PASS real protected-process HTTP streaming fixtures, response limits and cleanup.");
    }

    private sealed class Capture : IProtectedLocalProcessLauncher
    {
        internal ProtectedLocalSession? Endpoint;
        public async Task<IProtectedLocalSession> StartAsync(ProcessLaunchRequest runtime, LocalEndpointOptions? options = null, CancellationToken cancellationToken = default) =>
            Endpoint = (ProtectedLocalSession)await new WindowsLoopbackLauncher().StartAsync(runtime, options, cancellationToken);
    }
    private static async Task Integration()
    {
        var runtime = new RuntimeIdentity(new(Path.Combine(Repository, "runtimes/llama.cpp-b12858/llama-server.exe"), "aee31eb6860c9a12a98b72f35a579001581db513c94db13f8b1e29cb91b12801"));
        var configuration = new ModelLoadConfiguration(new(new(Path.Combine(Repository, "models/qwen2.5-0.5b-instruct-q4_k_m.gguf"), "74a4da8c9fdbcd15bd1f6d01d621410d31c6fc00986f5eb687824e7b93d7a9db")), new(1024), new(2, 2));
        foreach (bool cancel in new[] { false, true })
        {
            var capture = new Capture();
            var loaded = await new LlamaServerRuntime(Root, capture).LoadAsync(runtime, configuration, TimeSpan.FromSeconds(45));
            Check(loaded.Succeeded, "pinned-stream-load");
            int pid = capture.Endpoint!.ProcessId, port = capture.Endpoint.Port;
            string credential = capture.Endpoint.CredentialFilePath;
            await using (var session = loaded.Value!)
            {
                var text = new StringBuilder();
                int chunks = 0;
                using var cancellation = new CancellationTokenSource();
                GenerationStreamEvent.Terminal? terminal = null;
                await foreach (var item in session.GenerateStreamingAsync(Request(limit: cancel ? 128 : 8), cancellation.Token))
                {
                    if (item is GenerationStreamEvent.Text part)
                    {
                        Check(terminal is null, "pinned-text-before-terminal");
                        chunks++; text.Append(part.Content);
                        if (cancel) cancellation.Cancel();
                    }
                    else terminal = (GenerationStreamEvent.Terminal)item;
                }
                Check(chunks > 0 && terminal is not null, "pinned-incremental-delivery");
                if (cancel)
                {
                    Failure(terminal!, InferenceFailureCode.Cancelled);
                    Check(session.State == RuntimeSessionState.Faulted, "pinned-stream-invalidation");
                }
                else
                {
                    Check(terminal!.Outcome.Succeeded, "pinned-stream-terminal-" + terminal.Outcome.Failure?.Code);
                    Check(terminal.Outcome.Value!.Content == text.ToString() && terminal.Outcome.Value.ObservedOutputTokens <= 8, "pinned-stream-reconstruction");
                    Console.WriteLine($"OBSERVED pinned stream: chunks={chunks}; prompt tokens={terminal.Outcome.Value.ObservedPromptTokens}; output tokens={terminal.Outcome.Value.ObservedOutputTokens}; termination={terminal.Outcome.Value.TerminationReason}.");
                    Check((await session.GenerateAsync(Request(limit: 2))).Succeeded, "pinned-preserved-nonstream");
                    Check((await session.StopAsync(Stop)).Succeeded, "pinned-stream-stop");
                }
            }
            Check(!File.Exists(credential) && !WindowsTcpOwnership.Snapshot().Any(row => row.State == 2 && row.Port == port && row.ProcessId == pid), "pinned-stream-resource-cleanup");
            try { using var process = Process.GetProcessById(pid); Check(process.HasExited, "pinned-stream-process-cleanup"); } catch (ArgumentException) { Checks++; }
            foreach (var artifact in new[] { runtime.Executable, configuration.Model.Artifact })
            { using var exclusive = new FileStream(artifact.Path, FileMode.Open, FileAccess.Read, FileShare.None); Checks++; }
        }
        Console.WriteLine("PASS pinned incremental completion, preserved non-streaming generation, separate cancellation and exact owned-resource cleanup.");
    }

    public static async Task<int> Main(string[] args)
    {
        if (args[0] == "fixture") return await LocalLLMLab.EndpointChecks.Fixture.Run(args);
        Repository = Path.GetFullPath(args[0]); Root = Path.Combine(Repository, "temp", "streaming-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(Root);
        string executable = Path.Combine(Root, "llama-server.exe"), model = Path.Combine(Root, "fixture.gguf");
        File.WriteAllBytes(executable, "fixture executable"u8.ToArray()); File.WriteAllBytes(model, "GGUF fixture"u8.ToArray());
        Runtime = new(new(executable, Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(executable)))));
        Configuration = new(new(new(model, Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(model))))), new(64), new(2, 2));
        Hash = Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(Environment.ProcessPath!)));
        try
        {
            await ParserChecks(); await AdapterChecks(); await TransportChecks();
            if (args.Contains("--runtime")) await Integration();
            // Last: uncertainty deliberately retains the static gate. This fixture owns no native process.
            var broken = await Load("wait");
            broken.Fixture.Mode = "cleanup";
            var abandoned = broken.Session.GenerateStreamingAsync(Request()).GetAsyncEnumerator();
            Check(await abandoned.MoveNextAsync(), "cleanup-failure-partial");
            try { await abandoned.DisposeAsync(); throw new InvalidOperationException("stream-disposal-silenced-cleanup-failure"); }
            catch (InvalidOperationException error) when (error.Message == "Managed inference cleanup failed.") { Checks++; }
            try { await broken.Session.DisposeAsync(); throw new InvalidOperationException("session-disposal-silenced-cleanup-failure"); }
            catch (InvalidOperationException error) when (error.Message == "Managed inference cleanup failed.") { Checks++; }
            var blocked = await new LlamaServerRuntime(Root, new Fixture()).LoadAsync(Runtime, Configuration, TimeSpan.FromSeconds(1));
            Check(blocked.Failure?.Code == InferenceFailureCode.SessionBusy, "stream-cleanup-failure-retains-gate");
            Check(!Directory.EnumerateFiles(Root, "*.key", SearchOption.AllDirectories).Any(), "all-streaming-credentials-cleaned");
            Console.WriteLine($"PASS streaming assertions: {Checks}.");
            return 0;
        }
        catch (Exception error)
        {
            Console.WriteLine(error switch
            {
                EndpointSecurityException endpoint => "FAIL " + Step + " endpoint-stage=" + endpoint.Stage,
                InvalidOperationException => "FAIL " + error.Message,
                _ => "FAIL " + Step + " exception type=" + error.GetType().Name
            });
            return 1;
        }
    }
}
