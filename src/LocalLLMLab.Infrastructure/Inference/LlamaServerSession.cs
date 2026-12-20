using System.Text.Json;
using System.Diagnostics;
using LocalLLMLab.Application.Connectivity;
using LocalLLMLab.Application.Inference;
using LocalLLMLab.Application.Processes;
using LocalLLMLab.Core.Inference;
using LocalLLMLab.Infrastructure.Processes;

namespace LocalLLMLab.Infrastructure.Inference;

internal sealed partial class LlamaServerSession : IInferenceSession
{
    private static readonly ProcessShutdownOptions DefaultStop = new(TimeSpan.Zero, TimeSpan.FromSeconds(5));
    private static readonly string[] Samplers = ["top_k", "top_p", "min_p", "temperature"];
    private readonly IManagedLocalSession _endpoint;
    private readonly FileStream _executable, _model;
    private readonly string _directory;
    private readonly Action _release;
    private readonly object _gate = new();
    private readonly CancellationTokenSource _lifetime = new();
    private readonly CancellationTokenSource _expedite = new();
    private Task<InferenceOutcome<ProcessShutdownResult>>? _stop;
    private TaskCompletionSource? _active;
    private object? _pendingDelivery;
    private RuntimeSessionState _state = RuntimeSessionState.Ready;
    private bool _closed;
    private string _selectedTemplate = "";

    internal LlamaServerSession(RuntimeIdentity runtime, ModelLoadConfiguration configuration, IManagedLocalSession endpoint,
        FileStream executable, FileStream model, string directory, Action release)
    {
        Runtime = runtime; RequestedConfiguration = configuration; _endpoint = endpoint;
        _executable = executable; _model = model; _directory = directory; _release = release;
        EffectiveSettings = new(configuration.Context, configuration.Cpu);
        VerifiedRuntimeArtifact = InspectionObservation<LocalArtifactIdentity>.Available(runtime.Executable, ObservationSource.ApplicationMeasured);
        VerifiedModelArtifact = InspectionObservation<LocalArtifactIdentity>.Available(configuration.Model.Artifact, ObservationSource.ApplicationMeasured);
    }
    public InspectionObservation<string> RuntimeBuild { get; private set; } = InspectionObservation<string>.Unavailable(ObservationAbsence.NotReported);
    public InspectionObservation<LocalArtifactIdentity> VerifiedRuntimeArtifact { get; }
    public InspectionObservation<LocalArtifactIdentity> VerifiedModelArtifact { get; }
    public RuntimeIdentity Runtime { get; }
    public ModelLoadConfiguration RequestedConfiguration { get; }
    public EffectiveLoadSettings EffectiveSettings { get; }
    public ContextCapacity? ObservedContext { get; private set; }
    public RuntimeCapabilities Capabilities { get; private set; } = new(new Dictionary<RuntimeCapability, CapabilityAvailability>());
    public RuntimeSessionState State { get { lock (_gate) return _state; } }

    internal async Task InitialiseAsync(CancellationToken token)
    {
        using var props = await GetAsync("/props", null, token).ConfigureAwait(false);
        var root = props.RootElement;
        Require(root.GetProperty("build_info").GetString() == "b12858-bf062c601", InferenceFailureCode.UnsupportedCapability);
        RuntimeBuild = InspectionObservation<string>.Available(root.GetProperty("build_info").GetString()!, ObservationSource.RuntimeReported);
        Require(root.GetProperty("total_slots").GetInt32() == 1);
        Require(Path.GetFullPath(root.GetProperty("model_path").GetString()!).Equals(
            Path.GetFullPath(RequestedConfiguration.Model.Artifact.Path), StringComparison.OrdinalIgnoreCase));
        int context = root.GetProperty("default_generation_settings").GetProperty("n_ctx").GetInt32();
        Require(context == RequestedConfiguration.Context.Tokens, InferenceFailureCode.InvalidConfiguration);
        ObservedContext = new(context);
        Require(!string.IsNullOrWhiteSpace(root.GetProperty("chat_template").GetString()), InferenceFailureCode.UnsupportedCapability);
        _selectedTemplate = root.GetProperty("chat_template").GetString()!;
        Require(root.GetProperty("chat_template_caps").GetProperty("supports_string_content").GetBoolean() &&
            root.GetProperty("chat_template_caps").GetProperty("supports_system_role").GetBoolean(), InferenceFailureCode.UnsupportedCapability);
        var availableSamplers = root.GetProperty("default_generation_settings").GetProperty("params").GetProperty("samplers")
            .EnumerateArray().Select(value => value.GetString()).ToArray();
        Require(Samplers.All(s => availableSamplers.Contains(s)), InferenceFailureCode.UnsupportedCapability);
        // Probe only admission capabilities. Do not claim optional observations from upstream documentation.
        _ = await PromptTokensAsync([new(ConversationRole.User, "")], token).ConfigureAwait(false);
        Capabilities = new(new Dictionary<RuntimeCapability, CapabilityAvailability>
        {
            [RuntimeCapability.Tokenisation] = CapabilityAvailability.Available,
            [RuntimeCapability.TemplateInspection] = CapabilityAvailability.Available
        });
    }

