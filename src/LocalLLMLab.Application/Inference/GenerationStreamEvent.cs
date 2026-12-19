using LocalLLMLab.Core.Inference;

namespace LocalLLMLab.Application.Inference;

/// <summary>Text is partial private data until a successful terminal outcome is delivered.
/// A text chunk is not a model token. Only Terminal carries a completed result or structured failure.</summary>
public abstract class GenerationStreamEvent
{
    private GenerationStreamEvent() { }
    public sealed class Text(string content) : GenerationStreamEvent
    {
        public string Content { get; } = content ?? throw new ArgumentNullException(nameof(content));
        public override string ToString() => "Partial generated text (private).";
    }
    public sealed class Terminal(InferenceOutcome<GenerationResult> outcome) : GenerationStreamEvent
    {
        public InferenceOutcome<GenerationResult> Outcome { get; } = outcome ?? throw new ArgumentNullException(nameof(outcome));
        public override string ToString() => "Streaming terminal: " + Outcome;
    }
}
