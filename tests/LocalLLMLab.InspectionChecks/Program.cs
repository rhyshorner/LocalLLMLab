using System.Diagnostics;
using System.Runtime.CompilerServices;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Nodes;
using LocalLLMLab.Application.Connectivity;
using LocalLLMLab.Application.Inference;
using LocalLLMLab.Application.Processes;
using LocalLLMLab.Core.Inference;
using LocalLLMLab.Infrastructure.Connectivity;
using LocalLLMLab.Infrastructure.Inference;
using Fixture = LocalLLMLab.AdapterChecks.Fixture;

namespace LocalLLMLab.InspectionChecks;

internal static class Program
{
    private static int Checks;
    private static string Root = "", Repository = "";
    private static RuntimeIdentity Runtime = null!;
    private static ModelLoadConfiguration Configuration = null!;
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(5);
    private static void Check(bool value, string label) { if (!value) throw new InvalidOperationException(label); Checks++; }
    private static void Reject(Action action)
    {
        try { action(); }
        catch (ArgumentException error) { Check(!error.ToString().Contains("PRIVATE_MARKER"), "safe-validation"); return; }
        throw new InvalidOperationException("Expected domain rejection.");
    }
    private static GenerationRequest Request(int output = 4) => new([new(ConversationRole.User, "Count upwards from one, separated by commas.")],
        new(output), new(0.2, 0.9, 40, 0.05, 42), Timeout);
    private static LocalReply Reply(object value) => new(200, JsonSerializer.Serialize(value));
    private static void Failed<T>(InferenceOutcome<T> outcome, InferenceFailureCode code, bool cleanup = false) where T : class
    {
        Check(outcome.Failure?.Code == code && !outcome.ToString().Contains("PRIVATE_MARKER"), "failure-" + outcome.Failure?.Code);
        if (cleanup) Check(outcome.Failure!.Cleanup == CleanupOutcome.Completed, "inspection-cleanup-completed");
    }
    private static async Task<(IInferenceSession Session, Fixture Fixture)> Load()
    {
        var fixture = new Fixture();
        fixture.ReplyOverride = (request, _) =>
        {
            if (request.Path == "/detokenize") return Task.FromResult<LocalReply?>(Reply(new { content = "PRIVATE_MARKER" }));
            if (request.Path == "/tokenize")
            {
                using var body = JsonDocument.Parse(request.JsonBody!);
                if (body.RootElement.GetProperty("with_pieces").GetBoolean())
                    return Task.FromResult<LocalReply?>(Reply(new { tokens = new[] { new { id = 10, piece = "PRIVATE_MARKER" }, new { id = 11, piece = "é" } } }));
            }
            return Task.FromResult<LocalReply?>(null);
        };
        fixture.CompletionTransform = (request, reply) =>
        {
            using var body = JsonDocument.Parse(request.JsonBody!);
            var node = JsonNode.Parse(reply.Content)!;
            if (body.RootElement.TryGetProperty("n_probs", out var count))
            {
                node["generation_settings"]!["n_probs"] = count.GetInt32();
                node["generation_settings"]!["post_sampling_probs"] = false;
                object candidate = new { id = 10, token = "PRIVATE_MARKER", bytes = new[] { 65 }, logprob = -0.5 };
                node["completion_probabilities"] = JsonSerializer.SerializeToNode(Enumerable.Range(0, 2).Select(_ =>
                    new { id = 10, token = "PRIVATE_MARKER", bytes = new[] { 65 }, logprob = -0.5, top_logprobs = new[] { candidate } }));
            }
            node["timings"] = JsonSerializer.SerializeToNode(new { cache_n = 0, prompt_n = 8, prompt_ms = 2.0, predicted_n = 2, predicted_ms = 4.0, prompt_per_second = 4000.0, predicted_per_second = 500.0 });
            return new(200, node.ToJsonString());
        };
        var loaded = await new LlamaServerRuntime(Root, fixture).LoadAsync(Runtime, Configuration, Timeout);
        Check(loaded.Succeeded, "fixture-load");
        return (loaded.Value!, fixture);
    }

