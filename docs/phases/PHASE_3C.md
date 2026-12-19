# Phase 3C: streaming inference and cancellation

Implemented and verified on 2026-12-18 following owner acceptance of Phase 3B. [ROADMAP.md](../../ROADMAP.md) owns status; [ARCHITECTURE.md](../ARCHITECTURE.md) owns the current boundary descriptions. Existing runtime/artifact, lifecycle and endpoint evidence is reused.

## Delivered functionality

- `IInferenceSession.GenerateStreamingAsync` returns `IAsyncEnumerable<GenerationStreamEvent>`. `Text.Content` is partial private output. `Terminal.Outcome` carries either the validated full `GenerationResult` or a structured failure/cancellation with cleanup classification. Core's existing counts and termination reasons are reused. Chunks are text deliveries, not a token measurement. Formatting excludes text and raw protocol data.
- The adapter shares Phase 3B exact template/token admission, allowlisted sampling/output-limit translation, terminal validation and generation lifecycle helpers. The same admitted token array is sent to native completion with `stream=true` and a mandatory positive `n_predict`; there is no re-templating, silent truncation or startup-ceiling assumption. Native terminal settings, prompt/output counts, stop reason and non-truncation must validate. The completed result reconstructs incremental content, including any final-event text.
- A single-item channel imposes asynchronous backpressure. At most one text item is queued and one event is held by the producer; partial text also accumulates into a result bounded to 4 Mi characters. The active deadline covers admission, network reads and blocked writes. Stream delivery keeps the session busy until its terminal outcome is offered, preventing a new request from overlapping pending stream delivery. Capabilities remain evidence-based: streaming becomes available after validated success.
- The existing protected HTTP client now reads native SSE incrementally through an internal method. Fixed origin, explicit authentication, exact live listener/connection ownership, request limit guards, HTTP/1.1, proxy/redirect denial, credential handling and deterministic ownership are reused. Request validation, message creation and response opening are shared with non-streaming transport.
- The data-only SSE parser accepts LF/CRLF, data lines and comments; it handles fragmented network reads and UTF-8 characters with strict decoding. Raw event bytes are capped at **64 KiB**, cumulative response bytes at **4 MiB** for the adapter, and the input block at **4 KiB**. Oversized comments/lines also consume those limits. Wrong status/content type, unexpected fields, invalid UTF-8, incomplete events and credential echoes fail safely. No HTTP response or raw route becomes part of the public inference API.
- Native terminal JSON plus complete HTTP-body consumption is required for success; EOF or `[DONE]` alone never suffices. A terminal event followed by unexpected data also fails. Until terminal success, delivered text remains partial, even if it looks complete.
- Cancellation, timeout, early enumerator disposal, runtime exit and ambiguous stream failures invalidate and terminate the owned session. No retry or speculative recovery is attempted. A separate explicit load is required afterward. The producer releases its active-operation marker before awaiting shared cleanup, avoiding a stop/drain cycle. Transport cancellation disposes the response and releases its active lease even if its consumer is paused at a yielded event. Unconfirmed cleanup retains the single-model gate.

## Consumer contract

Use `await foreach` to consume the stream. Breaking out of that loop awaits enumerator disposal, which cancels and awaits cleanup when completion has not been delivered. Manual iteration must use `await using`:

```csharp
await using var reader = session.GenerateStreamingAsync(request, cancellationToken)
    .GetAsyncEnumerator();
while (await reader.MoveNextAsync())
{
    switch (reader.Current)
    {
        case GenerationStreamEvent.Text partial:
            HandlePrivatePartialText(partial.Content);
            break;
        case GenerationStreamEvent.Terminal terminal:
            HandleTerminalOutcome(terminal.Outcome);
            break;
    }
}
```

The handlers belong to the caller; partial text must not be logged or treated as a successful saved response. Handle cancellation through the terminal failure outcome when continuing enumeration. Early disposal intentionally ends delivery, so no terminal event can be delivered afterward; disposal still awaits cleanup and throws a fixed private-content-safe error if cleanup cannot be confirmed. No generation starts until enumeration begins. Merely dropping an enumerator is not the supported disposal contract. Deadlines continue independently while an active producer is blocked by a slow consumer; they do not measure the time a caller spends processing an already completed result. Generated text remains untrusted data with no execution authority.

