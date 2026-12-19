# Phase 3D: tokenisation, templates and inference inspection

Implemented and verified on 2026-12-19 after owner acceptance of Phase 3C. [ROADMAP.md](../../ROADMAP.md) owns status; [ARCHITECTURE.md](../ARCHITECTURE.md) owns the current boundaries. Existing protected transport, pinned artifacts and Phase 2/3 lifecycle evidence are reused.

## Implemented contracts and semantics

- Session operations now expose `TokeniseAsync`, `DetokeniseAsync`, `InspectTemplateAsync`, `InspectPromptAsync` and optional `GenerateInspectedAsync`. Core owns immutable inspection values and bounds; Application owns operations; Infrastructure owns native JSON/routes. No package, HTTP client, native command-line option or externally executable template API was added.
- Tokenisation takes explicit `AddSpecial`, `ParseSpecial` and `IncludePieces` choices. Results preserve runtime token IDs and, when returned as strings, runtime pieces. Count is the exact length of the returned ID array, not a word/character/chunk estimate. Detokenisation uses the assessed native route's runtime-defined special-token decoding; no unverified decoding switches are sent. IDs are selected-model-specific and byte fragments/pieces do not promise universal text round-trip behaviour.
- Template inspection returns the selected template acquired through authenticated startup metadata, as a read-only session snapshot. Prompt inspection applies it to messages with the same assistant-generation prefix and `add_special=true` / `parse_special=true` encoding used by actual inference. Generation and inspection share that pipeline. Inspection exposes effective prompt, token IDs/count, effective context, positive output reservation, signed remaining capacity and `Admitted` / `CapacityExceeded`. A successful inspection may describe a rejected admission; generation rejects it before completion HTTP is sent. Negative remaining capacity is shown honestly rather than clamped or resolved by truncation.
- `GenerateInspectedAsync` reuses non-streaming admission, settings, output bounds and terminal validation. `GenerationInspectionOptions` chooses a candidate count (zero disables collection) and native timings. Ordinary streaming/non-streaming APIs retain `Observations=null`, no `n_probs` request and no optional observation parsing. Inspection of generation observations through streaming is deferred; ordinary streaming itself remains supported.
- Candidate observations preserve the selected token and each reported candidate's ID, text, bytes and **log probability**. `post_sampling_probs=false` and the requested native candidate count must be echoed before observations are accepted. These are pre-sampling engine observations with the actual runtime's semantics, not a full vocabulary distribution. The selected token need not be in the limited top list. No exponentiation, renormalisation, inferred probabilities, attention/activation access or private reasoning claim is made. Requested sampling configuration is retained separately; the existing terminal validation confirms native sampling echoes, subject to established float precision.
- Native timing observations preserve processed prompt/generation counts, milliseconds, optional cached-token counts and reported tokens/second. Missing throughput/cache values remain null. Application elapsed duration uses `Stopwatch` and covers the inspected generation operation through terminal validation; it is not substituted for native timings. It excludes load, later consumer processing and optional observation extraction. Configured threads are not measured CPU utilisation.
- `InspectionObservation<T>` distinguishes values, availability, absence reason and provenance. Available optional data is runtime-reported; application elapsed is application-measured; context arithmetic is derived from runtime counts and the caller's reservation. None is an educational estimate or simulation. Unrequested data is unavailable/`NotRequested`; missing requested fields are unverified/`NotReported`; invalid optional values are unavailable/`Malformed`. Malformed optional observations preserve a valid generation result and ready session. Malformed mandatory token/prompt/terminal data instead fails closed. Capability availability is updated only from relevant runtime evidence and is preserved across later streaming use.

## Bounds, lifecycle and privacy

Public text input is limited to **256 KiB of valid UTF-8**; token arrays to **65,536 IDs**; shared template rendering to **1,024 messages / 256 KiB aggregate message text**. These checks now also apply to the shared generation prompt pipeline. At most **20 candidates per step** may be requested, and probability collection requires an output limit no greater than **256 tokens**. Returned steps must match runtime-reported generated count and candidate lists must respect the requested count. Existing **4 MiB HTTP response** and streaming event limits remain unchanged. These are explicit protocol/collection bounds, not invented model-specific or host resource budgets; oversized valid workloads can be rejected rather than silently shortened.

All inspection operations require a positive timer-compatible deadline and occupy the owned session's shared slot in `Inspecting` state. Concurrent generation/inspection is rejected as busy; stop/disposal can interrupt inspection. Cancellation, timeout and uncertain mandatory-data/transport failure use the existing terminate/invalidate policy, with a fresh explicit load required afterward. Unsupported detokenisation is a structured failure with unavailable capability, not a fallback. Owned process, credential and artifact pin controls are unchanged.

