# Phase 3E: structured execution records and diagnostics

Implemented and verified on 2026-12-19 after owner acceptance of Phase 3D. [ROADMAP.md](../../ROADMAP.md) owns phase status; [ARCHITECTURE.md](../ARCHITECTURE.md) owns boundaries. This completes the approved inference integration foundation without implementing storage or desktop workflows.

## Record construction and integrity

- Application defines schema-v1 `InferenceExecutionRecord`, explicit `ExecutionCaptureOptions`, bounded `ExecutionRecordBuilder`, safe `ExecutionDiagnostic`, and typed recorded-generation/stream results. Infrastructure integrates them with the existing session; no new production project, dependency, HTTP route, native argument or generation pipeline is introduced.
- Every capture scope receives a new GUID, UTC creation/completion timestamps and a separately measured monotonic elapsed duration. Completion is idempotent and returns the same sealed immutable record; a rerun creates a new scope/identity. UTC wall time is retained as observed, not clamped into an invented chronology if the system clock changes. Stream capture starts when the recorded stream is requested; its elapsed duration includes any delay before enumeration and consumer backpressure, and is not a native inference timing.
- The record snapshots runtime identity, the authenticated reported build, executable/model digests verified at load, available OS/.NET/process architecture and process-available logical processor count. Artifact verification is application-measured; runtime build/context are runtime-reported. Full Phase 4 hardware discovery is explicitly unverified/not reported. Processor availability is not physical core inventory or measured utilisation. Existing artifact provenance/dependency/path limitations remain unchanged.
- Requested model/context/CPU configuration, adapter-validated effective settings, observed context, sampling/seed, output reservation, timeout and execution mode are separate fields. Core now exposes content-free `ContextAccounting`, shared with prompt inspection and actual preparation. Its exact prompt count, output reservation, signed remaining capacity and admission result can be recorded without retaining text/token IDs. Admission remains absent when execution never reaches that boundary.
- Preparation capture occurs within the existing generation admission path. It introduces no extra template/tokenisation HTTP request and no inspection/generation scheduling gap. The optional template identity is SHA-256 of the effective template string encoded as UTF-8, distinct from the verified artifact file digests. No caller-supplied executable template is added.
- Immutable validated domain values and strings are reused. Conversation containers and mutable caller-owned candidate list containers are snapshotted within existing bounds; immutable candidate steps/pieces and timing values are reused. Finalisation cannot be changed by later builder calls, changed session getter values, container mutation or a later execution. Preparation/result output reservations must agree with the execution scope.
- Normal, inspected and streaming generation use the original typed outcomes. `Completed`, `Rejected`, `Cancelled`, `Failed` and `Incomplete` are distinct. A valid completed result supplies observed counts and termination reason. Cancellation, rejection, early disposal and incomplete output never become successful completion. Cleanup classification is preserved; a successful execution normally reports cleanup `NotRequired` because the model remains loaded. Later session disposal does not rewrite history.

## Private capture and safe diagnostics

Recording is explicit through `GenerateRecordedAsync` or `GenerateRecordedStreaming`; ordinary generation does not create records. Capture options default to excluding conversation, effective prompt, template/identity, token IDs, generated text and candidate content. Private records still contain selected artifact paths/metadata and must never be treated as ordinary diagnostics.

Output completeness is independent of capture availability: a completed execution can have no retained text. Partial output requires both generated-output and partial-output consent, is limited to the prefix delivered to the consumer, and is marked `Partial`. Early stream disposal finalises an `Incomplete` record after the existing awaited cleanup; continued enumeration after cancellation receives the existing terminal failure and records `Cancelled`. Native terminal success is required before recording successful counts/termination. The record task is ready when a terminal event is delivered, or after enumerator disposal if delivery ended early. A recorded stream is single-use; disposal before its first move records incompleteness without starting/stopping inference. An unenumerated, undisposed stream has no final record yet.

The existing message/text/token/candidate/transport limits remain in force. Partial/full output capture is capped at 4 Mi characters. Capture collection overflow is explicitly `CaptureLimitExceeded`, not silent truncation or a changed inference request. Candidate list snapshots are capped at 256 steps. Original candidate availability/source remain separate from whether content was retained. Missing/malformed optional observations keep their absence/provenance; runtime timings and the Phase 3D application measurement are not replaced by record elapsed time. No estimated or simulated value is invented for missing data. Identical settings/seed do not guarantee deterministic output across builds, models or hardware.

`ExecutionDiagnostic` is a fixed projection containing execution ID, mode/status, last reached stage, monotonic duration, failure code/operation and cleanup outcome. It contains no arbitrary strings, request/result objects, artifact paths, prompts, generated/candidate text, credentials, native bodies or exception details. Record/result formatting also suppresses content. Explicit serialisation of the record or typed outcome is a private-data operation; serialising the diagnostic projection is separately verified safe. There is no automatic logging, transmission, telemetry, persistence, crash upload, database, repository abstraction or retention policy.