    private static void DomainChecks()
    {
        Reject(() => new TokenisationRequest(new string('x', InspectionLimits.MaximumTextUtf8Bytes + 1), false, false, false, Timeout));
        Reject(() => new TokenisationRequest("PRIVATE_MARKER\ud800", false, false, false, Timeout));
        Reject(() => new DetokenisationRequest([-1], Timeout));
        Reject(() => new DetokenisationRequest(Enumerable.Repeat(0, InspectionLimits.MaximumTokens + 1), Timeout));
        Reject(() => new GenerationInspectionOptions(-1, false));
        Reject(() => new GenerationInspectionOptions(21, true));
        Reject(() => new CandidateToken(-1, "PRIVATE_MARKER", [], -1));
        Reject(() => new CandidateToken(1, "PRIVATE_MARKER", [], double.NaN));
        Reject(() => new CandidateToken(1, "PRIVATE_MARKER", [], 0.1));
        Reject(() => new RuntimeTimings(-1, 0, 0, 0, null, null, null));
        Reject(() => new RuntimeTimings(0, double.PositiveInfinity, 0, 0, null, null, null));
        var original = new[] { 1, 2 };
        var tokens = new DetokenisationRequest(original, Timeout); original[0] = 9;
        Check(tokens.Tokens[0] == 1, "token-snapshot");
        var exceeded = new PromptInspection("PRIVATE_MARKER", new([1, 2]), new(3), new(2));
        Check(exceeded.Admission == ContextAdmission.CapacityExceeded && exceeded.RemainingAfterReservation == -1 && exceeded.AccountingSource == ObservationSource.Derived, "context-invariant");
        foreach (object value in new object[] { new TokenisationRequest("PRIVATE_MARKER", false, false, false, Timeout), tokens,
            new TokenPiece(1, "PRIVATE_MARKER"), new TokenisationResult([1]), new DetokenisationResult("PRIVATE_MARKER"),
            new TemplateInspection("PRIVATE_MARKER"), exceeded, new CandidateToken(1, "PRIVATE_MARKER", [65], -1) })
            Check(!value.ToString()!.Contains("PRIVATE_MARKER"), "private-object-format");
    }