Requests, token pieces, effective prompts, candidate collections and results use private-content-safe formatting. Explicit property access and serialisation remain private application data requiring caller care. Generated text and inspected templates acquire no execution authority. All routes are fixed internal operations through the accepted protected transport. Application offline policy remains distinct from OS-enforced network isolation.

## Practical use

```csharp
var encoded = await session.TokeniseAsync(
    new TokenisationRequest(text, addSpecial: false, parseSpecial: false,
        includePieces: true, timeout: TimeSpan.FromSeconds(5)), cancellationToken);
var admission = await session.InspectPromptAsync(request, cancellationToken);
var generation = await session.GenerateInspectedAsync(request,
    new GenerationInspectionOptions(candidateCount: 3, collectTimings: true), cancellationToken);
```

Check each structured outcome before accessing its value. For optional observations, check availability and source before reading `Value`; absent data is not zero. Preserve the selected runtime/model identities from the owning session when later recording observations. Structured inference records and diagnostics remain Phase 3E work; persistence follows the approved roadmap. Do not put private properties in diagnostics.

## Focused verification

Automated for the .NET 10 Windows x64 solution:

```powershell
dotnet restore LocalLLMLab.slnx --configfile tests/LocalLLMLab.InspectionChecks/NuGet.Config
dotnet build LocalLLMLab.slnx --no-restore -m:1
dotnet run --project tests/LocalLLMLab.InspectionChecks --no-build --no-restore -- . --runtime
dotnet run --project tests/LocalLLMLab.InferenceChecks --no-build --no-restore
dotnet run --project tests/LocalLLMLab.AdapterChecks --no-build --no-restore -- .
dotnet run --project tests/LocalLLMLab.StreamingChecks --no-build --no-restore -- .
```

Restore used cleared package/audit sources. Build passed with **zero warnings/errors**. New checks passed **94 assertions**, including **76 domain/synthetic assertions** before the pinned integration. Focused existing checks passed **118 contract**, **104 adapter** and **203 streaming assertions**; native execution was confined to the new inspection integration. No unrelated Phase 1/2 suites, capability matrices or benchmarks were repeated.

New fixtures cover token pieces and special-option translation, detokenisation, selected template, exact context/generation consistency, explicit admission rejection, candidate semantics and bytes, timing units/source, optional missing/malformed/post-sampling/count-mismatch observations, ordinary-generation overhead avoidance, bounds and safe formatting, unsupported capability, shared busy rejection, deadline/cancellation invalidation, malformed/excessive token arrays and concurrent stop/disposal.

Pinned integration reused the unchanged CPU b12858 server and Qwen2.5-0.5B-Instruct Q4_K_M identities from [Phase 3B](PHASE_3B.md), with context 1024 and two inference/batch threads:

- A sample text returned **4 token IDs with pieces available** and detokenised exactly to that sample. Parsing a known special marker changed its token sequence compared with treating it as literal text. This is scoped sample evidence, not a universal round-trip claim.
- Effective prompt inspection reported **38 tokens**, matching actual generation. A bounded **4-output-token** inspected generation returned **4 candidate steps**, each limited to at most **3 candidates**, with confirmed pre-sampling metadata.
- Native counters reported prompt processing **228.591 ms** and generation **53.828 ms** in this small run. Separate application elapsed time was **297.493 ms**. These establish measurement availability/units, not performance guarantees or a benchmark; runtime counters have their own boundaries.
- A subsequent bounded **2-token ordinary stream** succeeded with no inspection payload on its terminal result, and preserved established timing/probability capabilities.
- Explicit stop and disposal completed. Exact recorded process exit, absence of its listener and deletion of its credential were checked; exclusive reopening of executable and model confirmed pin release. No credential files remained in the dedicated test workspace. Private runtime text/responses were not persisted as evidence.

## Limitations and stopping boundary

The assessed Windows CPU/b12858 protocol and accepted artifact/dependency/path trust limitations remain. Native float precision, random-seed sentinel handling and forced-job shutdown are unchanged. Tokenisation only exposes pieces faithfully when the runtime returns string pieces; unavailable representations are not reconstructed into invented boundaries. Detokenisation offers no unverified special-decoding controls. Template inspection is the authenticated load snapshot, not a mutable template editor. Candidate data is optional, bounded and incomplete; malformed or missing optional observations are explicit, and no universal distribution or deterministic-output promise is made. Public inspection APIs are now available, while streaming probability/timing collection, UI/laboratories, persistence, catalogues and hardware recommendations remain deferred.

No runtime version, firewall or execution policy was changed. No material blocker remains at Phase 3D. Independent disconnected acceptance remains unverified and mandatory in Phase 8.
