# Requirements and v1.0 acceptance

This document owns approved product requirements and mandatory v1.0 acceptance, not implementation status. [ROADMAP.md](../ROADMAP.md) owns phase status and sequencing; [ADRs](adr/README.md) record decisions. [Phase 1](phases/PHASE_1.md) owns existing execution evidence. The approved education-first realignment replaces earlier requirements for separated configuration modes, an ASP.NET gateway and mandatory Phase 6 retrieval. Historical records are preserved.

## Requirement index

Existing identifiers are retained for continuity; changed meanings are explicit.

| ID | Approved scope | Delivery allocation |
|---|---|---|
| F01 | Verified local GGUF execution | 1 evidence; 3 application integration |
| F02 | Offline-capable execution after explicit provisioning | 2 connectivity controls; 8 independently disconnected acceptance, still unverified |
| F03 | Inspectable effective model/context/thread/backend/sampling configuration | 1 baseline; 3 integration; 5 workbench |
| F04 | Supported measured observations with evidence provenance | 1 observations; 3 inspection; 6 laboratories |
| F05 | Typed application integration with managed llama-server, replacing proposed gateway | 2 feasibility; 3 implementation |
| F06 | Reproducible experiments with preserved runs and JSON/CSV export | 3 records; 6 laboratory slices; 7 integration |
| F07 | Eight knowledge domains, three independent depths and optional contextual education, including LLM security/privacy and engineering case studies as specified below | 5 content foundation; 6 curriculum completion |
| F08 | Unified Avalonia desktop, streaming chat, cancellation and multi-turn conversations | 5 |
| F09 | Historical full local retrieval requirement deferred; educational RAG coverage retained | 6 education; full implementation outside mandatory v1.0 |
| F10 | Four Windows distribution formats and lifecycle requirements below | 7 preparation; 8 release acceptance |
| F11 | Zero-prerequisite optional-learning onboarding | 5 |
| F12 | Interchangeable journeys, replacing separate configuration modes | 5 |
| F13 | Hardware inventory, explainable resource estimates and suitability recommendations | 4 |
| F14 | Curated model catalogue and compatible local GGUF import | 4 |
| F15 | Inspectable shared settings, reproducible profiles and configuration import/export; equivalent CLI commands only when runtime-verified | 3 foundation; 5 workflow |
| F16 | All eight educational laboratories | 6 |

| ID | Non-functional requirement | Authoritative detail |
|---|---|---|
| N01 | Windows x64 and mandatory CPU-only path; no dedicated GPU requirement | Platform requirements below; ADR-011 |
| N02 | Optional feasibility-dependent GPU acceleration | Hardware inventory and validation below |
| N03 | No cloud AI dependency, hidden downloads, telemetry, automatic crash transmission or undocumented external requests | SECURITY.md |
| N04 | Defined trust boundaries and protected local execution; no implied OS sandbox | SECURITY.md; Phase 2 |
| N05 | Pinned identities, effective configuration and evidence provenance | EXPERIMENTS.md |
| N06 | Independent artifact provenance, licensing and integrity records | Model catalogue below |
| N07 | User ownership, configurable local retention/deletion and safe storage | Privacy and storage below |
| N08 | Observable failures, configuration, metric definitions and recovery | Architecture and experiment conventions |
| N09 | Minimal dependencies and pragmatic incremental modules | ADR-010 and ADR-012 |
| N10 | Progressive disclosure, optional learning and overridable recommendations within technical/security constraints | Journeys below; ADR-002 |
| N11 | No mandatory accounts or advertising infrastructure | SECURITY.md |
| N12 | Portable core logic where practical, without speculative cross-platform infrastructure | ADR-011 and architecture |

## F07: Security education within the existing curriculum

