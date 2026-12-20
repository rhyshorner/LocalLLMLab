using System.Text;

namespace LocalLLMLab.Core.Inference;

public enum ObservationSource { RuntimeReported, ApplicationMeasured, Derived }
public enum ObservationAvailability { Available, Unavailable, Unverified }
public enum ObservationAbsence { NotRequested, NotReported, Malformed, Unsupported, CaptureLimitExceeded }

/// <summary>Observed values only; never an educational estimate or simulation.</summary>
public sealed class InspectionObservation<T> where T : class
{
    private InspectionObservation(T? value, ObservationAvailability availability, ObservationSource? source, ObservationAbsence? absence)
    { Value = value; Availability = availability; Source = source; Absence = absence; }
    public T? Value { get; }
    public ObservationAvailability Availability { get; }
    public ObservationSource? Source { get; }
    public ObservationAbsence? Absence { get; }
    public static InspectionObservation<T> Available(T value, ObservationSource source)
    {
        ArgumentNullException.ThrowIfNull(value);
        if (!Enum.IsDefined(source)) throw new ArgumentOutOfRangeException(nameof(source));
        return new(value, ObservationAvailability.Available, source, null);
    }
    public static InspectionObservation<T> Unavailable(ObservationAbsence reason)
    {
        if (!Enum.IsDefined(reason)) throw new ArgumentOutOfRangeException(nameof(reason));
        return new(null, reason == ObservationAbsence.NotReported ? ObservationAvailability.Unverified : ObservationAvailability.Unavailable, null, reason);
    }
    public override string ToString() => $"Inspection observation ({Availability}, private).";
}

/// <summary>Protocol/collection bounds, not model capacity or host CPU/memory budgets.</summary>
public static class InspectionLimits
{
    private static readonly Encoding StrictUtf8 = new UTF8Encoding(false, true);
    public const int MaximumTextUtf8Bytes = 256 * 1024;
    public const int MaximumTokens = 65536;
    public const int MaximumCandidates = 20;
    public const int MaximumProbabilitySteps = 256;
    public const int MaximumMessages = 1024;
    public static void ValidateText(string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        try
        {
            if (StrictUtf8.GetByteCount(text) > MaximumTextUtf8Bytes) throw new ArgumentException("Inspection text exceeds the supported byte bound.");
        }
        catch (EncoderFallbackException) { throw new ArgumentException("Valid Unicode text is required."); }
    }
}

public sealed class TokenisationRequest
{
    public TokenisationRequest(string text, bool addSpecial, bool parseSpecial, bool includePieces, TimeSpan timeout)
    {
        InspectionLimits.ValidateText(text);
        Text = text; AddSpecial = addSpecial; ParseSpecial = parseSpecial; IncludePieces = includePieces; Timeout = timeout;
    }
    public string Text { get; }
    public bool AddSpecial { get; }
    public bool ParseSpecial { get; }
    public bool IncludePieces { get; }
    public TimeSpan Timeout { get; }
    public override string ToString() => "Tokenisation request (private).";
}

public sealed class DetokenisationRequest
{
    public DetokenisationRequest(IEnumerable<int> tokens, TimeSpan timeout)
    {
        ArgumentNullException.ThrowIfNull(tokens);
        var copy = tokens.Take(InspectionLimits.MaximumTokens + 1).ToArray();
        if (copy.Length > InspectionLimits.MaximumTokens || copy.Any(t => t < 0)) throw new ArgumentException("Invalid or excessive token sequence.");
        Tokens = Array.AsReadOnly(copy); Timeout = timeout;
    }
    public IReadOnlyList<int> Tokens { get; }
    public TimeSpan Timeout { get; }
    public override string ToString() => "Detokenisation request (private).";
}

public sealed class TokenPiece(int id, string text)
{
    public int Id { get; } = id >= 0 ? id : throw new ArgumentOutOfRangeException(nameof(id));
    public string Text { get; } = text ?? throw new ArgumentNullException(nameof(text));
    public override string ToString() => "Runtime token piece (private).";
}

