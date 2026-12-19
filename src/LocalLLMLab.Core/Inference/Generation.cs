namespace LocalLLMLab.Core.Inference;

public enum ConversationRole { System, User, Assistant }

public sealed class ConversationMessage
{
    public ConversationMessage(ConversationRole role, string content)
    {
        if (!Enum.IsDefined(role)) throw new ArgumentOutOfRangeException(nameof(role));
        Role = role;
        Content = content ?? throw new ArgumentNullException(nameof(content));
    }
    public ConversationRole Role { get; }
    public string Content { get; }
    public override string ToString() => $"Conversation message ({Role}, private).";
}

public sealed class GenerationRequest
{
    public GenerationRequest(IEnumerable<ConversationMessage> messages, OutputTokenLimit outputLimit,
        SamplingSettings sampling, TimeSpan timeout)
    {
        ArgumentNullException.ThrowIfNull(messages);
        OutputLimit = outputLimit ?? throw new ArgumentNullException(nameof(outputLimit));
        Sampling = sampling ?? throw new ArgumentNullException(nameof(sampling));
        if (timeout <= TimeSpan.Zero || timeout == TimeSpan.MaxValue)
            throw new ArgumentOutOfRangeException(nameof(timeout));
        var copy = messages.ToArray();
        if (copy.Length == 0 || copy.Any(message => message is null))
            throw new ArgumentException("At least one non-null conversation message is required.", nameof(messages));
        Messages = Array.AsReadOnly(copy);
        Timeout = timeout;
    }
    public IReadOnlyList<ConversationMessage> Messages { get; }
    public OutputTokenLimit OutputLimit { get; }
    public SamplingSettings Sampling { get; }
    public TimeSpan Timeout { get; }

    /// <summary>Preflight relationship only. Exact prompt/template token admission needs runtime tokenisation.</summary>
    public void ValidateFor(ContextCapacity effectiveContext)
    {
        ArgumentNullException.ThrowIfNull(effectiveContext);
        if (OutputLimit.Tokens > effectiveContext.Tokens)
            throw new ArgumentException("Output limit exceeds effective context capacity.");
    }
    public override string ToString() => "Generation request (private).";
}

public enum GenerationTerminationReason { EndOfSequence, StopSequence, OutputTokenLimit }

/// <summary>A successful response. Counts are runtime-reported, never inferred from text length.</summary>
public sealed class GenerationResult
{
    public GenerationResult(string content, GenerationTerminationReason terminationReason, OutputTokenLimit outputLimit,
        int? observedOutputTokens = null, int? observedPromptTokens = null, GenerationObservations? observations = null)
    {
        ArgumentNullException.ThrowIfNull(outputLimit);
        if (!Enum.IsDefined(terminationReason)) throw new ArgumentOutOfRangeException(nameof(terminationReason));
        if (observedOutputTokens < 0 || observedOutputTokens > outputLimit.Tokens)
            throw new ArgumentOutOfRangeException(nameof(observedOutputTokens));
        if (observedPromptTokens < 0) throw new ArgumentOutOfRangeException(nameof(observedPromptTokens));
        Content = content ?? throw new ArgumentNullException(nameof(content));
        TerminationReason = terminationReason;
        OutputLimit = outputLimit;
        ObservedOutputTokens = observedOutputTokens;
        ObservedPromptTokens = observedPromptTokens;
        Observations = observations;
    }
    public string Content { get; }
    public GenerationTerminationReason TerminationReason { get; }
    public OutputTokenLimit OutputLimit { get; }
    public int? ObservedOutputTokens { get; }
    public int? ObservedPromptTokens { get; }
    public GenerationObservations? Observations { get; }
    public override string ToString() => $"Generation result ({TerminationReason}, private).";
}
