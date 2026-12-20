# Phase 4D: resource estimation and recommendations

Implemented and verified 2026-12-21 under the combined Phase 4 authorisation. [ROADMAP.md](../../ROADMAP.md) owns status. Accepted 4A–4C observations remain authoritative; this slice performs no implicit discovery, inspection, download or inference.

## Calculation and evidence boundaries

Application `ModelAssessor.Assess` accepts immutable GGUF and hardware snapshots, an explicit context/cache/thread configuration, policy, assessment time and recommendation purpose. Results contain byte-valued components, origins, known subtotal, planning allowance, available-memory budget and fixed reason codes. No Infrastructure dependency or automatic admission change is introduced.

Artifact storage is the observed file length. Weight storage is the checked tensor subtotal, used as an estimate of weight allocation for planning. It is not exact resident memory, system commit or virtual address space. Memory mapping, page residency, allocator metadata and compute graphs can change actual consumption. Available physical memory, rather than installed RAM, supplies the budget. Configurable reserved headroom defaults to **1 GiB**; a separate **512 MiB runtime allowance** is an explicit policy estimate, not an extrapolated historical measurement. Complete runtime allocation estimates remain unavailable; known weights plus cache and an advisory allowance are reported without confidence percentages or guarantees. Phase 1–3 working-set observations retain their original scopes and are not universal overhead constants.

For ordinary `qwen2` and `llama` transformer metadata with uniform positive scalar dimensions:

`KV bytes = padded context × blocks × KV heads × (key dimension + value dimension) × bytes per cache element`.

The single-sequence CPU scope rounds context up to **256 cells**. F16 and F32 cache representations use **2** and **4** bytes per element; weight quantisation never selects cache precision. Explicit key/value dimensions take precedence. Missing dimensions derive from embedding length divided by attention heads only when exactly divisible, recording `DerivedHeadDimensions`. Missing block/head metadata, unsupported architectures, nonuniform/unsupported metadata shapes or invalid head grouping leave cache totals unavailable. Products and sums use checked arithmetic; overflow yields unavailable calculations and an explicit reason.

Semantics were checked at assessed revision `bf062c60187c94a50aa292ed79fda3e1f0e03ab1`: [context allocation](https://github.com/ggml-org/llama.cpp/blob/bf062c60187c94a50aa292ed79fda3e1f0e03ab1/src/llama-context.cpp) pads context to 256; [KV allocation](https://github.com/ggml-org/llama.cpp/blob/bf062c60187c94a50aa292ed79fda3e1f0e03ab1/src/llama-kv-cache.cpp) allocates key/value tensors from grouped-query dimensions and cache size; [model loading](https://github.com/ggml-org/llama.cpp/blob/bf062c60187c94a50aa292ed79fda3e1f0e03ab1/src/llama-model.cpp) defaults head dimensions from embeddings/heads before optional explicit metadata overrides. This is not support for sliding-window, recurrent, hybrid, multi-sequence or arbitrary future cache layouts. Allocator and graph overhead remain separate unknowns.

## Compatibility and classifications

`SupportedConfiguration` means the supported input shape: Windows x64 OS/process, process-available SSE2 evidence, supported architecture and configured context within the declaration. The approved CPU package dispatches variants; AVX2 absence alone is not a rejection. This is not proof that the current native package will execute successfully. Missing CPU evidence stays unknown. GPU detection never enables acceleration. Configured context exceeding the declaration and unsupported OS/process configuration prevent a recommendation. The artifact's historical execution evidence remains separate from compatibility.

| Classification | Meaning |
|---|---|
| Validated | Likely-suitable conditions plus a completed matching in-memory execution record: verified runtime/model paths and digests, selected runtime, observed context, CPU threads, F16 cache scope, recent completion and exact retained environment-object binding |
| Likely suitable | Supported input shape; fresh observations; known weights/cache plus policy allowance fit memory after headroom; no known storage shortage; learning purpose |
| Resource constrained | Known planning allowance exceeds available budget, or requested additional storage exceeds observed available space |
| Not recommended | Known unsupported environment, invalid settings or configured context exceeding the declaration |
| Unknown | Incomplete required inputs, stale/missing observations, unassessed compatibility or unsupported purpose claims |

Validated is scoped to successful execution, not model quality or guaranteed future memory/performance. A copied host description cannot establish environment identity. Callers using actual execution validation must explicitly compose an inventory retaining that record's `Environment` object; ordinary independent inventory snapshots cannot silently match it. An old catalogue link or matching artifact digest alone never grants validation. The positive validation test uses synthetic execution evidence and is not a claim of a fresh native starter run.

Freshness defaults to **five minutes**, considers inventory/inspection and available-memory timestamps, and checks selected storage timestamps when additional space is requested. Future timestamps are stale. Unknown storage availability blocks a positive capacity claim when space is requested. Headroom and snapshots are advisory, not enforced memory limits. Responsiveness, general-purpose, coding and capability purposes return `Unknown`/`PurposeUnverified` for the current catalogue because no relevant comparative quality/performance evidence exists. Learning recommendations do not fabricate such rankings.

## Actual starter and development-host assessment

The integrated offline workflow in [Phase 4E](PHASE_4E.md) reused verified local artifacts, discovered the actual host and explicitly inspected the starter once. Installed RAM was **34,359,738,368 bytes**; available RAM was **16,695,873,536 bytes** at discovery. After 1 GiB headroom, the planning budget was **15,622,131,712 bytes**. Windows x64/process SSE2 evidence was available. Dynamic memory can change after collection.

| Input/component | Context 1,024 | Context 4,096 |
|---|---:|---:|
| Artifact bytes | 491,400,032 | 491,400,032 |
| Tensor/weight planning bytes | 485,452,288 | 485,452,288 |
| Padded cache cells | 1,024 | 4,096 |
| F16 KV bytes | 12,582,912 (12 MiB) | 50,331,648 (48 MiB) |
| Known weights + KV bytes | 498,035,200 | 535,783,936 |
| Policy runtime allowance bytes | 536,870,912 | 536,870,912 |
| Planning bytes, including allowance | 1,034,906,112 | 1,072,654,848 |
| Learning suitability | Likely suitable | Likely suitable |

Inputs were `qwen2`, 24 blocks, 14 attention heads, 2 KV heads, 896 embeddings and 32,768 declared context. Both absent head dimensions derived to **64** using the assessed loader defaults. No native measurement was necessary; complete runtime allocations remain unknown. Historical execution was flagged without upgrading either result to Validated.

## Verification

`tests/LocalLLMLab.Phase4Checks` verifies checked arithmetic, cache/context/precision/padding, explicit and derived dimensions, both supported architectures, missing metadata and tensor totals, available versus installed memory, headroom and exact budget boundaries, freshness, CPU/platform distinctions, storage constraints, all recommendation purposes and private-safe formatting. A reused synthetic adapter fixture produces a completed execution record for positive scoped validation and negative environment/context/cache/thread cases. Inputs remain unchanged.

Final focused counts, commands and shared-boundary regression results are recorded once in [Phase 4E](PHASE_4E.md#verification-and-overall-phase-4-exit). No model ranking, enforced resource budget, native benchmark or GPU backend was added.