public sealed class TokenisationResult
{
    public TokenisationResult(IEnumerable<int> tokens, IEnumerable<TokenPiece>? pieces = null, bool piecesRequested = false)
    {
        var sequence = new DetokenisationRequest(tokens, TimeSpan.Zero).Tokens;
        Tokens = sequence;
        if (pieces is not null)
        {
            var copy = pieces.Take(InspectionLimits.MaximumTokens + 1).ToArray();
            if (copy.Length != sequence.Count || copy.Any(p => p is null) || !copy.Select(p => p.Id).SequenceEqual(sequence))
                throw new ArgumentException("Token pieces must match the token sequence.");
            Pieces = InspectionObservation<IReadOnlyList<TokenPiece>>.Available(Array.AsReadOnly(copy), ObservationSource.RuntimeReported);
        }
        else Pieces = InspectionObservation<IReadOnlyList<TokenPiece>>.Unavailable(piecesRequested ? ObservationAbsence.NotReported : ObservationAbsence.NotRequested);
    }
    public IReadOnlyList<int> Tokens { get; }
    public int Count => Tokens.Count;
    public ObservationSource Source => ObservationSource.RuntimeReported;
    public InspectionObservation<IReadOnlyList<TokenPiece>> Pieces { get; }
    public override string ToString() => "Tokenisation result (private).";
}

public sealed class DetokenisationResult(string content)
{
    public string Content { get; } = content ?? throw new ArgumentNullException(nameof(content));
    public ObservationSource Source => ObservationSource.RuntimeReported;
    /// <summary>The assessed detokenise route has no established selectable special-token decoding option.</summary>
    public bool UsesRuntimeSpecialTokenDecoding => true;
    public override string ToString() => "Detokenisation result (private).";
}

public sealed class TemplateInspection(string template)
{
    public string Template { get; } = template ?? throw new ArgumentNullException(nameof(template));
    public ObservationSource Source => ObservationSource.RuntimeReported;
    public override string ToString() => "Selected runtime template (private).";
}

public enum ContextAdmission { Admitted, CapacityExceeded }
/// <summary>Content-free exact accounting, reusable in private records and safe aggregate reporting.</summary>
public sealed class ContextAccounting
{
    public ContextAccounting(ContextCapacity context, OutputTokenLimit outputLimit, int promptTokens)
    {
        Context = context ?? throw new ArgumentNullException(nameof(context));
        OutputLimit = outputLimit ?? throw new ArgumentNullException(nameof(outputLimit));
        if (promptTokens < 0) throw new ArgumentOutOfRangeException(nameof(promptTokens));
        PromptTokens = promptTokens;
    }
    public ContextCapacity Context { get; }
    public OutputTokenLimit OutputLimit { get; }
    public int PromptTokens { get; }
    public long RemainingAfterReservation => (long)Context.Tokens - PromptTokens - OutputLimit.Tokens;
    public ContextAdmission Admission => RemainingAfterReservation >= 0 ? ContextAdmission.Admitted : ContextAdmission.CapacityExceeded;
    public ObservationSource Source => ObservationSource.Derived;
}

public sealed class PromptInspection
{
    public PromptInspection(string effectivePrompt, TokenisationResult encoding, ContextCapacity context, OutputTokenLimit outputLimit)
    {
        EffectivePrompt = effectivePrompt ?? throw new ArgumentNullException(nameof(effectivePrompt));
        Encoding = encoding ?? throw new ArgumentNullException(nameof(encoding));
        Accounting = new(context, outputLimit, encoding.Count);
    }
    public string EffectivePrompt { get; }
    public TokenisationResult Encoding { get; }
    public ContextAccounting Accounting { get; }
    public ContextCapacity Context => Accounting.Context;
    public OutputTokenLimit OutputLimit => Accounting.OutputLimit;
    public long RemainingAfterReservation => Accounting.RemainingAfterReservation;
    public ContextAdmission Admission => Accounting.Admission;
    public ObservationSource AccountingSource => Accounting.Source;
    public bool AddSpecial => true;
    public bool ParseSpecial => true;
    public bool AddGenerationPrompt => true;
    public override string ToString() => $"Prompt inspection ({Admission}, private).";
}

public sealed class GenerationInspectionOptions
{
    public GenerationInspectionOptions(int candidateCount, bool collectTimings)
    {
        if (candidateCount < 0 || candidateCount > InspectionLimits.MaximumCandidates) throw new ArgumentOutOfRangeException(nameof(candidateCount));
        CandidateCount = candidateCount; CollectTimings = collectTimings;
    }
    public int CandidateCount { get; }
    public bool CollectTimings { get; }
}