    private static async Task Synthetic()
    {
        var loaded = await Load();
        await using (var session = loaded.Session)
        {
            var tokenised = await session.TokeniseAsync(new("PRIVATE_MARKER", false, true, true, Timeout));
            Check(tokenised.Succeeded && tokenised.Value!.Count == 2 && tokenised.Value.Pieces.Value![0].Id == 10, "token-pieces");
            using var translated = JsonDocument.Parse(loaded.Fixture.Requests.Last().JsonBody!);
            Check(!translated.RootElement.GetProperty("add_special").GetBoolean() && translated.RootElement.GetProperty("parse_special").GetBoolean(), "special-token-options");
            var detokenised = await session.DetokeniseAsync(new([10, 11], Timeout));
            Check(detokenised.Succeeded && detokenised.Value!.Content == "PRIVATE_MARKER" && detokenised.Value.UsesRuntimeSpecialTokenDecoding, "detokenisation");
            Check((await session.InspectTemplateAsync(Timeout)).Value!.Template == "fixture", "selected-template");
            var prompt = await session.InspectPromptAsync(Request());
            Check(prompt.Value!.Encoding.Count == 8 && prompt.Value.RemainingAfterReservation == 52 && prompt.Value.Admission == ContextAdmission.Admitted, "exact-context");
            var generated = await session.GenerateInspectedAsync(Request(), new(3, true));
            Check(generated.Succeeded && generated.Value!.ObservedPromptTokens == prompt.Value.Encoding.Count, "inspection-generation-consistency");
            var observations = generated.Value!.Observations!;
            Check(observations.Candidates.Source == ObservationSource.RuntimeReported && observations.Elapsed.Source == ObservationSource.ApplicationMeasured, "observation-provenance");
            var step = observations.Candidates.Value![0];
            Check(!step.IsPostSampling && !step.IsCompleteVocabularyDistribution && step.Selected.LogProbability == -0.5 && step.Selected.Bytes[0] == 65, "candidate-semantics");
            Check(observations.Timings.Value!.PromptMilliseconds == 2 && observations.Timings.Value.GenerationTokensPerSecond == 500 && observations.Elapsed.Value!.Duration >= TimeSpan.Zero, "timing-units");
            Check(session.Capabilities[RuntimeCapability.CandidateProbabilities] == CapabilityAvailability.Available && session.Capabilities[RuntimeCapability.Detokenisation] == CapabilityAvailability.Available, "capability-evidence");
            Check(!observations.ToString().Contains("PRIVATE_MARKER") && !step.ToString().Contains("PRIVATE_MARKER"), "private-observations");
            Check((await session.GenerateAsync(Request())).Value!.Observations is null, "ordinary-generation-no-inspection");
            using var ordinary = JsonDocument.Parse(loaded.Fixture.Requests.Last().JsonBody!);
            Check(!ordinary.RootElement.TryGetProperty("n_probs", out _), "ordinary-no-probability-overhead");
            Failed(await session.GenerateInspectedAsync(Request(257), new(3, true)), InferenceFailureCode.InvalidConfiguration);
            Failed(await session.TokeniseAsync(new("", false, false, false, TimeSpan.FromDays(30))), InferenceFailureCode.InvalidConfiguration);
            loaded.Fixture.PromptCount = 61;
            var excessive = await session.InspectPromptAsync(Request());
            Check(excessive.Succeeded && excessive.Value!.Admission == ContextAdmission.CapacityExceeded && excessive.Value.RemainingAfterReservation == -1, "explicit-admission-rejection");
            Failed(await session.GenerateAsync(Request()), InferenceFailureCode.ContextCapacityExceeded);
        }
        foreach (string mode in new[] { "missing", "malformed", "post-sampling", "too-many" })
        {
            var optional = await Load();
            var original = optional.Fixture.CompletionTransform!;
            optional.Fixture.CompletionTransform = (request, reply) =>
            {
                var node = JsonNode.Parse(original(request, reply).Content)!;
                if (mode == "missing") { node.AsObject().Remove("completion_probabilities"); node.AsObject().Remove("timings"); }
                if (mode == "malformed") { node["completion_probabilities"]![0]!["logprob"] = 1.0; node["timings"]!["predicted_ms"] = -1.0; }
                if (mode == "post-sampling") node["generation_settings"]!["post_sampling_probs"] = true;
                if (mode == "too-many") node["completion_probabilities"]!.AsArray().Add(node["completion_probabilities"]![0]!.DeepClone());
                return new(200, node.ToJsonString());
            };
            await using var session = optional.Session;
            var result = await session.GenerateInspectedAsync(Request(), new(3, true));
            Check(result.Succeeded && result.Value!.Observations!.Candidates.Value is null && session.State == RuntimeSessionState.Ready, "optional-absence-keeps-valid-generation");
            Check(result.Value!.Observations!.Candidates.Absence == (mode == "missing" ? ObservationAbsence.NotReported : ObservationAbsence.Malformed), "optional-absence-reason");
        }
        var unsupported = await Load();
        unsupported.Fixture.ReplyOverride = (request, _) => Task.FromResult<LocalReply?>(request.Path == "/detokenize" ? new(404, "PRIVATE_MARKER") : null);
        await using (var session = unsupported.Session)
        {
            Failed(await session.DetokeniseAsync(new([1], Timeout)), InferenceFailureCode.UnsupportedCapability);
            Check(session.State == RuntimeSessionState.Ready && session.Capabilities[RuntimeCapability.Detokenisation] == CapabilityAvailability.Unavailable, "unsupported-capability");
        }
        foreach (bool timeout in new[] { false, true })
        {
            var waiting = await Load();
            var started = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            waiting.Fixture.ReplyOverride = async (request, token) =>
            { if (request.Path != "/tokenize") return null; started.TrySetResult(); await Task.Delay(System.Threading.Timeout.Infinite, token); return null; };
            await using var session = waiting.Session;
            using var cancellation = new CancellationTokenSource();
            var active = session.TokeniseAsync(new("PRIVATE_MARKER", false, false, false, timeout ? TimeSpan.FromMilliseconds(100) : Timeout), cancellation.Token);
            await started.Task;
            Check(session.State == RuntimeSessionState.Inspecting, "inspection-state");
            Failed(await session.GenerateAsync(Request()), InferenceFailureCode.SessionBusy);
            Failed(await session.InspectTemplateAsync(Timeout), InferenceFailureCode.SessionBusy);
            await foreach (var item in session.GenerateStreamingAsync(Request()))
                Check(item is GenerationStreamEvent.Terminal terminal && terminal.Outcome.Failure?.Code == InferenceFailureCode.SessionBusy, "inspection-blocks-stream");
            if (!timeout) cancellation.Cancel();
            Failed(await active, timeout ? InferenceFailureCode.DeadlineExceeded : InferenceFailureCode.Cancelled, true);
            Check(session.State == RuntimeSessionState.Faulted && waiting.Fixture.Disposals == 1, "inspection-invalidated");
        }
        foreach (string mode in new[] { "negative", "excess", "stop" })
        {
            var bad = await Load();
            bad.Fixture.ReplyOverride = async (request, token) =>
            {
                if (request.Path != "/tokenize") return null;
                if (mode == "stop") { bad.Fixture.Started.TrySetResult(); await Task.Delay(System.Threading.Timeout.Infinite, token); }
                return Reply(new { tokens = mode == "negative" ? new[] { -1 } : Enumerable.Repeat(1, InspectionLimits.MaximumTokens + 1).ToArray() });
            };
            await using var session = bad.Session;
            var pending = session.TokeniseAsync(new("", false, false, false, Timeout));
            if (mode == "stop")
            {
                await bad.Fixture.Started.Task;
                await Task.WhenAll(session.StopAsync(new(TimeSpan.Zero, Timeout)), session.DisposeAsync().AsTask());
            }
            var result = await pending;
            Check(!result.Succeeded && result.Failure!.Cleanup == CleanupOutcome.Completed, "invalid-or-interrupted-inspection-cleanup");
        }
        Console.WriteLine($"PASS inspection domain and synthetic checks: {Checks} assertions.");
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
        var capture = new Capture();
        var loaded = await new LlamaServerRuntime(Root, capture).LoadAsync(runtime, configuration, TimeSpan.FromSeconds(45));
        Check(loaded.Succeeded, "pinned-inspection-load");
        int pid = capture.Endpoint!.ProcessId, port = capture.Endpoint.Port;
        string keyFile = capture.Endpoint.CredentialFilePath;
        await using (var session = loaded.Value!)
        {
            var tokens = await session.TokeniseAsync(new("Hello local lab.", false, false, true, Timeout));
            Check(tokens.Succeeded && tokens.Value!.Count > 0, "pinned-tokenisation");
            var decoded = await session.DetokeniseAsync(new(tokens.Value!.Tokens, Timeout));
            Check(decoded.Succeeded && decoded.Value!.Content == "Hello local lab.", "pinned-sample-roundtrip");
            var literal = await session.TokeniseAsync(new("<|im_end|>", false, false, false, Timeout));
            var special = await session.TokeniseAsync(new("<|im_end|>", false, true, false, Timeout));
            Check(literal.Succeeded && special.Succeeded && !literal.Value!.Tokens.SequenceEqual(special.Value!.Tokens), "pinned-special-token-handling");
            Check((await session.InspectTemplateAsync(Timeout)).Value!.Template.Length > 0, "pinned-template");
            var prompt = await session.InspectPromptAsync(Request());
            var generated = await session.GenerateInspectedAsync(Request(), new(3, true));
            Check(generated.Succeeded, "pinned-inspected-generation-" + generated.Failure?.Code);
            Check(generated.Value!.ObservedPromptTokens == prompt.Value!.Encoding.Count && prompt.Value.RemainingAfterReservation == 1024 - prompt.Value.Encoding.Count - 4, "pinned-exact-admission");
            var observations = generated.Value.Observations!;
            Check(observations.Candidates.Availability == ObservationAvailability.Available, "pinned-probability-availability-" + observations.Candidates.Absence);
            Check(observations.Timings.Availability == ObservationAvailability.Available, "pinned-timing-availability-" + observations.Timings.Absence);
            Check(observations.Candidates.Value!.Count == generated.Value.ObservedOutputTokens && observations.Candidates.Value.All(step => !step.IsPostSampling && step.Candidates.Count <= 3), "pinned-candidate-semantics");
            Console.WriteLine($"OBSERVED pinned inspection: tokens={tokens.Value.Count}; pieces={tokens.Value.Pieces.Availability}; prompt tokens={prompt.Value.Encoding.Count}; generated={generated.Value.ObservedOutputTokens}; candidate steps={observations.Candidates.Value.Count}.");
            Console.WriteLine($"OBSERVED native timings: prompt_ms={observations.Timings.Value!.PromptMilliseconds}; predicted_ms={observations.Timings.Value.GenerationMilliseconds}; application_elapsed_ms={observations.Elapsed.Value!.Duration.TotalMilliseconds:F3}.");
            GenerationStreamEvent.Terminal? terminal = null;
            await foreach (var item in session.GenerateStreamingAsync(Request(2))) if (item is GenerationStreamEvent.Terminal end) terminal = end;
            Check(terminal?.Outcome.Succeeded == true && terminal.Outcome.Value!.Observations is null, "pinned-preserved-streaming");
            Check(session.Capabilities[RuntimeCapability.CandidateProbabilities] == CapabilityAvailability.Available && session.Capabilities[RuntimeCapability.Timings] == CapabilityAvailability.Available, "streaming-preserves-observation-capabilities");
            Check((await session.StopAsync(new(TimeSpan.Zero, Timeout))).Succeeded, "pinned-inspection-stop");
        }
        Check(!File.Exists(keyFile) && !WindowsTcpOwnership.Snapshot().Any(row => row.State == 2 && row.Port == port && row.ProcessId == pid), "pinned-inspection-credential-listener-cleanup");
        try { using var process = Process.GetProcessById(pid); Check(process.HasExited, "pinned-inspection-process-cleanup"); } catch (ArgumentException) { Checks++; }
        foreach (var artifact in new[] { runtime.Executable, configuration.Model.Artifact })
        { using var exclusive = new FileStream(artifact.Path, FileMode.Open, FileAccess.Read, FileShare.None); Checks++; }
        Console.WriteLine("PASS pinned tokenisation, template/context, candidates, timings, streaming and owned-resource cleanup.");
    }

    public static async Task<int> Main(string[] args)
    {
        Repository = Path.GetFullPath(args[0]); Root = Path.Combine(Repository, "temp", "inspection-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(Root);
        string executable = Path.Combine(Root, "llama-server.exe"), model = Path.Combine(Root, "fixture.gguf");
        File.WriteAllBytes(executable, "inspection fixture"u8.ToArray()); File.WriteAllBytes(model, "GGUF fixture"u8.ToArray());
        Runtime = new(new(executable, Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(executable)))));
        Configuration = new(new(new(model, Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(model))))), new(64), new(2, 2));
        try
        {
            DomainChecks(); await Synthetic();
            if (args.Contains("--runtime")) await Integration();
            Check(!Directory.EnumerateFiles(Root, "*.key", SearchOption.AllDirectories).Any(), "all-inspection-credentials-cleaned");
            Console.WriteLine($"PASS inspection assertions: {Checks}.");
            return 0;
        }
        catch (Exception error)
        {
            Console.WriteLine(error is InvalidOperationException ? "FAIL " + error.Message : "FAIL exception type=" + error.GetType().Name);
            return 1;
        }
    }
}
