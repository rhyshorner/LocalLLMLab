using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using LocalLLMLab.Core.Inference;

namespace LocalLLMLab.Application.Inference;

/// <summary>One bounded capture scope. Complete is idempotent; each new builder creates a new execution identity.
/// Values already sealed/immutable are retained; caller-owned observation list containers are snapshotted.</summary>
public sealed class ExecutionRecordBuilder
{
    public const int MaximumCapturedOutputCharacters = 4 * 1024 * 1024;
    private readonly object _gate = new();
    private readonly long _started = Stopwatch.GetTimestamp();
    private readonly TaskCompletionSource<InferenceExecutionRecord> _completion = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private StringBuilder? _partial;
    private bool _partialSeen, _partialExceeded;
    private InferenceExecutionRecord? _record;

    public ExecutionRecordBuilder(IInferenceSession session, GenerationRequest request, ExecutionMode mode, ExecutionCaptureOptions capture)
    {
        ArgumentNullException.ThrowIfNull(session); ArgumentNullException.ThrowIfNull(request); ArgumentNullException.ThrowIfNull(capture);
        if (!Enum.IsDefined(mode)) throw new ArgumentOutOfRangeException(nameof(mode));
        ExecutionId = Guid.NewGuid(); StartedUtc = DateTimeOffset.UtcNow; Mode = mode; Capture = capture;
        Runtime = session.Runtime; RuntimeBuild = session.RuntimeBuild; VerifiedRuntimeArtifact = session.VerifiedRuntimeArtifact;
        VerifiedModelArtifact = session.VerifiedModelArtifact; RequestedConfiguration = session.RequestedConfiguration;
        EffectiveSettings = session.EffectiveSettings; ObservedContext = session.ObservedContext;
        Sampling = request.Sampling; OutputLimit = request.OutputLimit; RequestTimeout = request.Timeout;
        Environment = new(RuntimeInformation.OSDescription, RuntimeInformation.FrameworkDescription,
            RuntimeInformation.ProcessArchitecture.ToString(), RuntimeInformation.OSArchitecture.ToString(), System.Environment.ProcessorCount);
        Conversation = Missing<IReadOnlyList<ConversationMessage>>(capture.Conversation);
        if (capture.Conversation)
        {
            try
            {
                if (request.Messages.Count > InspectionLimits.MaximumMessages) throw new ArgumentException();
                long bytes = 0;
                foreach (var message in request.Messages)
                { InspectionLimits.ValidateText(message.Content); bytes += Encoding.UTF8.GetByteCount(message.Content); }
                if (bytes > InspectionLimits.MaximumTextUtf8Bytes) throw new ArgumentException();
                Conversation = InspectionObservation<IReadOnlyList<ConversationMessage>>.Available(
                    Array.AsReadOnly(request.Messages.ToArray()), ObservationSource.ApplicationMeasured);
            }
            catch (ArgumentException) { Conversation = InspectionObservation<IReadOnlyList<ConversationMessage>>.Unavailable(ObservationAbsence.CaptureLimitExceeded); }
        }
        EffectivePrompt = Missing<string>(capture.EffectivePrompt); Template = Missing<string>(capture.Template);
        TemplateSha256 = Missing<string>(capture.Template); Tokenisation = Missing<TokenisationResult>(capture.TokenIds);
    }
    private static InspectionObservation<T> Missing<T>(bool requested) where T : class =>
        InspectionObservation<T>.Unavailable(requested ? ObservationAbsence.NotReported : ObservationAbsence.NotRequested);

    public Guid ExecutionId { get; }
    public DateTimeOffset StartedUtc { get; }
    public Task<InferenceExecutionRecord> Completion => _completion.Task;
    internal RuntimeIdentity Runtime { get; }
    internal InspectionObservation<string> RuntimeBuild { get; }
    internal InspectionObservation<LocalArtifactIdentity> VerifiedRuntimeArtifact { get; }
    internal InspectionObservation<LocalArtifactIdentity> VerifiedModelArtifact { get; }
    internal ModelLoadConfiguration RequestedConfiguration { get; }
    internal EffectiveLoadSettings EffectiveSettings { get; }
    internal ContextCapacity? ObservedContext { get; }
    internal SamplingSettings Sampling { get; }
    internal OutputTokenLimit OutputLimit { get; }
    internal TimeSpan RequestTimeout { get; }
    internal ExecutionMode Mode { get; }
    internal ExecutionCaptureOptions Capture { get; }
    internal ExecutionEnvironmentSnapshot Environment { get; }
    internal ExecutionStage LastStage { get; private set; } = ExecutionStage.Created;
    internal InspectionObservation<IReadOnlyList<ConversationMessage>> Conversation { get; }
    internal InspectionObservation<string> EffectivePrompt { get; private set; }
    internal InspectionObservation<string> Template { get; private set; }
    internal InspectionObservation<string> TemplateSha256 { get; private set; }
    internal InspectionObservation<TokenisationResult> Tokenisation { get; private set; }
    internal ContextAccounting? Admission { get; private set; }

