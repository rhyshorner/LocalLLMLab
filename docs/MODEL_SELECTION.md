# Model selection and provenance

Primary model cards reviewed 2026-12-10. Start small with an instruction-tuned model, adapted to follow user requests.

| Candidate | Primary source | Purpose | Card licence |
|---|---|---|---|
| Qwen2.5-0.5B-Instruct | [Official card](https://huggingface.co/Qwen/Qwen2.5-0.5B-Instruct) | Preferred first experiment: smallest memory target | Apache-2.0 |
| Qwen2.5-1.5B-Instruct | [Official card](https://huggingface.co/Qwen/Qwen2.5-1.5B-Instruct) | Optional comparison if hardware permits | Apache-2.0 |

These were Phase 0 source-model candidates. Phase 1A now pins Qwen's 0.5B Q4_K_M GGUF in the [artifact manifest](../config/artifacts.json), subject to [Phase 1B validation](phases/PHASE_1.md). No weights have been downloaded or verified. Card labels do not replace reviewing the exact artifact's licence and notices; terms may differ between sizes in a family.

## Phase 1 selection gate

Evaluate parameter count, quantisation availability, engine compatibility, memory requirements, instruction-following behaviour, licensing, source provenance, checksum availability, educational suitability and reproducible acquisition. Consider a small GGUF quantisation such as Q4_K_M only after checking the exact engine build and artifact lineage; none has been tested here.

Record source revision, GGUF publisher, conversion lineage, immutable artifact URL/revision, filename, size, quantisation, tokenizer/chat template, licences and engine release/commit. Prefer official or traceable conversions over anonymous reuploads. Record conversion tools/settings if conversion is necessary; source weights are not directly interchangeable with GGUF.

Acquire explicitly to a user-selected directory outside tracked content. Record date and SHA-256, comparing to a trusted publisher digest or verifiable repository artifact identity where available. A locally computed digest pins bytes but does not authenticate an unknown publisher. If no trusted checksum exists, disclose that limitation rather than claiming publisher verification.

Retain the manifest and licence evidence without committing weights. Validate a small CPU inference and correct prompt template before accepting a model. Instruction-following suitability requires observation, and outputs are not authoritative. See [ADR-009](adr/ADR-009.md) and [Phase 1 acceptance](../ROADMAP.md#phase-1-local-inference).
