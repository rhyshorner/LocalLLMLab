using System.Runtime.CompilerServices;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Nodes;
using LocalLLMLab.Application.Connectivity;
using LocalLLMLab.Application.Inference;
using LocalLLMLab.Core.Inference;
using LocalLLMLab.Infrastructure.Inference;
using Fixture = LocalLLMLab.AdapterChecks.Fixture;

namespace LocalLLMLab.ExecutionChecks;

internal static class Program
{
    private static int Checks;
    private static string Root = "";
    private static RuntimeIdentity Runtime = null!;
    private static ModelLoadConfiguration Configuration = null!;
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(5);
    private static readonly ExecutionCaptureOptions All = new(conversation: true, effectivePrompt: true, template: true,
        tokenIds: true, generatedOutput: true, partialOutput: true, candidates: true);
    private static void Check(bool condition, string label) { if (!condition) throw new InvalidOperationException(label); Checks++; }
    private static GenerationRequest Request(int output = 4) => new([new(ConversationRole.User, "PRIVATE_MARKER")], new(output), new(0.2, 0.9, 40, 0.05, 42), Timeout);
    private static async Task<(IInferenceSession Session, Fixture Fixture)> Load(string mode = "ok")
    {
        var fixture = new Fixture();
        fixture.Streaming = (request, token) => Stream(fixture, mode, request, token);
        var loaded = await new LlamaServerRuntime(Root, fixture).LoadAsync(Runtime, Configuration, Timeout);
        Check(loaded.Succeeded, "load-fixture");
        return (loaded.Value!, fixture);
    }
    private static async IAsyncEnumerable<string> Stream(Fixture fixture, string mode, LocalRequest request, [EnumeratorCancellation] CancellationToken token)
    {
        yield return JsonSerializer.Serialize(new { content = "PRIVATE_", stop = false });
        if (mode == "wait") await Task.Delay(System.Threading.Timeout.Infinite, token);
        if (mode == "malformed") { yield return "PRIVATE_RAW_BODY"; yield break; }
        yield return JsonSerializer.Serialize(new { content = "MARKER", stop = false });
        var final = JsonNode.Parse((await fixture.SendAsync(request, token)).Content)!;
        final["content"] = "";
        yield return final.ToJsonString();
    }
    private static void Safe(InferenceExecutionRecord record)
    {
        string diagnostic = JsonSerializer.Serialize(record.Diagnostic) + record.Diagnostic + record;
        foreach (string marker in new[] { "PRIVATE_MARKER", "PRIVATE_", "private rendered template", "PRIVATE_PATH", "PRIVATE_RAW_BODY" })
            Check(!diagnostic.Contains(marker, StringComparison.Ordinal), "safe-diagnostic-projection");
        Check(record.Diagnostic.ExecutionId == record.ExecutionId && record.Diagnostic.Status == record.Status, "diagnostic-correlation");
        Check(record.Elapsed >= TimeSpan.Zero && record.StartedUtc.Offset == TimeSpan.Zero && record.CompletedUtc.Offset == TimeSpan.Zero, "record-times");
    }
    private static async Task Basic()
    {
        var loaded = await Load();
        await using var session = loaded.Session;
        var recorded = await session.GenerateRecordedAsync(Request(), All);
        var record = recorded.Record;
        Check(record.SchemaVersion == 1 && record.Status == ExecutionStatus.Completed && recorded.Outcome.Succeeded, "nonstream-record");
        Check(record.Mode == ExecutionMode.NonStreaming && record.GeneratedOutput.Value == "PRIVATE_MARKER" && record.OutputCompleteness == OutputCompleteness.Complete, "completed-output");
        Check(record.Conversation.Value![0].Content == "PRIVATE_MARKER" && record.EffectivePrompt.Value == "private rendered template", "explicit-private-content");
        Check(record.Template.Value == "fixture" && record.TemplateSha256.Value?.Length == 64 && record.Tokenisation.Value!.Count == 8, "template-and-token-capture");
        Check(record.Admission!.PromptTokens == 8 && record.Admission.RemainingAfterReservation == 52 && record.Admission.Source == ObservationSource.Derived, "shared-admission-record");
        Check(record.RuntimeBuild.Value == "b12858-bf062c601" && record.RuntimeBuild.Source == ObservationSource.RuntimeReported, "runtime-version-provenance");
        Check(record.VerifiedRuntimeArtifact.Value!.Sha256 == Runtime.Executable.Sha256 && record.VerifiedModelArtifact.Value!.Sha256 == Configuration.Model.Artifact.Sha256, "verified-artifact-identities");
        Check(record.VerifiedModelArtifact.Source == ObservationSource.ApplicationMeasured, "verification-provenance");
        Check(record.Environment.AvailableLogicalProcessors > 0 && record.Environment.HardwareDiscoveryAvailability == ObservationAvailability.Unverified, "available-environment-unknown-hardware");
        Check(record.Sampling.Seed == 42 && record.RequestedConfiguration.Context.Tokens == 64 && record.EffectiveSettings.Context.Tokens == 64 && record.ObservedContext?.Tokens == 64, "requested-effective-observed");
        Check(record.ObservedOutputTokens == 2 && record.TerminationReason == GenerationTerminationReason.OutputTokenLimit && record.Observations is null, "observed-result");
        Check(record.Diagnostic.LastStage == ExecutionStage.Generation && record.Cleanup == CleanupOutcome.NotRequired, "diagnostic-stage-cleanup");
        Safe(record);
        var replay = await session.GenerateRecordedAsync(Request(), new());
        Check(replay.Record.ExecutionId != record.ExecutionId && record.GeneratedOutput.Value == "PRIVATE_MARKER", "rerun-preserves-history-new-identity");
        Check(replay.Record.Conversation.Value is null && replay.Record.EffectivePrompt.Value is null && replay.Record.Template.Value is null && replay.Record.GeneratedOutput.Value is null, "default-content-exclusion");
        Check(replay.Record.OutputCompleteness == OutputCompleteness.Complete, "completion-is-distinct-from-capture");
        Check(!JsonSerializer.Serialize(replay.Record).Contains("PRIVATE_MARKER"), "default-record-no-conversation-output");
        Check(JsonSerializer.Serialize(record).Contains("PRIVATE_MARKER"), "deliberate-private-record-serialisation");
        var rejected = await session.GenerateRecordedAsync(Request(65), All);
        Check(rejected.Record.Status == ExecutionStatus.Rejected && rejected.Record.Failure?.Code == InferenceFailureCode.InvalidConfiguration && rejected.Record.GeneratedOutput.Value is null, "rejected-record");
        loaded.Fixture.PromptCount = 61;
        var capacity = await session.GenerateRecordedAsync(Request(), All);
        Check(capacity.Record.Status == ExecutionStatus.Rejected && capacity.Record.Admission?.Admission == ContextAdmission.CapacityExceeded, "exact-admission-rejected-record");
        Safe(capacity.Record);
        var ids = new[] { 1, 2 };
        var conversation = new List<ConversationMessage> { new(ConversationRole.User, "PRIVATE_MARKER") };
        var request = new GenerationRequest(conversation, new(4), Request().Sampling, Timeout);
        var builder = new ExecutionRecordBuilder(session, request, ExecutionMode.Inspected, All);
        conversation.Clear();
        var step = new CandidateStep(new(1, "PRIVATE_MARKER", [65], -1), [new(2, "private candidate", [66], -2)]);
        var candidates = new List<CandidateStep> { step };
        var observations = new GenerationObservations(request.Sampling,
            InspectionObservation<IReadOnlyList<CandidateStep>>.Available(candidates, ObservationSource.RuntimeReported),
            InspectionObservation<RuntimeTimings>.Unavailable(ObservationAbsence.Malformed),
            InspectionObservation<ApplicationElapsed>.Available(new(TimeSpan.FromMilliseconds(2)), ObservationSource.ApplicationMeasured));
        builder.CapturePreparation(new("PRIVATE_MARKER", new(ids), new(64), new(4)), "private template"); ids[0] = 9;
        var outcome = InferenceOutcome<GenerationResult>.Success(new("PRIVATE_MARKER", GenerationTerminationReason.EndOfSequence, new(4), 1, 2, observations));
        var snapshot = builder.Complete(outcome); candidates.Clear();
        builder.CapturePartialText("later private text");
        Check(snapshot.Tokenisation.Value!.Tokens[0] == 1 && snapshot.Conversation.Value!.Count == 1 && snapshot.Observations!.Candidates.Value!.Count == 1, "immutable-container-snapshots");
        Check(snapshot.Observations!.Timings.Absence == ObservationAbsence.Malformed && snapshot.Observations.Elapsed.Source == ObservationSource.ApplicationMeasured, "observation-availability-source-preserved");
        Check(ReferenceEquals(snapshot, builder.Complete(InferenceOutcome<GenerationResult>.Failed(new(InferenceFailureCode.Cancelled, InferenceOperation.Generate, CleanupOutcome.Completed)))), "record-finalisation-idempotent");
        Check(snapshot.CandidateAvailabilityAtExecution == ObservationAvailability.Available, "available-candidates-metadata");
        Safe(snapshot);
        var hidden = new ExecutionRecordBuilder(session, Request(), ExecutionMode.Inspected, new()).Complete(outcome);
        Check(hidden.Observations!.Candidates.Value is null && hidden.CandidateAvailabilityAtExecution == ObservationAvailability.Available, "candidate-capture-consent-separate-from-availability");
        var excessiveCandidates = new GenerationObservations(request.Sampling,
            InspectionObservation<IReadOnlyList<CandidateStep>>.Available(Enumerable.Repeat(step, InspectionLimits.MaximumProbabilitySteps + 1).ToArray(), ObservationSource.RuntimeReported), observations.Timings, observations.Elapsed);
        var limitedCandidates = new ExecutionRecordBuilder(session, Request(), ExecutionMode.Inspected, All).Complete(
            InferenceOutcome<GenerationResult>.Success(new("PRIVATE_MARKER", GenerationTerminationReason.EndOfSequence, new(4), 1, 2, excessiveCandidates)));
        Check(limitedCandidates.Observations!.Candidates.Absence == ObservationAbsence.CaptureLimitExceeded, "bounded-candidate-snapshot");
        var excessiveConversation = new GenerationRequest(Enumerable.Repeat(new ConversationMessage(ConversationRole.User, ""), InspectionLimits.MaximumMessages + 1), new(4), Request().Sampling, Timeout);
        var refused = await session.GenerateRecordedAsync(excessiveConversation, All);
        Check(refused.Record.Status == ExecutionStatus.Rejected && refused.Record.Conversation.Absence == ObservationAbsence.CaptureLimitExceeded, "bounded-conversation-capture");
        try
        {
            new ExecutionRecordBuilder(session, Request(), ExecutionMode.NonStreaming, All).CapturePreparation(new("PRIVATE_MARKER", new([1]), new(32), new(4)), "template");
            throw new InvalidOperationException("mismatched-preparation-recorded");
        }
        catch (ArgumentException error) { Check(!error.ToString().Contains("PRIVATE_MARKER"), "preparation-integrity-rejection"); }
        Check(typeof(InferenceExecutionRecord).GetProperties().All(p => p.SetMethod is null) && typeof(ExecutionDiagnostic).GetProperties().All(p => p.SetMethod is null), "immutable-public-records");
        var bounded = new ExecutionRecordBuilder(session, Request(), ExecutionMode.Streaming, All);
        bounded.CapturePartialText(new string('x', ExecutionRecordBuilder.MaximumCapturedOutputCharacters + 1));
        var limited = bounded.Complete(InferenceOutcome<GenerationResult>.Failed(new(InferenceFailureCode.Cancelled, InferenceOperation.Generate, CleanupOutcome.Completed)), true);
        Check(limited.Status == ExecutionStatus.Incomplete && limited.GeneratedOutput.Absence == ObservationAbsence.CaptureLimitExceeded && limited.GeneratedOutput.Value is null, "bounded-partial-capture");
        Check(record.GeneratedOutput.Value == "PRIVATE_MARKER", "later-executions-do-not-change-record");
    }
    private static async Task Streaming()
    {
        var loaded = await Load();
        await using (var session = loaded.Session)
        {
            var stream = session.GenerateRecordedStreaming(Request(), All);
            Check(!stream.Completion.IsCompleted, "stream-final-record-not-premature");
            await foreach (var item in stream)
            {
                Check(item is GenerationStreamEvent.Text or GenerationStreamEvent.Terminal, "unchanged-typed-stream");
                if (item is GenerationStreamEvent.Terminal) Check((await stream.Completion).Status == ExecutionStatus.Completed, "record-ready-at-terminal-delivery");
            }
            var record = await stream.Completion;
            Check(record.Status == ExecutionStatus.Completed && record.Mode == ExecutionMode.Streaming && record.GeneratedOutput.Value == "PRIVATE_MARKER", "successful-stream-record");
            Check(record.ExecutionId == stream.ExecutionId && record.ObservedPromptTokens == 8, "stream-record-correlation");
            Safe(record);
            try { stream.GetAsyncEnumerator(); throw new InvalidOperationException("stream-reenumerated"); }
            catch (InvalidOperationException error) when (error.Message == "Recorded streams can be enumerated only once.") { Checks++; }
            var neverStarted = session.GenerateRecordedStreaming(Request(), All);
            await neverStarted.GetAsyncEnumerator().DisposeAsync();
            Check((await neverStarted.Completion).Status == ExecutionStatus.Incomplete && session.State == RuntimeSessionState.Ready, "dispose-before-enumeration");
        }
        foreach (string mode in new[] { "cancel", "abandon", "malformed" })
        {
            var active = await Load(mode == "malformed" ? "malformed" : "wait");
            await using var session = active.Session;
            using var cancel = new CancellationTokenSource();
            var stream = session.GenerateRecordedStreaming(Request(), All, cancel.Token);
            if (mode == "abandon")
            {
                var reader = stream.GetAsyncEnumerator();
                Check(await reader.MoveNextAsync(), "early-first-partial");
                await reader.DisposeAsync();
            }
            else await foreach (var item in stream)
                if (mode == "cancel" && item is GenerationStreamEvent.Text) cancel.Cancel();
            var record = await stream.Completion;
            Check(record.Status == (mode == "abandon" ? ExecutionStatus.Incomplete : mode == "cancel" ? ExecutionStatus.Cancelled : ExecutionStatus.Failed), "accurate-stream-terminal-status");
            Check(record.OutputCompleteness == OutputCompleteness.Partial && record.GeneratedOutput.Value == "PRIVATE_" && record.TerminationReason is null, "partial-never-success");
            Check(record.Cleanup == CleanupOutcome.Completed && session.State == RuntimeSessionState.Faulted && active.Fixture.Disposals == 1, "record-follows-owned-cleanup");
            Safe(record);
        }
    }
    private static async Task Outcomes()
    {
        foreach (string mode in new[] { "transport", "wait", "busy" })
        {
            var loaded = await Load();
            loaded.Fixture.Mode = mode == "transport" ? "transport" : "wait";
            await using var session = loaded.Session;
            using var cancel = new CancellationTokenSource();
            var active = session.GenerateRecordedAsync(Request(), All, cancellationToken: cancel.Token);
            if (mode is "wait" or "busy")
            {
                await loaded.Fixture.Started.Task;
                if (mode == "busy") Check((await session.GenerateRecordedAsync(Request(), All)).Record.Status == ExecutionStatus.Rejected, "busy-record");
                cancel.Cancel();
            }
            var result = await active;
            Check(result.Record.Status == (mode == "transport" ? ExecutionStatus.Failed : ExecutionStatus.Cancelled), "nonstream-failure-cancel-record");
            Check(result.Record.Cleanup == CleanupOutcome.Completed && loaded.Fixture.Disposals == 1, "failure-cleanup-record");
            Safe(result.Record);
        }
        var inspected = await Load();
        inspected.Fixture.CompletionTransform = (_, reply) =>
        {
            var node = JsonNode.Parse(reply.Content)!;
            node["timings"] = JsonSerializer.SerializeToNode(new { prompt_n = 8, prompt_ms = 1, predicted_n = 2, predicted_ms = 2 });
            return new(200, node.ToJsonString());
        };
        await using (var session = inspected.Session)
        {
            var generated = await session.GenerateRecordedAsync(Request(), All, new(3, true));
            Check(generated.Record.Status == ExecutionStatus.Completed && generated.Record.Mode == ExecutionMode.Inspected, "inspected-record");
            Check(generated.Record.Observations!.Candidates.Absence == ObservationAbsence.NotReported && generated.Record.Observations.Timings.Source == ObservationSource.RuntimeReported, "missing-observations-not-invented");
        }
    }
    private static async Task CleanupFailure()
    {
        var loaded = await Load("wait"); loaded.Fixture.Mode = "cleanup";
        var stream = loaded.Session.GenerateRecordedStreaming(Request(), All);
        var reader = stream.GetAsyncEnumerator();
        Check(await reader.MoveNextAsync(), "uncertain-cleanup-partial");
        try { await reader.DisposeAsync(); throw new InvalidOperationException("cleanup-failure-not-signalled"); }
        catch (InvalidOperationException error) when (error.Message == "Managed inference cleanup failed.") { Checks++; }
        var record = await stream.Completion;
        Check(record.Status == ExecutionStatus.Incomplete && record.Cleanup == CleanupOutcome.Failed && record.Failure is not null, "uncertain-cleanup-record");
        Safe(record);
        var blocked = await new LlamaServerRuntime(Root, new Fixture()).LoadAsync(Runtime, Configuration, Timeout);
        Check(blocked.Failure?.Code == InferenceFailureCode.SessionBusy, "uncertain-cleanup-gate-preserved");
        try { await loaded.Session.DisposeAsync(); }
        catch (InvalidOperationException error) when (error.Message == "Managed inference cleanup failed.") { Checks++; }
    }
    public static async Task<int> Main(string[] args)
    {
        Root = Path.Combine(Path.GetFullPath(args[0]), "temp", "execution-PRIVATE_PATH-" + Guid.NewGuid().ToString("N")); Directory.CreateDirectory(Root);
        string executable = Path.Combine(Root, "llama-server.exe"), model = Path.Combine(Root, "fixture.gguf");
        File.WriteAllBytes(executable, "fixture runtime"u8.ToArray()); File.WriteAllBytes(model, "GGUF fixture"u8.ToArray());
        Runtime = new(new(executable, Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(executable)))));
        Configuration = new(new(new(model, Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(model))))), new(64), new(2, 2));
        try
        {
            await Basic(); await Streaming(); await Outcomes(); await CleanupFailure();
            Check(!Directory.EnumerateFiles(Root, "*.key", SearchOption.AllDirectories).Any(), "no-credential-files");
            Console.WriteLine($"PASS execution record/diagnostic assertions: {Checks}; synthetic only, no native runtime launched.");
            return 0;
        }
        catch (Exception error)
        {
            Console.WriteLine(error is InvalidOperationException ? "FAIL " + error.Message : "FAIL exception type=" + error.GetType().Name);
            return 1;
        }
    }
}
