using LocalLLMLab.Core.Inference;

namespace LocalLLMLab.Application.Inference;

public enum ExecutionMode { NonStreaming, Streaming, Inspected }
public enum ExecutionStatus { Completed, Rejected, Cancelled, Failed, Incomplete }
public enum OutputCompleteness { Unavailable, Complete, Partial }
public enum ExecutionStage { Created, Admission, Generation, Finished }

/// <summary>Explicit content consent for an in-memory private record, never a persistence instruction.</summary>
public sealed class ExecutionCaptureOptions
{
    public ExecutionCaptureOptions(bool conversation = false, bool effectivePrompt = false, bool template = false,
        bool tokenIds = false, bool generatedOutput = false, bool partialOutput = false, bool candidates = false)
    {
        if (partialOutput && !generatedOutput) throw new ArgumentException("Partial output capture requires output capture.");
        Conversation = conversation; EffectivePrompt = effectivePrompt; Template = template; TokenIds = tokenIds;
        GeneratedOutput = generatedOutput; PartialOutput = partialOutput; Candidates = candidates;
    }
    public bool Conversation { get; }
    public bool EffectivePrompt { get; }
    public bool Template { get; }
    public bool TokenIds { get; }
    public bool GeneratedOutput { get; }
    public bool PartialOutput { get; }
    public bool Candidates { get; }
}

public sealed class ExecutionEnvironmentSnapshot(string operatingSystem, string framework, string processArchitecture,
    string operatingSystemArchitecture, int availableLogicalProcessors)
{
    public string OperatingSystem { get; } = operatingSystem;
    public string Framework { get; } = framework;
    public string ProcessArchitecture { get; } = processArchitecture;
    public string OperatingSystemArchitecture { get; } = operatingSystemArchitecture;
    /// <summary>Environment.ProcessorCount available to this process; not a hardware inventory or utilisation reading.</summary>
    public int AvailableLogicalProcessors { get; } = availableLogicalProcessors;
    public ObservationSource Source => ObservationSource.ApplicationMeasured;
    public ObservationAvailability HardwareDiscoveryAvailability => ObservationAvailability.Unverified;
    public ObservationAbsence HardwareDiscoveryAbsence => ObservationAbsence.NotReported;
}

/// <summary>Safe diagnostic projection. Deliberately no arbitrary text, paths, requests, results or exceptions.</summary>
public sealed class ExecutionDiagnostic
{
    internal ExecutionDiagnostic(Guid executionId, ExecutionMode mode, ExecutionStatus status, ExecutionStage lastStage,
        TimeSpan elapsed, InferenceFailure? failure, CleanupOutcome cleanup)
    {
        ExecutionId = executionId; Mode = mode; Status = status; LastStage = lastStage; Elapsed = elapsed;
        FailureCode = failure?.Code; FailureOperation = failure?.Operation; Cleanup = cleanup;
    }
    public Guid ExecutionId { get; }
    public ExecutionMode Mode { get; }
    public ExecutionStatus Status { get; }
    public ExecutionStage LastStage { get; }
    public TimeSpan Elapsed { get; }
    public InferenceFailureCode? FailureCode { get; }
    public InferenceOperation? FailureOperation { get; }
    public CleanupOutcome Cleanup { get; }
    public override string ToString() => $"Execution {ExecutionId}: {Mode}, {Status}, {FailureCode}, cleanup {Cleanup}.";
}

