using System.Text.Json;
using LocalLLMLab.Application.Connectivity;
using LocalLLMLab.Application.Inference;
using LocalLLMLab.Core.Inference;
using LocalLLMLab.Infrastructure.Processes;

namespace LocalLLMLab.Infrastructure.Inference;

internal sealed partial class LlamaServerSession
{
    private void SetCapability(RuntimeCapability capability, CapabilityAvailability availability)
    {
        lock (_gate)
        {
            var current = Enum.GetValues<RuntimeCapability>().ToDictionary(c => c, c => Capabilities[c]);
            current[capability] = availability;
            Capabilities = new(current);
        }
    }

    public Task<InferenceOutcome<TokenisationResult>> TokeniseAsync(TokenisationRequest request, CancellationToken cancellationToken = default) =>
        RunInspectionAsync(request?.Timeout ?? TimeSpan.Zero, token =>
            TokeniseCoreAsync(request!.Text, request.AddSpecial, request.ParseSpecial, request.IncludePieces, token), cancellationToken);

    private async Task<TokenisationResult> TokeniseCoreAsync(string text, bool addSpecial, bool parseSpecial, bool pieces, CancellationToken token)
    {
        using var document = await GetAsync("/tokenize", new { content = text, add_special = addSpecial, parse_special = parseSpecial, with_pieces = pieces }, token).ConfigureAwait(false);
        var array = document.RootElement.GetProperty("tokens");
        Require(array.GetArrayLength() <= InspectionLimits.MaximumTokens);
        int[] ids;
        TokenPiece[]? reportedPieces = null;
        if (array.GetArrayLength() != 0 && array[0].ValueKind == JsonValueKind.Object)
        {
            ids = array.EnumerateArray().Select(t => t.GetProperty("id").GetInt32()).ToArray();
            if (pieces && array.EnumerateArray().All(t => t.TryGetProperty("piece", out var piece) && piece.ValueKind == JsonValueKind.String))
                reportedPieces = array.EnumerateArray().Select(t => new TokenPiece(t.GetProperty("id").GetInt32(), t.GetProperty("piece").GetString()!)).ToArray();
        }
        else ids = array.EnumerateArray().Select(t => t.GetInt32()).ToArray();
        Require(ids.All(t => t >= 0));
        return new(ids, reportedPieces, pieces);
    }

    public Task<InferenceOutcome<DetokenisationResult>> DetokeniseAsync(DetokenisationRequest request, CancellationToken cancellationToken = default) =>
        RunInspectionAsync(request?.Timeout ?? TimeSpan.Zero, async token =>
        {
            var reply = await _endpoint.SendAsync(new("/detokenize", LocalRequestMethod.Post, JsonSerializer.Serialize(new { tokens = request!.Tokens })), token).ConfigureAwait(false);
            if (reply.StatusCode is 404 or 501)
            {
                SetCapability(RuntimeCapability.Detokenisation, CapabilityAvailability.Unavailable);
                throw new AdapterFault(InferenceFailureCode.UnsupportedCapability);
            }
            if (reply.StatusCode == 400) throw new AdapterFault(InferenceFailureCode.InvalidConfiguration);
            Require(reply.StatusCode == 200);
            using var document = JsonDocument.Parse(reply.Content);
            var result = new DetokenisationResult(document.RootElement.GetProperty("content").GetString()!);
            SetCapability(RuntimeCapability.Detokenisation, CapabilityAvailability.Available);
            return result;
        }, cancellationToken);

    public Task<InferenceOutcome<TemplateInspection>> InspectTemplateAsync(TimeSpan timeout, CancellationToken cancellationToken = default) =>
        RunInspectionAsync(timeout, token =>
        {
            token.ThrowIfCancellationRequested();
            return Task.FromResult(new TemplateInspection(_selectedTemplate));
        }, cancellationToken);

    public Task<InferenceOutcome<PromptInspection>> InspectPromptAsync(GenerationRequest request, CancellationToken cancellationToken = default) =>
        RunInspectionAsync(request?.Timeout ?? TimeSpan.Zero, async token =>
        {
            var (prompt, encoding) = await EncodePromptAsync(request!.Messages, token).ConfigureAwait(false);
            return new PromptInspection(prompt, encoding, EffectiveSettings.Context, request.OutputLimit);
        }, cancellationToken);