## Practical use

```csharp
var run = await session.GenerateRecordedAsync(request,
    new ExecutionCaptureOptions(conversation: true, effectivePrompt: true,
        template: true, generatedOutput: true), cancellationToken: cancellationToken);
var privateRecord = run.Record;       // private in-memory data; saving is a separate future action
var safeDiagnostic = run.Record.Diagnostic;

var stream = session.GenerateRecordedStreaming(request,
    new ExecutionCaptureOptions(generatedOutput: true, partialOutput: true), cancellationToken);
await foreach (var update in stream)
{
    HandlePrivateStreamEvent(update);
}
var streamRecord = await stream.Completion;
```

For manual streaming iteration, await enumerator disposal before expecting the final record after abandonment. Keep session ownership/disposal as before. No record API grants output execution authority or permission to persist/transmit private content. Future JSON/CSV export can use schema version and public immutable fields, but no export/import format or durable storage implementation is supplied.

## Focused verification

Automated on Windows with .NET SDK 10.0.400, using the existing package-free approach:

```powershell
dotnet restore LocalLLMLab.slnx --configfile tests/LocalLLMLab.ExecutionChecks/NuGet.Config
dotnet build LocalLLMLab.slnx --no-restore -m:1
dotnet run --project tests/LocalLLMLab.ExecutionChecks --no-build --no-restore -- .
dotnet run --project tests/LocalLLMLab.InferenceChecks --no-build --no-restore
dotnet run --project tests/LocalLLMLab.AdapterChecks --no-build --no-restore -- .
dotnet run --project tests/LocalLLMLab.InspectionChecks --no-build --no-restore -- .
dotnet run --project tests/LocalLLMLab.StreamingChecks --no-build --no-restore -- .
```

Restore used cleared package/audit sources. Solution build passed with **zero warnings/errors**; the final expanded record-check project also built cleanly. **151 new record/diagnostic assertions passed**. Focused shared-boundary regressions passed **118 contract**, **104 adapter**, **77 inspection** and **203 streaming assertions**.

New tests cover immutable snapshots/public properties, new execution identities and idempotent completion, schema/modes/timestamps, verified identity/build provenance, requested/effective/observed distinction, real shared admission capture and capacity rejection, explicit private capture/default exclusion, available/missing/malformed observation preservation, mutable candidate-list snapshots and collection bounds, safe record/diagnostic formatting and JSON projection, non-streaming/inspected/stream completion, cancellation, rejection/busy/failure, early/pre-start disposal, incomplete output, output bounds, and uncertain-cleanup records/signalling with the model gate retained. The last uncertain-cleanup case uses only the synthetic session, not a leaked native process.

No llama-server was launched during Phase 3E. New execution tests substitute the existing protected-session fixture while exercising production record construction and adapter orchestration; shared streaming regressions retain their real protected synthetic TCP process fixtures and cleanup checks. The existing accepted native generation, cancellation, template/token, probability/timing and owned-resource evidence remains applicable: no protocol, native configuration, transport or resource-ownership boundary changed. Private generation data was not automatically saved; only ignored bounded synthetic fixture inputs remain. No runtime, firewall or execution-policy change, unrelated Phase 1/2 suite or benchmark occurred.

## Approved Phase 3 exit review

| Approved exit requirement | Retained implementation/verification |
|---|---|
| Reusable typed .NET integration and incremental solution structure | Phase 3A Core/Application/Infrastructure contracts; inward dependencies still pass focused contract checks. Desktop remains deliberately deferred under the approved incremental architecture. |
| Verified local model execution | Accepted Phase 3B at-use verification/read-pins, explicit CPU-only local launch, exact admission and bounded generation; current adapter regressions pass. |
| Streaming and supported inspection | Accepted Phase 3C incremental delivery/cancellation and Phase 3D token/template/candidate/timing observations; current shared regressions pass. |
| Safe resource release | Retained Phase 2 ownership/authenticated endpoint controls and Phase 3B/3C pinned cleanup evidence; current failure/disposal/uncertain-cleanup fixtures preserve fail-closed behaviour. |
| Transparent request, contract, process and evidence boundaries | Existing architecture/phase explanations plus explicit private-record, provenance, incomplete-result and safe-diagnostic contracts here. |

These scoped criteria are satisfied. This is completion of the inference foundation, not release acceptance, full hardware discovery, production budgets, persistent experiments/history, desktop/education workflows or OS network isolation. Independent disconnected acceptance remains mandatory and unverified in Phase 8. No material blocker remains for Phase 3E or the approved overall Phase 3 exit.
