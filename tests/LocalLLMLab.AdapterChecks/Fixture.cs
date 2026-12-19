using System.Text.Json;
using LocalLLMLab.Application.Connectivity;
using LocalLLMLab.Application.Processes;
using LocalLLMLab.Infrastructure.Inference;

namespace LocalLLMLab.AdapterChecks;

internal sealed class Fixture : IProtectedLocalProcessLauncher, IManagedLocalSession
{
    internal Func<LocalRequest, CancellationToken, IAsyncEnumerable<string>>? Streaming { get; set; }
    internal Func<LocalRequest, CancellationToken, Task<LocalReply?>>? ReplyOverride { get; set; }
    internal Func<LocalRequest, LocalReply, LocalReply>? CompletionTransform { get; set; }
    public IAsyncEnumerable<string> StreamAsync(LocalRequest request, CancellationToken cancellationToken = default) =>
        Streaming?.Invoke(request, cancellationToken) ?? throw new EndpointSecurityException("stream-unavailable");
    internal ProcessLaunchRequest? Launch;
    internal LocalEndpointOptions? Options;
    internal readonly List<LocalRequest> Requests = [];
    internal TaskCompletionSource Started = new(TaskCreationOptions.RunContinuationsAsynchronously);
    internal TaskCompletionSource<int> Exit = new(TaskCreationOptions.RunContinuationsAsynchronously);
    internal string Mode = "ok";
    internal int PromptCount = 8, Stops, Disposals;
    internal int? ObservedContext { get; set; }
    internal Func<CancellationToken, Task>? BeforeStart { get; set; }
    public int ProcessId => 123;
    public int Port => 1234;
    public async Task<IProtectedLocalSession> StartAsync(ProcessLaunchRequest request, LocalEndpointOptions? options = null, CancellationToken cancellationToken = default)
    {
        Launch = request; Options = options;
        if (BeforeStart is not null) await BeforeStart(cancellationToken);
        if (Mode == "startup") throw new EndpointSecurityException("startup");
        return this;
    }
    private static LocalReply Reply(object body) => new(200, JsonSerializer.Serialize(body));
    public async Task<LocalReply> SendAsync(LocalRequest request, CancellationToken cancellationToken = default)
    {
        Requests.Add(request);
        if (ReplyOverride is not null && await ReplyOverride(request, cancellationToken) is LocalReply overridden) return overridden;
        if (request.Path == "/props")
            return Reply(new
            {
                build_info = Mode == "build" ? "unsupported" : "b12858-bf062c601", total_slots = 1,
                model_path = Launch!.Arguments[1], chat_template = "fixture",
                chat_template_caps = new { supports_string_content = true, supports_system_role = true },
                default_generation_settings = new
                {
                    n_ctx = ObservedContext ?? int.Parse(Launch.Arguments[8]),
                    @params = new { samplers = new[] { "top_k", "top_p", "min_p", "temperature" } }
                }
            });
        if (request.Path == "/apply-template") return Reply(new { prompt = "private rendered template" });
        if (request.Path == "/tokenize") return Reply(new { tokens = Enumerable.Range(10, PromptCount).ToArray() });
        if (request.Path != "/completion") throw new InvalidOperationException("Unexpected fixture route.");
        Started.TrySetResult();
        if (Mode is "wait" or "exit")
        {
            if (Mode == "exit") Exit.TrySetResult(1);
            await Task.Delay(Timeout.Infinite, cancellationToken);
        }
        if (Mode == "transport") throw new EndpointSecurityException("transport-fixture");
        if (Mode == "bad-json") return new(200, "PRIVATE_MARKER");
        using var body = JsonDocument.Parse(request.JsonBody!);
        var selected = body.RootElement;
        var completion = Reply(new
        {
            content = "PRIVATE_MARKER", stop = true, truncated = Mode == "truncated",
            tokens_predicted = Mode == "excess" ? 1000 : 2,
            tokens_evaluated = Mode == "prompt-mismatch" ? 0 : PromptCount,
            generation_settings = new
            {
                n_predict = selected.GetProperty("n_predict").GetInt32(), max_tokens = selected.GetProperty("n_predict").GetInt32(),
                temperature = selected.GetProperty("temperature").GetDouble(), top_p = selected.GetProperty("top_p").GetDouble(),
                min_p = selected.GetProperty("min_p").GetDouble(), top_k = selected.GetProperty("top_k").GetInt32(),
                seed = selected.GetProperty("seed").GetUInt32(), samplers = new[] { "top_k", "top_p", "min_p", "temperature" }
            }, stop_type = Mode == "bad-stop" ? "unknown" : "limit"
        });
        return CompletionTransform?.Invoke(request, completion) ?? completion;
    }
    public Task<int> WaitForExitAsync(CancellationToken cancellationToken = default) => Exit.Task.WaitAsync(cancellationToken);
    public Task<ProcessShutdownResult> ShutdownAsync(ProcessShutdownOptions options, CancellationToken cancellationToken = default)
    { Stops++; Exit.TrySetResult(0); return Task.FromResult(new ProcessShutdownResult(0, true)); }
    public ValueTask DisposeAsync()
    {
        Disposals++;
        if (Mode == "cleanup") throw new EndpointSecurityException("credential-cleanup");
        return ValueTask.CompletedTask;
    }
}