## Focused verification

Automated on Windows x64 with .NET SDK 10.0.400:

```powershell
dotnet restore LocalLLMLab.slnx --configfile tests/LocalLLMLab.StreamingChecks/NuGet.Config
dotnet build LocalLLMLab.slnx --no-restore -m:1
dotnet run --project tests/LocalLLMLab.StreamingChecks --no-build --no-restore -- . --runtime
dotnet run --project tests/LocalLLMLab.StreamingChecks --no-build --no-restore -- .
dotnet run --project tests/LocalLLMLab.AdapterChecks --no-build --no-restore -- .
dotnet run --project tests/LocalLLMLab.EndpointChecks --no-build --no-restore -- . --local-only
```

Restore used cleared package/audit sources; no packages were added. Solution build passed with **zero warnings/errors**. The streaming runner's pinned integration run passed **224 assertions**, covering parser, adapter, actual protected-process HTTP fixtures and the bounded pinned integration. The final fixture-only run passed **203 assertions**, including the added early-disposal cleanup-failure signal and retained model gate; this last failure-path change did not repeat native inference. The existing adapter runner passed **104 synthetic assertions**, confirming preserved non-streaming lifecycle and fail-closed cleanup. The focused existing endpoint checks passed for authentication/credential lifetime, exact connection ownership, destination/redirect/proxy guards, explicit generation limits, safe errors, timeout/cancellation and concurrent disposal. Its `--local-only` option selects only that changed shared transport scope; it does not rerun provisioning, containment, external connectivity or the prior runtime smoke.

Streaming fixtures verify fragmented UTF-8 and LF/CRLF/multiline framing, early incremental delivery, text reconstruction, chunks differing from token counts, exact admission, mandatory output bounds, valid terminal settings/counts, missing/malformed/duplicate terminal events, oversized events/cumulative responses, slow-consumer prefetch and independent deadline cleanup, pre-cancellation, cancellation after a chunk, early disposal, busy rejection in both directions, pending-terminal busy enforcement, runtime exit, concurrent stop/disposal and private-content-safe diagnostics. Real protected socket fixtures additionally exercise content-type rejection, credential echo suppression, incomplete framing, response limits and cleanup while an iterator is paused.

The pinned CPU server and Qwen2.5-0.5B-Instruct Q4_K_M identities/hashes are unchanged from [Phase 3B evidence](PHASE_3B.md). Integration uses context 1024, two inference/batch threads, seed 42 and explicit bounds:

- A successful **8-token** stream yields **8 text chunks**, reports **38 prompt tokens / 8 output tokens**, and terminates at the output limit. Incremental events precede the terminal event; their concatenation equals the completed result. A separate **2-token non-streaming** request then succeeds on the same session before explicit stop. The observed equal chunk/token counts in this one run are not a general correspondence.
- A fresh explicit load starts a request bounded to **128 output tokens** and cancels after receiving text. It returns `Cancelled`, cleanup `Completed`, and a faulted session. There is no automatic reuse or reload.
- Both sessions verify exact recorded process exit, absence of their owned listeners, credential removal and exclusive reopening of both runtime executable and model, confirming pin release. Final test-workspace inspection finds no credential files. The protected synthetic sessions also clean their credentials/listeners. No private prompt/output or raw native response is persisted as evidence.

## Limits and deferred work

This remains the assessed Windows CPU/b12858 integration and the existing Phase 3B artifact/dependency trust assumptions. Unknown protocols, malformed events, event/response limit exhaustion and interrupted streams fail closed; a large valid request may therefore be rejected by the explicit transport bounds. Native shutdown still uses the accepted bounded owned-job fallback, not an invented graceful protocol. There is no automatic cancellation recovery. Known empty session directories are removed; ignored synthetic fixtures can remain beneath `temp/streaming-*`.

The completed response is accumulated only within the stated bound; streaming does not provide unlimited output storage. Consumer code must obey asynchronous disposal and protect explicit content access/serialisation. No UI, persistence, catalogue, hardware recommendations, public token/template/probability/timing inspection or OS network isolation is introduced. Phase 8 independently disconnected acceptance remains unverified. No runtime, firewall or execution policy was changed, and no unrelated Phase 1/2 suites or benchmarks were run.

No material blocker remains at the Phase 3C boundary.
