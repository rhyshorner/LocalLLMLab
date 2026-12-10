# Requirements

All capabilities below are planned. Phase 0 delivers documentation only. The [roadmap](../ROADMAP.md) owns phase status; [ADRs](adr/README.md) own decisions.

| ID | Functional requirement | First delivery and evidence |
|---|---|---|
| F01 | Execute a small model locally | 1: repeatable CPU inference with exact artifact identity |
| F02 | Offline execution after explicit provisioning | 1: disconnected smoke test; 2: enforced isolation evidence |
| F03 | Transparent model, context, thread, backend and sampling settings | 1: invocation and effective settings |
| F04 | Observable inference metrics | 1: baseline observations; 4: repeatable collection |
| F05 | Programmatic local integration | 3: .NET gateway requests and failure handling |
| F06 | Reproducible experiments | 4: manifests and raw JSON/CSV results |
| F07 | Educational documentation | Every phase: practical instructions and verification |
| F08 | Desktop configuration and inference | 5: Avalonia workflow with visible settings |
| F09 | User-selected local document retrieval | 6: source attribution, evaluation and deletion checks |
| F10 | Reproducible deployment | 7: clean Docker and VM workflow evidence |

| ID | Non-functional requirement | Verification owner |
|---|---|---|
| N01 | CPU-first, proposed Windows 11 x64 baseline; no untested compatibility claims | 1: record OS, CPU features, RAM and engine build |
| N02 | Optional acceleration with a usable CPU path | 4: separate backend measurements |
| N03 | No cloud AI dependency, hidden downloads, telemetry or undocumented external communications introduced by the project | 1: explicit acquisition; 2: inspect and restrict execution traffic |
| N04 | Explicit, verifiable isolation boundaries | 2: SECURITY.md verification |
| N05 | Pin versions, hashes, prompts, configuration and evidence | 1: baseline; 4: EXPERIMENTS.md methodology |
| N06 | Record independent model provenance and licensing | 1: artifact manifest and licence review |
| N07 | User-controlled storage, processing, retention and deletion | 1: explicit model/log paths; 6: document/index lifecycle |
| N08 | Observable configuration, failures and metric definitions | Every implementation phase: documented verification |
| N09 | Minimal dependencies and proportionate components on ordinary hardware | Every phase: ADR review |

No numeric performance guarantee precedes measurement. UI, retrieval, gateway, benchmark tooling and deployment are future capabilities, not Phase 1 prerequisites.
