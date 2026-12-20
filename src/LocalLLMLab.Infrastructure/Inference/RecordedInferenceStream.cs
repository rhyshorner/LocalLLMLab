using LocalLLMLab.Application.Inference;

namespace LocalLLMLab.Infrastructure.Inference;

internal sealed class RecordedInferenceStream(ExecutionRecordBuilder builder, IAsyncEnumerable<GenerationStreamEvent> source) : IRecordedInferenceStream
{
    private int _enumerated;
    public Guid ExecutionId => builder.ExecutionId;
    public Task<InferenceExecutionRecord> Completion => builder.Completion;
    public IAsyncEnumerator<GenerationStreamEvent> GetAsyncEnumerator(CancellationToken cancellationToken = default)
    {
        if (Interlocked.Exchange(ref _enumerated, 1) != 0) throw new InvalidOperationException("Recorded streams can be enumerated only once.");
        return new Enumerator(builder, source.GetAsyncEnumerator(cancellationToken));
    }
    private sealed class Enumerator(ExecutionRecordBuilder builder, IAsyncEnumerator<GenerationStreamEvent> inner) : IAsyncEnumerator<GenerationStreamEvent>
    {
        private bool _started;
        public GenerationStreamEvent Current => inner.Current;
        public ValueTask<bool> MoveNextAsync() { _started = true; return inner.MoveNextAsync(); }
        public async ValueTask DisposeAsync()
        {
            try { await inner.DisposeAsync().ConfigureAwait(false); }
            finally
            {
                if (!_started) builder.Complete(InferenceOutcome<LocalLLMLab.Core.Inference.GenerationResult>.Failed(
                    new(InferenceFailureCode.Cancelled, InferenceOperation.Generate, CleanupOutcome.NotRequired)), incomplete: true);
            }
        }
    }
}