    internal void ObserveExit() => _ = ObserveExitAsync();
    private async Task ObserveExitAsync()
    {
        try
        {
            await _endpoint.WaitForExitAsync(_lifetime.Token).ConfigureAwait(false);
            lock (_gate) { if (_stop is not null) return; _state = RuntimeSessionState.Faulted; }
            await InvalidateAsync().ConfigureAwait(false);
        }
        catch (OperationCanceledException) { }
        catch { await InvalidateAsync().ConfigureAwait(false); }
    }

    private async Task<JsonDocument> GetAsync(string path, object? body, CancellationToken token)
    {
        var reply = await _endpoint.SendAsync(new(path, body is null ? LocalRequestMethod.Get : LocalRequestMethod.Post,
            body is null ? null : JsonSerializer.Serialize(body)), token).ConfigureAwait(false);
        if (reply.StatusCode != 200)
            throw new AdapterFault(reply.StatusCode == 400 ? InferenceFailureCode.InvalidConfiguration : InferenceFailureCode.TransportFailure);
        return JsonDocument.Parse(reply.Content);
    }

    private async Task<int[]> PromptTokensAsync(IReadOnlyList<ConversationMessage> messages, CancellationToken token) =>
        (await EncodePromptAsync(messages, token).ConfigureAwait(false)).Encoding.Tokens.ToArray();

    private async Task<(string Prompt, TokenisationResult Encoding)> EncodePromptAsync(IReadOnlyList<ConversationMessage> messages, CancellationToken token)
    {
        long bytes = 0;
        if (messages.Count > InspectionLimits.MaximumMessages) throw new AdapterFault(InferenceFailureCode.InvalidConfiguration);
        foreach (var message in messages)
        {
            InspectionLimits.ValidateText(message.Content);
            bytes += System.Text.Encoding.UTF8.GetByteCount(message.Content);
        }
        if (bytes > InspectionLimits.MaximumTextUtf8Bytes) throw new AdapterFault(InferenceFailureCode.InvalidConfiguration);
        using var template = await GetAsync("/apply-template", new
        {
            messages = messages.Select(m => new { role = m.Role.ToString().ToLowerInvariant(), content = m.Content }),
            add_generation_prompt = true
        }, token).ConfigureAwait(false);
        string prompt = template.RootElement.GetProperty("prompt").GetString() ?? throw new AdapterFault(InferenceFailureCode.InvalidRuntimeResponse);
        var encoding = await TokeniseCoreAsync(prompt, true, true, false, token).ConfigureAwait(false);
        Require(encoding.Count > 0);
        return (prompt, encoding);
    }

    public Task<InferenceOutcome<GenerationResult>> GenerateAsync(GenerationRequest request, CancellationToken cancellationToken = default) =>
        GenerateCoreAsync(request, null, cancellationToken);

    public Task<InferenceOutcome<GenerationResult>> GenerateInspectedAsync(GenerationRequest request, GenerationInspectionOptions options, CancellationToken cancellationToken = default)
    {
        if (options is null) return Task.FromResult(GenerationFailure(InferenceFailureCode.InvalidConfiguration, CleanupOutcome.NotRequired));
        return GenerateCoreAsync(request, options, cancellationToken);
    }

    public async Task<RecordedGeneration> GenerateRecordedAsync(GenerationRequest request, ExecutionCaptureOptions capture,
        GenerationInspectionOptions? inspection = null, CancellationToken cancellationToken = default)
    {
        var builder = new ExecutionRecordBuilder(this, request, inspection is null ? ExecutionMode.NonStreaming : ExecutionMode.Inspected, capture);
        var outcome = await GenerateCoreAsync(request, inspection, cancellationToken, builder).ConfigureAwait(false);
        return new(outcome, builder.Complete(outcome));
    }

