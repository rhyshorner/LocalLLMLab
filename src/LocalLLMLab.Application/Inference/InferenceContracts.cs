using LocalLLMLab.Application.Processes;
using LocalLLMLab.Core.Inference;

namespace LocalLLMLab.Application.Inference;

public enum InferenceFailureCode
{
    Cancelled, DeadlineExceeded, InvalidConfiguration, ArtifactUnavailable, ArtifactIntegrity,
    UnsupportedCapability, ContextCapacityExceeded, SessionBusy, InvalidSessionState,
    RuntimeExited, TransportFailure, InvalidRuntimeResponse, CleanupFailed
}
public enum InferenceOperation { Load, Generate, Stop, Inspect }
public enum CleanupOutcome { NotRequired, Completed, Failed, Unverified }

/// <summary>Only fixed classifications. Never attach raw exceptions, paths, credentials or server bodies.</summary>
public sealed class InferenceFailure
{
    public InferenceFailure(InferenceFailureCode code, InferenceOperation operation, CleanupOutcome cleanup)
    {
        if (!Enum.IsDefined(code)) throw new ArgumentOutOfRangeException(nameof(code));
        if (!Enum.IsDefined(operation)) throw new ArgumentOutOfRangeException(nameof(operation));
        if (!Enum.IsDefined(cleanup)) throw new ArgumentOutOfRangeException(nameof(cleanup));
        Code = code;
        Operation = operation;
        Cleanup = cleanup;
    }
    public InferenceFailureCode Code { get; }
    public InferenceOperation Operation { get; }
    public CleanupOutcome Cleanup { get; }
    public override string ToString() => $"Inference {Operation}: {Code}; cleanup: {Cleanup}.";
}

/// <summary>Expected cancellation and runtime failures are outcomes, without private exception payloads.</summary>
public sealed class InferenceOutcome<T> where T : class
{
    private InferenceOutcome(T? value, InferenceFailure? failure) { Value = value; Failure = failure; }
    public T? Value { get; }
    public InferenceFailure? Failure { get; }
    public bool Succeeded => Failure is null;
    public static InferenceOutcome<T> Success(T value) => new(value ?? throw new ArgumentNullException(nameof(value)), null);
    public static InferenceOutcome<T> Failed(InferenceFailure failure) => new(null, failure ?? throw new ArgumentNullException(nameof(failure)));
    public override string ToString() => Succeeded ? "Inference succeeded (private result)." : Failure!.ToString();
}

public enum RuntimeCapability { Streaming, Tokenisation, TemplateInspection, CandidateProbabilities, Timings, Detokenisation }
public enum CapabilityAvailability { Unverified, Available, Unavailable }

/// <summary>Session-specific runtime assessments; missing entries remain unverified.</summary>
public sealed class RuntimeCapabilities
{
    private readonly Dictionary<RuntimeCapability, CapabilityAvailability> values;
    public RuntimeCapabilities(IReadOnlyDictionary<RuntimeCapability, CapabilityAvailability> reported)
    {
        ArgumentNullException.ThrowIfNull(reported);
        values = new(reported);
        if (values.Any(pair => !Enum.IsDefined(pair.Key) || !Enum.IsDefined(pair.Value)))
            throw new ArgumentException("Invalid capability classification.", nameof(reported));
    }
    public CapabilityAvailability this[RuntimeCapability capability] => Enum.IsDefined(capability)
        ? values.GetValueOrDefault(capability, CapabilityAvailability.Unverified)
        : throw new ArgumentOutOfRangeException(nameof(capability));
}

/// <summary>Adapter-validated values actually selected for launch, distinct from the caller's request.
/// These are not runtime observations. Unsupported settings fail rather than silently falling back.</summary>
public sealed class EffectiveLoadSettings(ContextCapacity context, CpuInferenceSettings cpu)
{
    public ContextCapacity Context { get; } = context ?? throw new ArgumentNullException(nameof(context));
    public CpuInferenceSettings Cpu { get; } = cpu ?? throw new ArgumentNullException(nameof(cpu));
}

public enum RuntimeSessionState { Ready, Generating, Stopping, Stopped, Faulted, Inspecting }

public interface IInferenceRuntime
{
    /// <summary>One loaded model. Return only a ready owned session after authenticated inspection.
    /// Positive finite startup timeout is required. Cancellation/failure must clean partial ownership.
    /// Infrastructure composes IProtectedLocalProcessLauncher; no routes/arguments cross this API.</summary>
    Task<InferenceOutcome<IInferenceSession>> LoadAsync(RuntimeIdentity runtime, ModelLoadConfiguration configuration,
        TimeSpan startupTimeout, CancellationToken cancellationToken = default);
}

public interface IInferenceSession : IAsyncDisposable
{
    InspectionObservation<string> RuntimeBuild { get; }
    InspectionObservation<LocalArtifactIdentity> VerifiedRuntimeArtifact { get; }
    InspectionObservation<LocalArtifactIdentity> VerifiedModelArtifact { get; }
    RuntimeIdentity Runtime { get; }
    ModelLoadConfiguration RequestedConfiguration { get; }
    EffectiveLoadSettings EffectiveSettings { get; }
    /// <summary>Null until reported by the runtime; never substituted with requested capacity.</summary>
    ContextCapacity? ObservedContext { get; }
    RuntimeCapabilities Capabilities { get; }
    RuntimeSessionState State { get; }
    /// <summary>One active request. ValidateFor effective context, then admit exact template/prompt tokens.
    /// Translate the sole output limit to a finite per-request bound; --predict is no global ceiling.
    /// Enforce deadline/cancellation and report cleanup outcome; never return partial output as success.</summary>
    Task<InferenceOutcome<GenerationResult>> GenerateAsync(GenerationRequest request, CancellationToken cancellationToken = default);
    Task<InferenceOutcome<GenerationResult>> GenerateInspectedAsync(GenerationRequest request, GenerationInspectionOptions options, CancellationToken cancellationToken = default);
    Task<RecordedGeneration> GenerateRecordedAsync(GenerationRequest request, ExecutionCaptureOptions capture,
        GenerationInspectionOptions? inspection = null, CancellationToken cancellationToken = default);
    IRecordedInferenceStream GenerateRecordedStreaming(GenerationRequest request, ExecutionCaptureOptions capture, CancellationToken cancellationToken = default);
    Task<InferenceOutcome<TokenisationResult>> TokeniseAsync(TokenisationRequest request, CancellationToken cancellationToken = default);
    Task<InferenceOutcome<DetokenisationResult>> DetokeniseAsync(DetokenisationRequest request, CancellationToken cancellationToken = default);
    Task<InferenceOutcome<TemplateInspection>> InspectTemplateAsync(TimeSpan timeout, CancellationToken cancellationToken = default);
    Task<InferenceOutcome<PromptInspection>> InspectPromptAsync(GenerationRequest request, CancellationToken cancellationToken = default);
    /// <summary>Enumerate once with await foreach (or dispose the async enumerator explicitly).
    /// Text events are partial; success requires a Terminal event with a successful outcome.
    /// Early disposal cancels and awaits owned cleanup. Deadlines also apply while the consumer is paused.</summary>
    IAsyncEnumerable<GenerationStreamEvent> GenerateStreamingAsync(GenerationRequest request, CancellationToken cancellationToken = default);
    /// <summary>Reuse owned-process bounded shutdown semantics. Cancellation expedites mandatory cleanup.
    /// Stop/dispose must be safe concurrently; never release ownership while work remains active.</summary>
    Task<InferenceOutcome<ProcessShutdownResult>> StopAsync(ProcessShutdownOptions options, CancellationToken cancellationToken = default);
}