    public void CapturePreparation(PromptInspection preparation, string selectedTemplate)
    {
        ArgumentNullException.ThrowIfNull(preparation); ArgumentNullException.ThrowIfNull(selectedTemplate);
        lock (_gate)
        {
            if (_record is not null) return;
            if (preparation.Context.Tokens != EffectiveSettings.Context.Tokens || preparation.OutputLimit.Tokens != OutputLimit.Tokens)
                throw new ArgumentException("Preparation does not match the execution settings.");
            LastStage = ExecutionStage.Admission;
            Admission = preparation.Accounting;
            if (Capture.EffectivePrompt) EffectivePrompt = CaptureText(preparation.EffectivePrompt, ObservationSource.RuntimeReported);
            if (Capture.Template)
            {
                Template = CaptureText(selectedTemplate, ObservationSource.RuntimeReported);
                if (Template.Value is not null) TemplateSha256 = InspectionObservation<string>.Available(
                    Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(selectedTemplate))).ToLowerInvariant(), ObservationSource.Derived);
                else TemplateSha256 = InspectionObservation<string>.Unavailable(ObservationAbsence.CaptureLimitExceeded);
            }
            if (Capture.TokenIds) Tokenisation = InspectionObservation<TokenisationResult>.Available(
                preparation.Encoding.Pieces.Value is null ? preparation.Encoding : new(preparation.Encoding.Tokens), ObservationSource.RuntimeReported);
        }
    }
    public void MarkGenerationStarted()
    { lock (_gate) if (_record is null) LastStage = ExecutionStage.Generation; }
    public void CapturePartialText(string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        lock (_gate)
        {
            if (_record is not null) return;
            _partialSeen |= text.Length != 0;
            if (!Capture.PartialOutput || _partialExceeded || text.Length == 0) return;
            if ((long)(_partial?.Length ?? 0) + text.Length > MaximumCapturedOutputCharacters)
            { _partialExceeded = true; _partial = null; return; }
            (_partial ??= new()).Append(text);
        }
    }

    public InferenceExecutionRecord Complete(InferenceOutcome<GenerationResult> outcome, bool incomplete = false)
    {
        ArgumentNullException.ThrowIfNull(outcome);
        lock (_gate)
        {
            if (_record is not null) return _record;
            if (outcome.Value is GenerationResult completed && completed.OutputLimit.Tokens != OutputLimit.Tokens)
                throw new ArgumentException("Result does not match the execution output reservation.");
            var status = incomplete ? ExecutionStatus.Incomplete : outcome.Succeeded ? ExecutionStatus.Completed
                : outcome.Failure!.Code == InferenceFailureCode.Cancelled ? ExecutionStatus.Cancelled
                : outcome.Failure.Cleanup == CleanupOutcome.NotRequired && outcome.Failure.Code is
                    (InferenceFailureCode.InvalidConfiguration or InferenceFailureCode.ContextCapacityExceeded or InferenceFailureCode.SessionBusy
                    or InferenceFailureCode.InvalidSessionState or InferenceFailureCode.UnsupportedCapability) ? ExecutionStatus.Rejected : ExecutionStatus.Failed;
            GenerationResult? result = incomplete ? null : outcome.Value;
            var completeness = result is not null ? OutputCompleteness.Complete : _partialSeen ? OutputCompleteness.Partial : OutputCompleteness.Unavailable;
            var output = Missing<string>(Capture.GeneratedOutput);
            if (Capture.GeneratedOutput && result is not null) output = CaptureText(result.Content, ObservationSource.RuntimeReported);
            else if (Capture.PartialOutput && _partialSeen)
                output = _partialExceeded ? InspectionObservation<string>.Unavailable(ObservationAbsence.CaptureLimitExceeded)
                    : InspectionObservation<string>.Available(_partial?.ToString() ?? "", ObservationSource.RuntimeReported);
            var observations = SnapshotObservations(result?.Observations);
            _record = new(this, status, DateTimeOffset.UtcNow, Stopwatch.GetElapsedTime(_started), result, outcome.Failure,
                outcome.Failure?.Cleanup ?? CleanupOutcome.NotRequired, completeness, output, observations);
            _partial = null;
            _completion.TrySetResult(_record);
            return _record;
        }
    }
    private static InspectionObservation<string> CaptureText(string text, ObservationSource source) =>
        text.Length <= MaximumCapturedOutputCharacters ? InspectionObservation<string>.Available(text, source)
            : InspectionObservation<string>.Unavailable(ObservationAbsence.CaptureLimitExceeded);

    private GenerationObservations? SnapshotObservations(GenerationObservations? observations)
    {
        if (observations is null) return null;
        var candidates = observations.Candidates;
        if (candidates.Value is not null)
        {
            if (!Capture.Candidates) candidates = InspectionObservation<IReadOnlyList<CandidateStep>>.Unavailable(ObservationAbsence.NotRequested);
            else
            {
                try
                {
                    var copy = candidates.Value.Take(InspectionLimits.MaximumProbabilitySteps + 1).ToArray();
                    candidates = copy.Length > InspectionLimits.MaximumProbabilitySteps
                        ? InspectionObservation<IReadOnlyList<CandidateStep>>.Unavailable(ObservationAbsence.CaptureLimitExceeded)
                        : copy.Any(c => c is null) ? InspectionObservation<IReadOnlyList<CandidateStep>>.Unavailable(ObservationAbsence.Malformed)
                        : InspectionObservation<IReadOnlyList<CandidateStep>>.Available(Array.AsReadOnly(copy), candidates.Source!.Value);
                }
                catch (InvalidOperationException) { candidates = InspectionObservation<IReadOnlyList<CandidateStep>>.Unavailable(ObservationAbsence.Malformed); }
            }
        }
        return new(observations.RequestedSampling, candidates, observations.Timings, observations.Elapsed);
    }
    public override string ToString() => $"Private execution capture {ExecutionId}.";
}