    private async Task<InferenceOutcome<GenerationResult>> GenerateCoreAsync(GenerationRequest request, GenerationInspectionOptions? inspection,
        CancellationToken cancellationToken, ExecutionRecordBuilder? record = null)
    {
        if (!TryBeginGeneration(cancellationToken, out var active, out var deadline, out var rejection))
            return GenerationFailure(rejection, CleanupOutcome.NotRequired);
        bool invalidate = false;
        InferenceOutcome<GenerationResult> outcome;
        using var deadlineScope = deadline;
        long started = inspection is null ? 0 : Stopwatch.GetTimestamp();
        try
        {
            ArgumentNullException.ThrowIfNull(request);
            if (inspection?.CandidateCount > 0 && request.OutputLimit.Tokens > InspectionLimits.MaximumProbabilitySteps)
                throw new AdapterFault(InferenceFailureCode.InvalidConfiguration);
            int[] tokens = await PrepareGenerationAsync(request, deadline, record).ConfigureAwait(false);
            record?.MarkGenerationStarted();
            using var result = await GetAsync("/completion", InspectedCompletionBody(request, tokens, inspection), deadline.Token).ConfigureAwait(false);
            deadline.Token.ThrowIfCancellationRequested();
            var generation = ValidateTerminal(result.RootElement, request, tokens.Length);
            if (inspection is not null)
            {
                var observations = ReadObservations(result.RootElement, request, inspection, generation, Stopwatch.GetElapsedTime(started));
                generation = new(generation.Content, generation.TerminationReason, generation.OutputLimit,
                    generation.ObservedOutputTokens, generation.ObservedPromptTokens, observations);
            }
            outcome = InferenceOutcome<GenerationResult>.Success(generation);
        }
        catch (Exception error)
        {
            var code = FailureCode(error, cancellationToken, deadline);
            invalidate = NeedsInvalidation(code);
            outcome = GenerationFailure(code, CleanupOutcome.NotRequired);
        }
        finally { EndGeneration(active, invalidate); }
        return await FinishGenerationAsync(outcome, invalidate).ConfigureAwait(false);
    }

