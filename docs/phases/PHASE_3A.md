# Phase 3A: solution structure and typed inference contracts

Implemented on 2026-12-18 following owner acceptance of Phase 2. [ROADMAP.md](../../ROADMAP.md) owns status; [ARCHITECTURE.md](../ARCHITECTURE.md) owns the boundary descriptions. No native adapter or Desktop scaffolding is included.

## Delivered boundary

- `LocalLLMLab.slnx` contains three production projects and the existing/new package-free check projects. New Core has an immediate validation responsibility; Application references Core; Infrastructure continues to reference Application. No packages were added.
- Core has runtime/model artifact identities, explicit local model configuration, positive context/output capacities, CPU inference threads, supported conversation roles, immutable message snapshots, sampling settings and bounded generation requests/results. Sampling validates finite values and supported generic ranges without model budgets. Empty message content is permitted; missing conversations and null messages are rejected.
- Application has typed load/session/generate/stop contracts, session states, structured failures/cancellation with cleanup outcomes, and per-session available/unavailable/unverified capabilities. Expected failures carry fixed classifications rather than raw exceptions. Successful text remains explicitly accessible private data.
- Requested configuration, adapter-selected effective configuration and runtime-reported context are distinct. No fallback is authorised. Request-level output bounds have one mandatory field, no default/unlimited sentinel or conflicting alias. Startup `--predict` is not a global ceiling.
- Existing process/endpoint implementations are unchanged. Session stop reuses accepted process shutdown contracts; the future adapter must compose the protected launcher internally rather than exposing native arguments or HTTP routes.

## Focused verification

Automated on Windows with .NET SDK 10.0.400:

```powershell
dotnet restore LocalLLMLab.slnx --configfile tests/LocalLLMLab.InferenceChecks/NuGet.Config
dotnet build LocalLLMLab.slnx --no-restore
dotnet run --project tests/LocalLLMLab.InferenceChecks --no-build --no-restore
```

Restore used cleared package/audit sources. Solution build passed with zero warnings/errors, including compilation of the existing lifecycle/endpoint runners. The new runner passed **116 assertions** covering valid construction, invalid/unlimited/null output limits, required constructor shape and absence of conflicting fields, context/output relationships, sampling ranges, roles, artifact references/digests, defensive copies, safe formatting/exceptions, outcome exclusivity, runtime capability availability, compiled lifecycle/endpoint compatibility and inward assembly dependencies. Project references were also inspected for dependency direction. No native runtime or Phase 1/2 suites were run; prior accepted evidence remains applicable to unchanged components.

## Usage and limits

For example, construct `new OutputTokenLimit(128)` and supply it, a message collection, sampling settings and a positive finite timeout to `GenerationRequest`. Before generation, call `request.ValidateFor(session.EffectiveSettings.Context)`. This checks the output reservation against context capacity (the runtime's token workspace), not the exact prompt size. A token is an engine text unit, not necessarily a word.

Phase 3B must verify selected artifact bytes at use time, translate only supported settings, validate startup deadlines against its timer implementation, confirm runtime effective settings and perform exact prompt/template admission. Artifact identity validates drive-path/digest syntax only: it does not access files, establish provenance, detect mapped network drives, reject reparse traversal or replace existing filesystem/integrity controls. CPU-only execution, single-model ownership, busy-state rejection, deadline enforcement, cancellation recovery and concurrent stop/dispose are contractual obligations until the adapter implements them. No generation, scheduling or cleanup execution is claimed here.

Runtime token counts are optional observations, never estimated from text. Unsupported optional observations remain unavailable; no streaming, tokenisation, inspection, probabilities or timing APIs are implemented yet. Ordinary formatting is redacted, but explicit property logging/serialisation still needs privacy-aware integration. No blocker remains for beginning Phase 3B within its separate authorisation boundary.
