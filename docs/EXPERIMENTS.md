# Reproducible experiments

Future methodology only: no benchmark implementation or results exist in Phase 0. [ADR-008](adr/ADR-008.md) owns the decision.

## Record

Record experiment ID/date, purpose, CPU/features/cores/threads, RAM, storage, GPU/VRAM if used, OS build and power settings. Include engine release/commit/build flags, model identity/source revision/SHA-256, quantisation, backend/drivers, context length, threads, batch/cache settings, tokenizer and prompt template.

Retain exact non-sensitive test prompts and token counts, output limit, seed where supported, temperature, top-k/top-p, stop conditions and other effective sampling options. Record invocation/configuration, warm-up, repetitions, concurrency, cache reuse and whether loading is included. Preserve raw results, failures and known limitations. Phase 4 will use JSON for structured records and CSV for tabular measurements; no schema is implemented now.

## Metrics

- Time to first token: monotonic elapsed time from the stated client submission boundary to first generated token receipt; identify loading and queue inclusion.
- Prompt processing throughput: processed input tokens divided by measured prefill duration. Prefer engine timings; mark unavailable data rather than deriving it from total time.
- Generation throughput: generated tokens divided by the stated generation interval; state first-token inclusion and counting method.
- Memory: idle and peak process working set with collection method; distinguish committed memory, mapped files and GPU allocations.

Separate cold and warm trials. Use fixed prompts, repeated trials and one-variable changes where feasible. Report trial count and spread, background load, thermal/power conditions and instrumentation overhead. Fixed seeds do not guarantee identical results across builds/backends.

## Quality is separate

Use task-specific rubrics, reference answers where useful and documented human review. Preserve failures without presenting subjective quality scores as speed measurements. Later RAG needs retrieval/source evaluation as well as answer review. Disclose small samples, prompt bias and hardware-specific limits. Never manufacture measurements.