/// <summary>Immutable schema-v1 private historical execution. Explicit serialisation is a private-data operation.</summary>
public sealed class InferenceExecutionRecord
{
    internal InferenceExecutionRecord(ExecutionRecordBuilder builder, ExecutionStatus status, DateTimeOffset completedUtc, TimeSpan elapsed,
        GenerationResult? result, InferenceFailure? failure, CleanupOutcome cleanup, OutputCompleteness outputCompleteness,
        InspectionObservation<string> output, GenerationObservations? observations)
    {
        ExecutionId = builder.ExecutionId; StartedUtc = builder.StartedUtc; CompletedUtc = completedUtc; Elapsed = elapsed;
        Runtime = builder.Runtime; RuntimeBuild = builder.RuntimeBuild; VerifiedRuntimeArtifact = builder.VerifiedRuntimeArtifact;
        VerifiedModelArtifact = builder.VerifiedModelArtifact; Environment = builder.Environment;
        RequestedConfiguration = builder.RequestedConfiguration; EffectiveSettings = builder.EffectiveSettings; ObservedContext = builder.ObservedContext;
        Sampling = builder.Sampling; OutputLimit = builder.OutputLimit; RequestTimeout = builder.RequestTimeout;
        Mode = builder.Mode; Capture = builder.Capture; Conversation = builder.Conversation;
        EffectivePrompt = builder.EffectivePrompt; Template = builder.Template; TemplateSha256 = builder.TemplateSha256;
        Tokenisation = builder.Tokenisation; Admission = builder.Admission; Status = status; Failure = failure; Cleanup = cleanup;
        GeneratedOutput = output; OutputCompleteness = outputCompleteness; ObservedPromptTokens = result?.ObservedPromptTokens;
        ObservedOutputTokens = result?.ObservedOutputTokens; TerminationReason = result?.TerminationReason;
        Observations = observations;
        CandidateAvailabilityAtExecution = result?.Observations?.Candidates.Availability ?? ObservationAvailability.Unavailable;
        CandidateSourceAtExecution = result?.Observations?.Candidates.Source;
        Diagnostic = new(ExecutionId, Mode, Status, builder.LastStage, Elapsed, failure, cleanup);
    }
    public int SchemaVersion => 1;
    public Guid ExecutionId { get; }
    public DateTimeOffset StartedUtc { get; }
    public DateTimeOffset CompletedUtc { get; }
    public TimeSpan Elapsed { get; }
    public ObservationSource TimestampAndElapsedSource => ObservationSource.ApplicationMeasured;
    public RuntimeIdentity Runtime { get; }
    public InspectionObservation<string> RuntimeBuild { get; }
    public InspectionObservation<LocalArtifactIdentity> VerifiedRuntimeArtifact { get; }
    public InspectionObservation<LocalArtifactIdentity> VerifiedModelArtifact { get; }
    public ExecutionEnvironmentSnapshot Environment { get; }
    public ModelLoadConfiguration RequestedConfiguration { get; }
    public EffectiveLoadSettings EffectiveSettings { get; }
    public ContextCapacity? ObservedContext { get; }
    public SamplingSettings Sampling { get; }
    public OutputTokenLimit OutputLimit { get; }
    public TimeSpan RequestTimeout { get; }
    public ExecutionMode Mode { get; }
    public ExecutionCaptureOptions Capture { get; }
    public ExecutionStatus Status { get; }
    public InspectionObservation<IReadOnlyList<ConversationMessage>> Conversation { get; }
    public InspectionObservation<string> EffectivePrompt { get; }
    public InspectionObservation<string> Template { get; }
    public InspectionObservation<string> TemplateSha256 { get; }
    public InspectionObservation<TokenisationResult> Tokenisation { get; }
    public ContextAccounting? Admission { get; }
    public InspectionObservation<string> GeneratedOutput { get; }
    public OutputCompleteness OutputCompleteness { get; }
    public GenerationTerminationReason? TerminationReason { get; }
    public int? ObservedPromptTokens { get; }
    public int? ObservedOutputTokens { get; }
    public GenerationObservations? Observations { get; }
    public ObservationAvailability CandidateAvailabilityAtExecution { get; }
    public ObservationSource? CandidateSourceAtExecution { get; }
    public InferenceFailure? Failure { get; }
    public CleanupOutcome Cleanup { get; }
    public ExecutionDiagnostic Diagnostic { get; }
    public override string ToString() => $"Private execution record {ExecutionId} ({Status}).";
}

public sealed class RecordedGeneration(InferenceOutcome<GenerationResult> outcome, InferenceExecutionRecord record)
{
    public InferenceOutcome<GenerationResult> Outcome { get; } = outcome;
    public InferenceExecutionRecord Record { get; } = record;
    public override string ToString() => Record.ToString();
}

/// <summary>Single-use stream. Await foreach or await using its enumerator, then await Completion.
/// No native execution occurs before enumeration; no automatic storage or diagnostic emission occurs.</summary>
public interface IRecordedInferenceStream : IAsyncEnumerable<GenerationStreamEvent>
{
    Guid ExecutionId { get; }
    Task<InferenceExecutionRecord> Completion { get; }
}
