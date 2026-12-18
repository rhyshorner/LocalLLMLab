using LocalLLMLab.Core.Inference;
using LocalLLMLab.Application.Inference;
using LocalLLMLab.Application.Processes;
using LocalLLMLab.Application.Connectivity;
using LocalLLMLab.Infrastructure.Connectivity;

int checks = 0;
void Check(bool condition)
{
    if (!condition) throw new InvalidOperationException("Contract assertion failed.");
    checks++;
}
Exception Reject(Action action)
{
    try { action(); }
    catch (ArgumentException error) { checks++; return error; }
    throw new InvalidOperationException("Expected contract rejection.");
}
const string marker = "PRIVATE_CONTRACT_MARKER";
var artifact = new LocalArtifactIdentity(@"C:\models\" + marker + ".gguf", new string('A', 64));
var runtime = new RuntimeIdentity(artifact);
var model = new ModelIdentity(artifact);
var context = new ContextCapacity(2048);
var cpu = new CpuInferenceSettings(4, 6);
var load = new ModelLoadConfiguration(model, context, cpu);
var effective = new EffectiveLoadSettings(new ContextCapacity(1024), cpu);
var sampling = new SamplingSettings(0.7, 0.9, 40, 0.05, 42);
var limit = new OutputTokenLimit(128);
var messages = new List<ConversationMessage> { new(ConversationRole.User, marker) };
var request = new GenerationRequest(messages, limit, sampling, TimeSpan.FromSeconds(30));
messages.Clear();
Check(request.Messages.Count == 1 && request.Messages[0].Content == marker);
Check(request.OutputLimit.Tokens == 128 && request.Sampling.Seed == 42);
Check(load.Context.Tokens == 2048 && effective.Context.Tokens == 1024);
Check(artifact.Sha256 == new string('a', 64));
Check(cpu.Threads == 4 && cpu.BatchThreads == 6);
request.ValidateFor(effective.Context);
new GenerationRequest(request.Messages, new OutputTokenLimit(1024), sampling, TimeSpan.FromSeconds(1)).ValidateFor(effective.Context);
checks += 2;
Reject(() => request.ValidateFor(new ContextCapacity(127)));
foreach (int invalid in new[] { int.MinValue, -2, -1, 0 })
{
    Reject(() => new OutputTokenLimit(invalid));
    Reject(() => new ContextCapacity(invalid));
    Reject(() => new CpuInferenceSettings(invalid, 1));
    Reject(() => new CpuInferenceSettings(1, invalid));
}
Reject(() => new GenerationRequest(request.Messages, null!, sampling, TimeSpan.FromSeconds(1)));
Reject(() => new GenerationRequest(request.Messages, limit, null!, TimeSpan.FromSeconds(1)));
Reject(() => new GenerationRequest(null!, limit, sampling, TimeSpan.FromSeconds(1)));
Reject(() => new GenerationRequest([], limit, sampling, TimeSpan.FromSeconds(1)));
Reject(() => new GenerationRequest([null!], limit, sampling, TimeSpan.FromSeconds(1)));
foreach (var timeout in new[] { TimeSpan.Zero, Timeout.InfiniteTimeSpan, TimeSpan.MaxValue })
    Reject(() => new GenerationRequest(request.Messages, limit, sampling, timeout));
Reject(() => new ConversationMessage((ConversationRole)99, marker));
Reject(() => new ConversationMessage(ConversationRole.User, null!));
foreach (var role in Enum.GetValues<ConversationRole>()) Check(new ConversationMessage(role, "").Role == role);
foreach (double invalid in new[] { -1, double.NaN, double.PositiveInfinity, double.NegativeInfinity })
    Reject(() => new SamplingSettings(invalid, 1, 0, 0));
foreach (double invalid in new[] { 0, -1, 1.01, double.NaN, double.PositiveInfinity })
    Reject(() => new SamplingSettings(0, invalid, 0, 0));
foreach (double invalid in new[] { -0.01, 1.01, double.NaN, double.PositiveInfinity })
    Reject(() => new SamplingSettings(0, 1, 0, invalid));
Reject(() => new SamplingSettings(0, 1, -1, 0));
Check(new SamplingSettings(0, 1, 0, 1).TopK == 0);
foreach (string path in new[] { "", "relative.gguf", "https://example.invalid/model", @"\\host\model", @"\\?\C:\model", @"C:\model:stream", "C:\\" + marker + "\n" })
    Check(!Reject(() => new LocalArtifactIdentity(path, artifact.Sha256)).ToString().Contains(marker));
Reject(() => new LocalArtifactIdentity(artifact.Path, "invalid"));
Reject(() => new LocalArtifactIdentity(artifact.Path, new string('z', 64)));
Reject(() => new RuntimeIdentity(null!));
Reject(() => new ModelIdentity(null!));
Reject(() => new ModelLoadConfiguration(null!, context, cpu));
Reject(() => new ModelLoadConfiguration(model, null!, cpu));
Reject(() => new ModelLoadConfiguration(model, context, null!));
Reject(() => new EffectiveLoadSettings(null!, cpu));
Reject(() => new EffectiveLoadSettings(context, null!));
var result = new GenerationResult(marker, GenerationTerminationReason.EndOfSequence, limit, 2);
Check(result.Content == marker && result.ObservedOutputTokens == 2);
Check(new GenerationResult(marker, GenerationTerminationReason.EndOfSequence, limit, 2, 10).ObservedPromptTokens == 10);
Reject(() => new GenerationResult(marker, GenerationTerminationReason.EndOfSequence, limit, 2, -1));
Check(new GenerationResult("", GenerationTerminationReason.OutputTokenLimit, limit).ObservedOutputTokens is null);
Reject(() => new GenerationResult(marker, (GenerationTerminationReason)99, limit));
Reject(() => new GenerationResult(marker, GenerationTerminationReason.EndOfSequence, limit, -1));
Reject(() => new GenerationResult(marker, GenerationTerminationReason.EndOfSequence, limit, 129));
Reject(() => new GenerationResult(null!, GenerationTerminationReason.EndOfSequence, limit));
Reject(() => new GenerationResult(marker, GenerationTerminationReason.EndOfSequence, null!));
var success = InferenceOutcome<GenerationResult>.Success(result);
Check(success.Succeeded && success.Value == result && success.Failure is null);
var failure = new InferenceFailure(InferenceFailureCode.Cancelled, InferenceOperation.Generate, CleanupOutcome.Completed);
var cancelled = InferenceOutcome<GenerationResult>.Failed(failure);
Check(!cancelled.Succeeded && cancelled.Value is null && cancelled.Failure == failure);
Reject(() => InferenceOutcome<GenerationResult>.Success(null!));
Reject(() => InferenceOutcome<GenerationResult>.Failed(null!));
Reject(() => new InferenceFailure((InferenceFailureCode)99, InferenceOperation.Load, CleanupOutcome.Failed));
Reject(() => new InferenceFailure(InferenceFailureCode.CleanupFailed, (InferenceOperation)99, CleanupOutcome.Failed));
Reject(() => new InferenceFailure(InferenceFailureCode.CleanupFailed, InferenceOperation.Stop, (CleanupOutcome)99));
foreach (object value in new object[] { artifact, runtime, model, load, request.Messages[0], request, result, success, failure, cancelled })
    Check(!value.ToString()!.Contains(marker));
var reports = new Dictionary<RuntimeCapability, CapabilityAvailability>
{
    [RuntimeCapability.Tokenisation] = CapabilityAvailability.Available,
    [RuntimeCapability.CandidateProbabilities] = CapabilityAvailability.Unavailable
};
var capabilities = new RuntimeCapabilities(reports);
reports.Clear();
Check(capabilities[RuntimeCapability.Tokenisation] == CapabilityAvailability.Available);
Check(capabilities[RuntimeCapability.CandidateProbabilities] == CapabilityAvailability.Unavailable);
Check(capabilities[RuntimeCapability.Timings] == CapabilityAvailability.Unverified);
Reject(() => _ = capabilities[(RuntimeCapability)99]);
Reject(() => new RuntimeCapabilities(new Dictionary<RuntimeCapability, CapabilityAvailability> { [(RuntimeCapability)99] = CapabilityAvailability.Available }));
Reject(() => new RuntimeCapabilities(new Dictionary<RuntimeCapability, CapabilityAvailability> { [RuntimeCapability.Streaming] = (CapabilityAvailability)99 }));

// Public shape cannot omit, override or supply a conflicting second output limit.
var constructor = typeof(GenerationRequest).GetConstructors().Single();
Check(constructor.GetParameters().Count(parameter => parameter.ParameterType == typeof(OutputTokenLimit)) == 1);
Check(constructor.GetParameters().All(parameter => !parameter.IsOptional));
Check(typeof(GenerationRequest).GetProperties().All(property => property.SetMethod is null));
Check(typeof(OutputTokenLimit).GetConstructors().Single().GetParameters().Length == 1);
Check(!typeof(ConversationMessage).IsValueType && !typeof(OutputTokenLimit).IsValueType);

// Compiled compatibility with accepted process/endpoint interfaces, without launching anything.
Check(typeof(IProtectedLocalProcessLauncher).IsAssignableFrom(typeof(WindowsLoopbackLauncher)));
Check(typeof(IInferenceSession).GetMethod("StopAsync")!.GetParameters()[0].ParameterType == typeof(ProcessShutdownOptions));
Check(typeof(IAsyncDisposable).IsAssignableFrom(typeof(IInferenceSession)));
Check(typeof(LocalArtifactIdentity).Assembly.GetReferencedAssemblies().All(a => !a.Name!.StartsWith("LocalLLMLab.")));
Check(typeof(IInferenceSession).Assembly.GetReferencedAssemblies().Where(a => a.Name!.StartsWith("LocalLLMLab.")).All(a => a.Name == "LocalLLMLab.Core"));
Check(typeof(WindowsLoopbackLauncher).Assembly.GetReferencedAssemblies().Where(a => a.Name!.StartsWith("LocalLLMLab.")).All(a => a.Name is "LocalLLMLab.Core" or "LocalLLMLab.Application"));
Console.WriteLine($"PASS: {checks} inference contract assertions; no native runtime launched.");