Cover LLM security, privacy, trust boundaries and threat modelling through the existing eight knowledge domains and laboratories. The [curriculum security mapping](LEARNING_PATH.md#security-and-privacy-across-the-curriculum) specifies educational coverage of T1–T8 from [SECURITY.md](../SECURITY.md#threat-assessment), which remains authoritative for engineering threats and mitigations.

Use LocalLLMLab's actual engineering decisions and recorded evidence as case studies, distinguishing approved designs, implemented controls and verified behaviour. Provide optional contextual explanations and clearly labelled educational simulations under the existing evidence classifications. Simulations must not imply measured security behaviour or execute harmful actions. No additional major laboratory or mandatory lesson is required; users may skip this material and continue chatting. Include this coverage in the existing Phase 5 content foundation, Phase 6 curriculum completion and Phase 8 educational accuracy review.

## F11: Guided onboarding

The zero-prerequisite flow covers:

1. Welcome and selection of Quick Start, Guided Learning or Advanced Exploration.
2. Hardware detection.
3. Explainable model recommendations based on resources and user objectives.
4. Sensible inference defaults with inspectable effective settings.
5. Explicit approval of required downloads, sizes, licences and storage destinations.
6. Artifact provisioning and integrity verification.
7. First successful inference.
8. Entry into the unified workbench.

Explanations are optional and skippable at every step. A user may install, prepare a model and chat without lessons or a terminal. Missing resources fail clearly rather than triggering hidden downloads. Recommendations explain assumptions and allow overrides within technical/security constraints; explain why a constraint prevents an override.

## F12: Unified workbench and journeys

One desktop application provides interchangeable Quick Start, Guided Learning and Advanced Exploration journeys, shared configuration and progressive disclosure. Users move between journeys without reinstalling or losing settings; these are not permanent beginner/advanced modes. Educational depths are independently selectable. Standalone llama-cli remains usable without the GUI.

Proposed primary navigation is Home, Chat, Models, Hardware, Laboratories, Experiments, Learn and Settings. This is an illustrative information layout, not a binding view implementation. Support selected educational activities without downloading or loading a model. [LEARNING_PATH.md](LEARNING_PATH.md) owns content and laboratory specifications.

## F13: Hardware compatibility estimator

Inspect relevant CPU architecture/features/cores, installed and available RAM, GPU/VRAM, storage capacity, operating system and runtime capabilities. Distinguish detected hardware from confirmed inference-backend compatibility.

Estimates use actual metadata where available: model architecture/parameter count/quantisation, artifact size, context length, key-value (KV) cache, runtime overhead, batch settings and OS/application memory headroom. The KV cache reuses attention state from earlier tokens. Document assumptions, uncertainty and missing inputs; disk size is not a RAM guarantee. Algorithms and thresholds remain open.

Explain recommendations for objectives such as learning, responsiveness, general assistance, programming and capability. Defaults favour lightweight, responsive learning models. Assess suitability as Validated, Likely suitable, Resource constrained, Not recommended or Unknown. Validation remains tied to the exact artifact, runtime, hardware and configuration; it does not transfer automatically to a family or detected GPU. No numeric performance or quality guarantee precedes measurement.

## F14: Curated model catalogue

Maintain an educational catalogue and import compatible local GGUF files. Defer unrestricted remote discovery and marketplace integration. Distinguish model family, model variant, quantisation/representation and specific artifact.

Catalogue metadata includes identity/publisher, architecture/parameters, context characteristics, quantisation, size, source and pinned revision, expected integrity digest, licence/redistribution terms, runtime compatibility evidence, educational suitability and known limitations. Extend the [existing manifest](../config/artifacts.json), not replace it unnecessarily. Exact schema and initial catalogue selection remain open.

Treat downloads and imports as potentially untrusted. Validate imported GGUF structure/compatibility appropriately, disclose unknown provenance and distinguish byte integrity, provenance, authenticity and safety. Compatible format alone does not establish runtime support or safety. [MODEL_SELECTION.md](MODEL_SELECTION.md) retains artifact selection/provenance guidance.

## Privacy and storage

[SECURITY.md](../SECURITY.md) owns the detailed privacy, connectivity and process requirements. Provide controlled connectivity by default and an application offline mode disabling application-managed external requests. This is not operating-system-enforced isolation.

Preserve configurable artifact storage, external-drive support and reuse of verified artifacts. Distinguish application-managed artifacts from externally referenced files. Never delete externally referenced models during ordinary cleanup or uninstall; exact import ownership semantics remain open.

Provide configurable local conversation history, temporary conversations, explicitly saved experiments, user-controlled exports, retention and explicit deletion. Exclude prompt/response content from diagnostic logs by default. Preserve historical experiment runs as specified in [EXPERIMENTS.md](EXPERIMENTS.md). Do not promise forensic deletion or absence of OS traces.

Treat generated output as untrusted data. Do not automatically execute commands, modify files, install software, contact external services, run embedded scripts or fetch remote content while rendering it.

## F10: Windows distribution and lifecycle

Use one application codebase with four intended formats:

| Format | Requirement |
|---|---|
| Windows installer | Self-contained Windows x64 application; ordinary users need no separate .NET installation |
| Portable Windows x64 ZIP | Extract-and-run application with portable storage mode and configurable artifact locations |
| Complete offline starter bundle | Self-contained desktop, local educational content, compatible verified runtime, at least one lightweight validated starter model, required licences/attributions and integrity manifests |
| Source | Reproducible source build and educational setup documentation |

Keep self-contained publishing settings deployment-specific. Separate application installation from model provisioning. Support standard installation and portable storage modes. Current portable PowerShell storage is not an implemented desktop portable edition.

The existing Qwen2.5 0.5B Instruct Q4_K_M artifact is a starter candidate. Existing runtime/model download sizes total approximately 516.82 MB; this is not the final offline bundle size. Verify every component's redistribution rights before publication. Do not commit model weights, runtime binaries or packaged distributions. Use GitHub Release assets subject to applicable hosting limits, which remain to be checked.

Prefer conventional Windows installer technology; Inno Setup is the recommended candidate, not a selected implementation. Installer technology and installation paths remain open. Require repeatable versioned release builds, SHA-256 checksums, licence/attribution documentation, manual update checks, explicit runtime/model replacement, tested database migrations when a database exists, and upgrade/uninstall acceptance. No automatic background update checks or automatic installation is required for v1.0. Preserve user data by default at uninstall and never delete externally referenced models. Investigate code signing before release and disclose signing status.

## Mandatory v1.0 acceptance

Each item requires recorded acceptance evidence in Phase 8; this checklist does not claim it has passed.

| Area | Required outcome |
|---|---|
| Accessibility and onboarding | Launch without development tools; support zero LLM knowledge; prepare/run a model without a terminal; skip all optional learning; move freely between the three journeys |
| Local inference | Load/execute verified GGUF; stream and cancel; support multi-turn conversations; expose supported settings/measurements; recover gracefully; safely release owned processes |
| Models and hardware | Detect relevant capabilities; provide curated catalogue; explain suitability/resource estimates; import compatible GGUF; verify download integrity; configure artifact storage |
| Education | Cover all eight knowledge domains at Beginner, Technical and Mathematical depths; deliver all eight laboratories; distinguish Measured, Estimated and Simulated results; optional contextual explanations; selected activities without a model |
| Experiments and persistence | Save/compare runs; retain effective configuration and artifact identity; preserve history; export JSON/CSV; manage conversation and experiment retention |
| Privacy and security | No mandatory accounts/telemetry; controlled external connectivity; application offline mode; protected loopback endpoint; explicit download approval and data deletion; no automatic generated-command execution |
| Distribution | Self-contained Windows x64 installer, portable edition, complete offline starter bundle subject to redistribution rights, source build docs, clean-machine install/upgrade/uninstall evidence, disconnected offline acceptance, checksums/licences/docs |

### Platform requirements

Windows x64 is the initial release platform; CPU-only inference is mandatory. Windows 11 is the primary support target. Windows 10 compatibility depends on dependency support and validation; the Phase 1 machine does not establish broad support. Candidate validation targets of 8 GB RAM minimum and 16 GB recommended are not established system requirements. GPU acceleration is optional and feasibility-dependent. Supported versions, hardware requirements and acceleration scope remain open until validated.

### Offline acceptance scenario

Use a clean supported Windows environment with independently disconnected external network access. Transfer and extract the offline bundle, launch without installing external dependencies, complete onboarding, run inference, access local education, run supported laboratories, save/export an experiment, restart and verify continued operation.

Record release/artifact/runtime/configuration identity, actual invocation or application actions, outputs, exit/termination status and how disconnection was established. In an authorised environment, ensure no alternative active external connection; do not disrupt business operations or remote access. Restore connectivity afterward where applicable.

This explicitly covers the deferred Phase 1 independent offline requirement. If the final bundle differs from the Phase 1 configuration, also retain a separate disconnected smoke test of the Phase 1 pinned configuration and recorded portable settings, including the tutorial's factual prompt and its evidence. Neither test is currently passed or waived. Application offline mode and successful `--offline` CLI runs do not establish independent disconnection or sustained network isolation.

### Release quality gates

P0 critical and P1 major defects must be resolved. P2 moderate defects may be deferred only with documented limitations and owner approval. P3 minor defects may enter the backlog. Prioritise security, data integrity, educational accuracy and primary user journeys. Publication requires separate owner approval.

## Deferred scope

Not mandatory for v1.0: production-scale training; fine-tuning/LoRA (low-rank adaptation of model weights); full RAG implementation; autonomous agents; cloud inference providers; multiple simultaneously loaded models; distributed inference; comprehensive GPU backend support; Linux/macOS/ARM64; mobile apps; external plugin SDK; model marketplace integration; custom offline bundle builder; automatic software updates; commercial licensing infrastructure; OS-enforced security sandboxing; native llama.cpp bindings. Educational explanations may still cover these technologies.

## Open decisions and validation register

The following decisions and validation requirements remain open. Partial observations in linked evidence do not establish complete support or select a production implementation. Follow linked specifications rather than inferring approval from an example.

| Open item | Resolution stage |
|---|---|
| Expanded runtime/route/configuration reassessment and integration of the implemented endpoint/credential and external approval/offline foundations into future inference/provisioning/update/desktop workflows. Assessed startup, connected ownership, rotation and failure cleanup are verified; no exhaustive route or native egress guarantee follows | 2D and overall Phase 2 foundation complete, ready for review; [endpoint/connectivity evidence](phases/PHASE_2D.md) and [readiness policy](../SECURITY.md#conditional-public-readiness-exception). Workflow/inference integration remains later work |
| Runtime-specific graceful signalling, future restricted standard-I/O capture, inference admission/backpressure and model/hardware-based resource budgets. The accepted lifecycle foundation implements verified executable ownership, atomic job assignment and bounded cleanup; loaded-runtime forced fallback is measured, while loaded-model CPU/memory enforcement and exhaustive native/host-policy failures remain unverified. Explicit request generation limits remain necessary | Phase 2C owner-accepted; [lifecycle evidence](phases/PHASE_2C.md#phase-2c2-production-lifecycle-foundation). Full inference integration remains separately authorised work |
| Additional catalogue entries and durable copy/delete/storage-management semantics; schema-v1 starter catalogue and in-memory managed/external references are implemented in [4B](phases/PHASE_4B.md) | Further reviewed catalogue work / 4E |
| Resource algorithms and compatibility thresholds | 4D |
| Exact persistence schemas | Implemented records in 3/5/6/7 as justified |
| Installer technology and installation paths | 7D |
| Code signing | Investigate before release in 7; disclose at 8 |
| Supported Windows versions, hardware requirements and GPU scope | 4 capability evidence; 7/8 acceptance |
| Offline redistribution rights and final package size | 7E before publication |
| Final release hosting constraints | 7/8 |