    private async Task<InferenceOutcome<T>> RunInspectionAsync<T>(TimeSpan timeout, Func<CancellationToken, Task<T>> operation,
        CancellationToken caller) where T : class
    {
        if (!TryBeginGeneration(caller, out var active, out var deadline, out var rejection, RuntimeSessionState.Inspecting))
            return InferenceOutcome<T>.Failed(new(rejection, InferenceOperation.Inspect, CleanupOutcome.NotRequired));
        using var deadlineScope = deadline;
        bool invalidate = false;
        InferenceOutcome<T> outcome;
        try
        {
            WindowsProcessLauncher.ValidateTimeout(timeout, false);
            deadline.CancelAfter(timeout);
            deadline.Token.ThrowIfCancellationRequested();
            var value = await operation(deadline.Token).ConfigureAwait(false);
            deadline.Token.ThrowIfCancellationRequested();
            outcome = InferenceOutcome<T>.Success(value);
        }
        catch (Exception error)
        {
            var code = FailureCode(error, caller, deadline);
            invalidate = NeedsInvalidation(code);
            outcome = InferenceOutcome<T>.Failed(new(code, InferenceOperation.Inspect, CleanupOutcome.NotRequired));
        }
        finally { EndGeneration(active, invalidate); }
        if (invalidate || _lifetime.IsCancellationRequested)
        {
            var code = outcome.Failure?.Code ?? InferenceFailureCode.InvalidSessionState;
            outcome = InferenceOutcome<T>.Failed(new(code, InferenceOperation.Inspect, await InvalidateAsync().ConfigureAwait(false)));
        }
        return outcome;
    }

    private static object InspectedCompletionBody(GenerationRequest request, int[] tokens, GenerationInspectionOptions? inspection)
    {
        object ordinary = CompletionBody(request, tokens, false);
        if (inspection is null || inspection.CandidateCount == 0) return ordinary;
        var properties = JsonSerializer.SerializeToElement(ordinary).EnumerateObject().ToDictionary(p => p.Name, p => (object)p.Value);
        properties.Add("n_probs", inspection.CandidateCount);
        properties.Add("post_sampling_probs", false);
        return properties;
    }

    private GenerationObservations ReadObservations(JsonElement root, GenerationRequest request, GenerationInspectionOptions options,
        GenerationResult generation, TimeSpan elapsed)
    {
        var candidates = ReadOptional<IReadOnlyList<CandidateStep>>(options.CandidateCount > 0, root.TryGetProperty("completion_probabilities", out var probabilities), () =>
        {
            var settings = root.GetProperty("generation_settings");
            Require(!settings.GetProperty("post_sampling_probs").GetBoolean() && settings.GetProperty("n_probs").GetInt32() == options.CandidateCount);
            Require(probabilities.GetArrayLength() <= InspectionLimits.MaximumProbabilitySteps && probabilities.GetArrayLength() <= generation.ObservedOutputTokens);
            // A partial list of steps is not silently described as observations for every generated token.
            Require(probabilities.GetArrayLength() == generation.ObservedOutputTokens);
            var steps = new List<CandidateStep>();
            foreach (var step in probabilities.EnumerateArray())
            {
                var top = step.GetProperty("top_logprobs");
                Require(top.GetArrayLength() <= options.CandidateCount);
                steps.Add(new(ReadCandidate(step), top.EnumerateArray().Select(ReadCandidate)));
            }
            return steps.AsReadOnly();
        });
        var timings = ReadOptional(options.CollectTimings, root.TryGetProperty("timings", out var native), () =>
        {
            int prompt = native.GetProperty("prompt_n").GetInt32(), generated = native.GetProperty("predicted_n").GetInt32();
            Require(prompt >= 0 && prompt <= generation.ObservedPromptTokens && generated == generation.ObservedOutputTokens);
            return new RuntimeTimings(prompt, native.GetProperty("prompt_ms").GetDouble(), generated, native.GetProperty("predicted_ms").GetDouble(),
                OptionalDouble(native, "prompt_per_second"), OptionalDouble(native, "predicted_per_second"),
                native.TryGetProperty("cache_n", out var cache) ? cache.GetInt32() : null);
        });
        if (candidates.Availability == ObservationAvailability.Available) SetCapability(RuntimeCapability.CandidateProbabilities, CapabilityAvailability.Available);
        if (timings.Availability == ObservationAvailability.Available) SetCapability(RuntimeCapability.Timings, CapabilityAvailability.Available);
        return new(request.Sampling, candidates, timings,
            InspectionObservation<ApplicationElapsed>.Available(new(elapsed), ObservationSource.ApplicationMeasured));
    }

    private static CandidateToken ReadCandidate(JsonElement item)
    {
        var bytes = item.GetProperty("bytes");
        Require(bytes.GetArrayLength() <= InspectionLimits.MaximumTextUtf8Bytes);
        return new(item.GetProperty("id").GetInt32(), item.GetProperty("token").GetString()!,
            bytes.EnumerateArray().Select(b => b.GetByte()), item.GetProperty("logprob").GetDouble());
    }
    private static double? OptionalDouble(JsonElement item, string key) => item.TryGetProperty(key, out var value) ? value.GetDouble() : null;
    private static InspectionObservation<T> ReadOptional<T>(bool requested, bool present, Func<T> read) where T : class
    {
        if (!requested) return InspectionObservation<T>.Unavailable(ObservationAbsence.NotRequested);
        if (!present) return InspectionObservation<T>.Unavailable(ObservationAbsence.NotReported);
        try { return InspectionObservation<T>.Available(read(), ObservationSource.RuntimeReported); }
        catch (Exception error) when (error is AdapterFault or ArgumentException or InvalidOperationException or KeyNotFoundException or FormatException or OverflowException)
        { return InspectionObservation<T>.Unavailable(ObservationAbsence.Malformed); }
    }
}