    private bool TryBeginGeneration(CancellationToken cancellationToken, out TaskCompletionSource active,
        out CancellationTokenSource deadline, out InferenceFailureCode rejection, RuntimeSessionState operationState = RuntimeSessionState.Generating)
    {
        lock (_gate)
        {
            rejection = _state is RuntimeSessionState.Generating or RuntimeSessionState.Inspecting ? InferenceFailureCode.SessionBusy : InferenceFailureCode.InvalidSessionState;
            active = null!; deadline = null!;
            if (_state != RuntimeSessionState.Ready || _stop is not null) return false;
            _state = operationState;
            _active = active = new(TaskCreationOptions.RunContinuationsAsynchronously);
            deadline = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, _lifetime.Token);
            return true;
        }
    }

    private async Task<int[]> PrepareGenerationAsync(GenerationRequest request, CancellationTokenSource deadline, ExecutionRecordBuilder? record = null)
    {
        ArgumentNullException.ThrowIfNull(request);
        WindowsProcessLauncher.ValidateTimeout(request.Timeout, false);
        deadline.CancelAfter(request.Timeout);
        request.ValidateFor(EffectiveSettings.Context);
        ValidateSampling(request.Sampling);
        deadline.Token.ThrowIfCancellationRequested();
        var (prompt, encoding) = await EncodePromptAsync(request.Messages, deadline.Token).ConfigureAwait(false);
        var preparation = new PromptInspection(prompt, encoding, EffectiveSettings.Context, request.OutputLimit);
        record?.CapturePreparation(preparation, _selectedTemplate);
        if (preparation.Admission == ContextAdmission.CapacityExceeded)
            throw new AdapterFault(InferenceFailureCode.ContextCapacityExceeded);
        return encoding.Tokens.ToArray();
    }

    private static object CompletionBody(GenerationRequest request, int[] tokens, bool stream) => new
    {
        prompt = tokens, n_predict = request.OutputLimit.Tokens, stream,
        temperature = request.Sampling.Temperature, top_p = request.Sampling.TopP, top_k = request.Sampling.TopK, min_p = request.Sampling.MinP,
        seed = request.Sampling.Seed ?? uint.MaxValue, samplers = Samplers, cache_prompt = false,
        ignore_eos = false, stop = Array.Empty<string>(), id_slot = 0
    };

    private static GenerationResult ValidateTerminal(JsonElement root, GenerationRequest request, int promptTokens, string? streamedContent = null)
    {
            var sampling = request.Sampling;
            Require(root.GetProperty("stop").GetBoolean() && !root.GetProperty("truncated").GetBoolean());
            Require(root.GetProperty("tokens_evaluated").GetInt32() == promptTokens);
            var selected = root.GetProperty("generation_settings");
            Require(selected.GetProperty("n_predict").GetInt32() == request.OutputLimit.Tokens);
            Require(selected.GetProperty("max_tokens").GetInt32() == request.OutputLimit.Tokens);
            Require(EqualFloat(selected.GetProperty("temperature").GetDouble(), sampling.Temperature) &&
                EqualFloat(selected.GetProperty("top_p").GetDouble(), sampling.TopP) &&
                EqualFloat(selected.GetProperty("min_p").GetDouble(), sampling.MinP) && selected.GetProperty("top_k").GetInt32() == sampling.TopK);
            Require(selected.GetProperty("samplers").EnumerateArray().Select(s => s.GetString()).SequenceEqual(Samplers));
            if (sampling.Seed is uint seed) Require(selected.GetProperty("seed").GetUInt32() == seed);
            string? stopType = root.GetProperty("stop_type").GetString();
            var reason = stopType switch
            {
                "eos" => GenerationTerminationReason.EndOfSequence,
                "word" => GenerationTerminationReason.StopSequence,
                "limit" => GenerationTerminationReason.OutputTokenLimit,
                _ => throw new AdapterFault(InferenceFailureCode.InvalidRuntimeResponse)
            };
            int count = root.GetProperty("tokens_predicted").GetInt32();
            Require(count >= 0 && count <= request.OutputLimit.Tokens);
            return new(streamedContent ?? root.GetProperty("content").GetString()!, reason, request.OutputLimit, count,
                root.GetProperty("tokens_evaluated").GetInt32());
    }

    private InferenceFailureCode FailureCode(Exception error, CancellationToken caller, CancellationTokenSource deadline) =>
        caller.IsCancellationRequested ? InferenceFailureCode.Cancelled : _lifetime.IsCancellationRequested
            ? InferenceFailureCode.InvalidSessionState : deadline.IsCancellationRequested ? InferenceFailureCode.DeadlineExceeded
            : LlamaServerRuntime.Classify(error);

    private static bool NeedsInvalidation(InferenceFailureCode code) =>
        code is not (InferenceFailureCode.InvalidConfiguration or InferenceFailureCode.UnsupportedCapability or InferenceFailureCode.ContextCapacityExceeded);

    private void EndGeneration(TaskCompletionSource active, bool invalidate, object? deliveryOwner = null)
    {
        lock (_gate)
        {
            if (_stop is null) _state = invalidate ? RuntimeSessionState.Faulted : deliveryOwner is not null
                ? RuntimeSessionState.Generating : RuntimeSessionState.Ready;
            _pendingDelivery = deliveryOwner;
            _active = null;
            active.TrySetResult();
        }
    }

    private void CompleteStreamDelivery(object owner)
    {
        lock (_gate)
        {
            if (!ReferenceEquals(_pendingDelivery, owner)) return;
            _pendingDelivery = null;
            if (_stop is null && _state == RuntimeSessionState.Generating) _state = RuntimeSessionState.Ready;
        }
    }

    private async Task<InferenceOutcome<GenerationResult>> FinishGenerationAsync(InferenceOutcome<GenerationResult> outcome, bool invalidate)
    {
        if (invalidate)
        {
            var cleanup = await InvalidateAsync().ConfigureAwait(false);
            outcome = GenerationFailure(outcome.Failure!.Code, cleanup);
        }
        else if (_lifetime.IsCancellationRequested)
        {
            var cleanup = await InvalidateAsync().ConfigureAwait(false);
            outcome = GenerationFailure(InferenceFailureCode.InvalidSessionState, cleanup);
        }
        return outcome;
    }

    private static void ValidateSampling(SamplingSettings settings)
    {
        if (settings.Seed == uint.MaxValue) throw new AdapterFault(InferenceFailureCode.UnsupportedCapability);
        foreach (double value in new[] { settings.Temperature, settings.TopP, settings.MinP })
            if (!float.IsFinite((float)value) || value > 0 && (float)value == 0)
                throw new AdapterFault(InferenceFailureCode.UnsupportedCapability);
    }
    private static bool EqualFloat(double observed, double requested) => double.IsFinite(observed) &&
        Math.Abs(observed - (float)requested) <= Math.Abs((float)requested) * 1e-6;
    private static void Require(bool condition, InferenceFailureCode code = InferenceFailureCode.InvalidRuntimeResponse)
    { if (!condition) throw new AdapterFault(code); }
    private static InferenceOutcome<GenerationResult> GenerationFailure(InferenceFailureCode code, CleanupOutcome cleanup) =>
        InferenceOutcome<GenerationResult>.Failed(new(code, InferenceOperation.Generate, cleanup));

    internal async Task<CleanupOutcome> InvalidateAsync()
    {
        lock (_gate) if (_stop is null) _state = RuntimeSessionState.Faulted;
        var result = await StopAsync(DefaultStop).ConfigureAwait(false);
        return result.Succeeded ? CleanupOutcome.Completed : CleanupOutcome.Failed;
    }

    public Task<InferenceOutcome<ProcessShutdownResult>> StopAsync(ProcessShutdownOptions options, CancellationToken cancellationToken = default)
    {
        try
        {
            ArgumentNullException.ThrowIfNull(options);
            WindowsProcessLauncher.ValidateTimeout(options.GracePeriod, true);
            WindowsProcessLauncher.ValidateTimeout(options.TerminationTimeout, false);
        }
        catch (ArgumentException)
        {
            return Task.FromResult(InferenceOutcome<ProcessShutdownResult>.Failed(new(InferenceFailureCode.InvalidConfiguration, InferenceOperation.Stop, CleanupOutcome.NotRequired)));
        }
        TaskCompletionSource<InferenceOutcome<ProcessShutdownResult>>? start = null;
        Task<InferenceOutcome<ProcessShutdownResult>> task;
        bool faulted = false;
        lock (_gate)
        {
            if (_stop is null)
            {
                faulted = _state == RuntimeSessionState.Faulted;
                _state = RuntimeSessionState.Stopping;
                start = new(TaskCreationOptions.RunContinuationsAsynchronously);
                _stop = start.Task;
            }
            task = _stop;
        }
        if (start is not null) _ = StopCoreAsync(start, options, faulted);
        return WaitStopAsync(task, cancellationToken);
    }

    private async Task<InferenceOutcome<ProcessShutdownResult>> WaitStopAsync(Task<InferenceOutcome<ProcessShutdownResult>> task, CancellationToken token)
    {
        using var registration = token.Register(() => { lock (_gate) if (!_closed) _expedite.Cancel(); });
        var result = await task.ConfigureAwait(false);
        return token.IsCancellationRequested && result.Succeeded
            ? InferenceOutcome<ProcessShutdownResult>.Failed(new(InferenceFailureCode.Cancelled, InferenceOperation.Stop, CleanupOutcome.Completed)) : result;
    }

    private async Task StopCoreAsync(TaskCompletionSource<InferenceOutcome<ProcessShutdownResult>> completion, ProcessShutdownOptions options, bool faulted)
    {
        bool cleaned = true;
        ProcessShutdownResult? stopped = null;
        try
        {
            _lifetime.Cancel();
            try { stopped = await _endpoint.ShutdownAsync(options, _expedite.Token).ConfigureAwait(false); } catch { cleaned = false; }
            try { await _endpoint.DisposeAsync().ConfigureAwait(false); } catch { cleaned = false; }
            Task? active;
            lock (_gate) active = _active?.Task;
            if (active is not null)
                try { await active.WaitAsync(TimeSpan.FromSeconds(5)).ConfigureAwait(false); } catch { cleaned = false; }
        }
        catch { cleaned = false; }
        finally
        {
            try { _executable.Dispose(); _model.Dispose(); } catch { cleaned = false; }
            // Remove only known empty directories: never recursively delete native-created or external data.
            foreach (string cache in new[] { "LLAMA_CACHE", "HF_HOME", "XDG_CACHE_HOME", "LOCALAPPDATA", "APPDATA" })
                try { Directory.Delete(Path.Combine(_directory, cache), false); } catch (IOException) { } catch { cleaned = false; }
            try { Directory.Delete(_directory, false); } catch (IOException) { } catch { cleaned = false; }
            lock (_gate)
            {
                _state = faulted || !cleaned ? RuntimeSessionState.Faulted : RuntimeSessionState.Stopped;
                _closed = true;
                _lifetime.Dispose(); _expedite.Dispose();
            }
            if (cleaned) _release();
        }
        completion.TrySetResult(cleaned && stopped is not null ? InferenceOutcome<ProcessShutdownResult>.Success(stopped)
            : InferenceOutcome<ProcessShutdownResult>.Failed(new(InferenceFailureCode.CleanupFailed, InferenceOperation.Stop, CleanupOutcome.Failed)));
    }
    public async ValueTask DisposeAsync()
    {
        var result = await StopAsync(DefaultStop).ConfigureAwait(false);
        if (!result.Succeeded) throw new InvalidOperationException("Managed inference cleanup failed.");
    }
}
