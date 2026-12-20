using System.Runtime.CompilerServices;
using System.Text;
using System.Text.Json;
using System.Threading.Channels;
using LocalLLMLab.Application.Connectivity;
using LocalLLMLab.Application.Inference;
using LocalLLMLab.Core.Inference;

namespace LocalLLMLab.Infrastructure.Inference;

internal sealed partial class LlamaServerSession
{
    private const int MaximumGeneratedCharacters = 4 * 1024 * 1024;

    public IAsyncEnumerable<GenerationStreamEvent> GenerateStreamingAsync(GenerationRequest request, CancellationToken cancellationToken = default) =>
        GenerateStreamingCoreAsync(request, null, cancellationToken);

    public IRecordedInferenceStream GenerateRecordedStreaming(GenerationRequest request, ExecutionCaptureOptions capture, CancellationToken cancellationToken = default)
    {
        var builder = new ExecutionRecordBuilder(this, request, ExecutionMode.Streaming, capture);
        return new RecordedInferenceStream(builder, GenerateStreamingCoreAsync(request, builder, cancellationToken));
    }

    private async IAsyncEnumerable<GenerationStreamEvent> GenerateStreamingCoreAsync(GenerationRequest request, ExecutionRecordBuilder? record,
        [EnumeratorCancellation] CancellationToken cancellationToken = default)
    {
        // No work occurs until enumeration. One queued chunk and one producer-held event bound prefetch.
        var channel = Channel.CreateBounded<GenerationStreamEvent.Text>(new BoundedChannelOptions(1)
        { FullMode = BoundedChannelFullMode.Wait, SingleReader = true, SingleWriter = true, AllowSynchronousContinuations = false });
        using var consumer = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        var deliveryOwner = new object();
        var producer = ProduceStreamingAsync(request, channel.Writer, deliveryOwner, consumer.Token, record);
        bool deliveredTerminal = false;
        try
        {
            while (await channel.Reader.WaitToReadAsync().ConfigureAwait(false))
                while (channel.Reader.TryRead(out var text))
                {
                    record?.CapturePartialText(text.Content);
                    yield return text;
                }
            var outcome = await producer.ConfigureAwait(false);
            CompleteStreamDelivery(deliveryOwner);
            deliveredTerminal = true;
            record?.Complete(outcome);
            yield return new GenerationStreamEvent.Terminal(outcome);
        }
        finally
        {
            consumer.Cancel();
            var outcome = await producer.ConfigureAwait(false);
            var cleanup = outcome.Failure?.Cleanup;
            // Abandonment never presents partial text as success, even if native completion won the race.
            if (!deliveredTerminal && outcome.Succeeded) cleanup = await InvalidateAsync().ConfigureAwait(false);
            CompleteStreamDelivery(deliveryOwner);
            record?.Complete(!deliveredTerminal && outcome.Succeeded ? GenerationFailure(InferenceFailureCode.Cancelled, cleanup ?? CleanupOutcome.NotRequired) : outcome,
                incomplete: !deliveredTerminal);
            if (!deliveredTerminal && cleanup == CleanupOutcome.Failed)
                throw new InvalidOperationException("Managed inference cleanup failed.");
        }
    }

    private async Task<InferenceOutcome<GenerationResult>> ProduceStreamingAsync(GenerationRequest request,
        ChannelWriter<GenerationStreamEvent.Text> writer, object deliveryOwner, CancellationToken cancellationToken, ExecutionRecordBuilder? record)
    {
        try
        {
            if (!TryBeginGeneration(cancellationToken, out var active, out var deadline, out var rejection))
                return GenerationFailure(rejection, CleanupOutcome.NotRequired);
            using var deadlineScope = deadline;
            bool invalidate = false, sent = false, completed = false;
            InferenceOutcome<GenerationResult> outcome;
            try
            {
                int[] tokens = await PrepareGenerationAsync(request, deadline, record).ConfigureAwait(false);
                var body = new LocalRequest("/completion", LocalRequestMethod.Post, JsonSerializer.Serialize(CompletionBody(request, tokens, true)));
                var content = new StringBuilder();
                GenerationResult? result = null;
                bool done = false;
                sent = true;
                record?.MarkGenerationStarted();
                await foreach (string payload in _endpoint.StreamAsync(body, deadline.Token).ConfigureAwait(false))
                {
                    deadline.Token.ThrowIfCancellationRequested();
                    if (payload == "[DONE]")
                    {
                        Require(result is not null && !done);
                        done = true;
                        continue;
                    }
                    Require(result is null && !done);
                    using var document = JsonDocument.Parse(payload);
                    var root = document.RootElement;
                    bool stop = root.GetProperty("stop").GetBoolean();
                    string text = root.GetProperty("content").GetString() ?? throw new AdapterFault(InferenceFailureCode.InvalidRuntimeResponse);
                    Require((long)content.Length + text.Length <= MaximumGeneratedCharacters);
                    if (root.TryGetProperty("tokens_predicted", out var observed))
                        Require(observed.GetInt32() >= 0 && observed.GetInt32() <= request.OutputLimit.Tokens);
                    content.Append(text);
                    if (stop) result = ValidateTerminal(root, request, tokens.Length, content.ToString());
                    if (text.Length != 0) await writer.WriteAsync(new(text), deadline.Token).ConfigureAwait(false);
                }
                deadline.Token.ThrowIfCancellationRequested();
                Require(result is not null); // EOF or [DONE] alone cannot prove successful generation.
                outcome = InferenceOutcome<GenerationResult>.Success(result!);
                completed = true;
                SetCapability(RuntimeCapability.Streaming, CapabilityAvailability.Available);
            }
            catch (Exception error)
            {
                var code = FailureCode(error, cancellationToken, deadline);
                invalidate = sent || NeedsInvalidation(code);
                outcome = GenerationFailure(code, CleanupOutcome.NotRequired);
            }
            finally { EndGeneration(active, invalidate, completed ? deliveryOwner : null); }
            return await FinishGenerationAsync(outcome, invalidate).ConfigureAwait(false);
        }
        finally { writer.TryComplete(); }
    }
}