public sealed class CandidateToken
{
    public CandidateToken(int id, string piece, IEnumerable<byte> bytes, double logProbability)
    {
        if (id < 0 || !double.IsFinite(logProbability) || logProbability > 0) throw new ArgumentException("Invalid candidate observation.");
        Id = id; Piece = piece ?? throw new ArgumentNullException(nameof(piece));
        ArgumentNullException.ThrowIfNull(bytes);
        var copy = bytes.Take(InspectionLimits.MaximumTextUtf8Bytes + 1).ToArray();
        if (copy.Length > InspectionLimits.MaximumTextUtf8Bytes) throw new ArgumentException("Candidate piece exceeds the supported bound.");
        Bytes = Array.AsReadOnly(copy); LogProbability = logProbability;
    }
    public int Id { get; }
    public string Piece { get; }
    public IReadOnlyList<byte> Bytes { get; }
    public double LogProbability { get; }
    public override string ToString() => "Candidate token observation (private).";
}

public sealed class CandidateStep
{
    public CandidateStep(CandidateToken selected, IEnumerable<CandidateToken> candidates)
    {
        Selected = selected ?? throw new ArgumentNullException(nameof(selected));
        ArgumentNullException.ThrowIfNull(candidates);
        var copy = candidates.Take(InspectionLimits.MaximumCandidates + 1).ToArray();
        if (copy.Length > InspectionLimits.MaximumCandidates || copy.Any(c => c is null)) throw new ArgumentException("Invalid candidate collection.");
        Candidates = Array.AsReadOnly(copy);
    }
    public CandidateToken Selected { get; }
    public IReadOnlyList<CandidateToken> Candidates { get; }
    public bool IsCompleteVocabularyDistribution => false;
    /// <summary>Only available when native post_sampling_probs=false is confirmed.</summary>
    public bool IsPostSampling => false;
    public override string ToString() => "Pre-sampling candidate step (private, limited list).";
}

/// <summary>Native counters; milliseconds and tokens/second, never CPU utilisation.</summary>
public sealed class RuntimeTimings
{
    public RuntimeTimings(int promptTokens, double promptMilliseconds, int generatedTokens, double generationMilliseconds,
        double? promptTokensPerSecond, double? generationTokensPerSecond, int? cachedTokens)
    {
        if (promptTokens < 0 || generatedTokens < 0 || cachedTokens < 0 || !Valid(promptMilliseconds) || !Valid(generationMilliseconds) ||
            promptTokensPerSecond is double p && !Valid(p) || generationTokensPerSecond is double g && !Valid(g))
            throw new ArgumentException("Invalid runtime timing observation.");
        PromptTokens = promptTokens; PromptMilliseconds = promptMilliseconds; GeneratedTokens = generatedTokens;
        GenerationMilliseconds = generationMilliseconds; PromptTokensPerSecond = promptTokensPerSecond;
        GenerationTokensPerSecond = generationTokensPerSecond; CachedTokens = cachedTokens;
    }
    private static bool Valid(double value) => double.IsFinite(value) && value >= 0;
    public int PromptTokens { get; }
    public double PromptMilliseconds { get; }
    public int GeneratedTokens { get; }
    public double GenerationMilliseconds { get; }
    public double? PromptTokensPerSecond { get; }
    public double? GenerationTokensPerSecond { get; }
    public int? CachedTokens { get; }
}

public sealed class ApplicationElapsed(TimeSpan duration)
{
    public TimeSpan Duration { get; } = duration >= TimeSpan.Zero ? duration : throw new ArgumentOutOfRangeException(nameof(duration));
}

public sealed class GenerationObservations(SamplingSettings requestedSampling,
    InspectionObservation<IReadOnlyList<CandidateStep>> candidates, InspectionObservation<RuntimeTimings> timings,
    InspectionObservation<ApplicationElapsed> elapsed)
{
    public SamplingSettings RequestedSampling { get; } = requestedSampling ?? throw new ArgumentNullException(nameof(requestedSampling));
    public InspectionObservation<IReadOnlyList<CandidateStep>> Candidates { get; } = candidates ?? throw new ArgumentNullException(nameof(candidates));
    public InspectionObservation<RuntimeTimings> Timings { get; } = timings ?? throw new ArgumentNullException(nameof(timings));
    public InspectionObservation<ApplicationElapsed> Elapsed { get; } = elapsed ?? throw new ArgumentNullException(nameof(elapsed));
    public override string ToString() => "Generation observations (private).";
}
