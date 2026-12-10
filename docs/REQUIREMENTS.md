# Requirements

This document owns product requirements, including future capabilities; a requirement is not evidence of implementation. The [roadmap](../ROADMAP.md) owns phase scope, status and acceptance; [ADRs](adr/README.md) own decisions. Current local inference evidence is recorded in [Phase 1](phases/PHASE_1.md). No future implementation is authorised by these requirements alone.

| ID | Functional requirement | First delivery and evidence |
|---|---|---|
| F01 | Execute a small model locally | 1: repeatable CPU inference with exact artifact identity |
| F02 | Offline execution after explicit provisioning | 1: reasonable working assumption from local GGUF execution with `--offline`, independently unverified; 2: isolation controls and behaviour validation; 8: mandatory disconnected final Windows x64 release smoke test |
| F03 | Transparent model, context, thread, backend and sampling settings; reproducible reference configuration | 1: invocation, effective settings and initial compatibility evidence |
| F04 | Observable inference metrics | 1: baseline observations; 4: repeatable collection |
| F05 | Programmatic local integration | 3: .NET gateway requests and failure handling |
| F06 | Reproducible experiments | 4: manifests and raw JSON/CSV results |
| F07 | Educational documentation | Every phase: practical instructions and verification |
| F08 | Desktop configuration and inference | 5: Avalonia workflow with visible settings; terminal inference remains usable independently |
| F09 | User-selected local document retrieval and task-specific model guidance | 6: source attribution, evaluation and deletion checks; explain model suitability for the task |
| F10 | Windows x64 distribution options and lifecycle quality, defined below | 7: installer, portable and offline validation; 8: automated Windows releases and educational publication |
| F11 | Explainable guided onboarding, defined below | 5: first-run flow using services from 3 and estimates/evidence from 4 |
| F12 | Beginner, Guided and Advanced modes over shared configuration, defined below | 3: shared configuration; 5: mode transitions preserve settings without reinstalling |
| F13 | Hardware-aware compatibility estimator, defined below | 4: explain estimates and compare them with measured validation |
| F14 | Extensible curated model catalogue, defined below | 3: catalogue/provisioning services with acquisition controls |
| F15 | Configuration import/export, reproducible inference profiles and equivalent terminal command generation | 3: shared configuration foundation; 5: user workflow and reproducibility checks |

| ID | Non-functional requirement | Verification owner |
|---|---|---|
| N01 | CPU-first; Windows x64 sole supported platform target until stable Windows v1.0 completion; no untested compatibility claims | 1: machine-specific evidence; 7–8: Windows distribution validation; ADR-011 owns expansion policy |
| N02 | Optional acceleration with a usable CPU path | 4: separate backend measurements |
| N03 | No cloud AI dependency, hidden downloads, telemetry or undocumented external communications introduced by the project | 1: explicit acquisition; 2: inspect and restrict execution traffic |
| N04 | Explicit, verifiable isolation boundaries | 2: SECURITY.md verification |
| N05 | Pin versions, hashes, prompts, configuration and evidence | 1: baseline; 4: EXPERIMENTS.md methodology |
| N06 | Record independent model provenance and licensing | 1: artifact manifest and licence review |
| N07 | User-controlled storage, processing, retention and deletion | 1: explicit model/log paths; 6: document/index lifecycle |
| N08 | Observable configuration, failures and metric definitions | Every implementation phase: documented verification |
| N09 | Minimal dependencies and proportionate components on ordinary hardware | Every phase: ADR review |
| N10 | Progressive disclosure: accessible explanations, inspectable configuration and overridable recommendations within technical/security constraints | 3–5: shared settings, explanations and unrestricted access to supported advanced controls |
| N11 | No cloud account required for onboarding or local inference | 3, 5, 7: acquisition/setup and local workflows work without a cloud account |
| N12 | Keep core logic platform-independent where practical without speculative portability abstractions | 3–8: Windows implementation; no cross-platform pipelines or compatibility layers before justified expansion |

## F11: Guided onboarding

The future onboarding flow shall:

1. Let users obtain the application through an installer, portable distribution or source repository.
2. Inspect host hardware and available resources.
3. Ask users to select an intended use.
4. Help users explore suitable models and quantisation variants.
5. Let users configure inference settings.
6. Present estimated resource requirements, download sizes, licences and storage locations for review.
7. Obtain explicit approval before provisioning.
8. Execute the first local inference.
9. Support configuration experiments and result comparisons.

Explain why each recommendation was made and let users inspect the effective configuration. Recommendations are overridable subject to technical and security constraints; explain any constraint that prevents an override. Do not require a cloud account or hide acquisition behind inference.

## F12: Configuration modes

All three future modes share one underlying configuration system:

| Mode | Experience |
|---|---|
| Beginner | Conservative hardware-aware recommendations, plain-English explanations and minimal required decisions |
| Guided | Select models, quantisation, context size, output limits, CPU threads and other supported settings, with updated resource estimates and explanations |
| Advanced | Detailed configuration, supported inference arguments, diagnostics and manual experimentation |

Users can transition between modes without reinstalling or losing configuration. The GUI must not become a mandatory dependency for inference. F15 import/export, profiles and terminal commands use the same underlying settings rather than separate mode-specific configurations. Supported arguments remain subject to configuration safety controls.

## F13: Hardware compatibility estimator

The future estimator considers:

| Factor | Inputs |
|---|---|
| CPU | Architecture, capabilities and core count |
| System memory | Installed and currently available RAM; user-configurable memory headroom reserved for the OS and other applications |
| GPU | Capabilities and available VRAM (GPU memory) |
| Storage | Available space and actual model artifact/download sizes |
| Model | Architecture, parameter count and weight quantisation |
| Inference | Context length, key-value (KV) cache requirements, runtime overhead, batch and concurrency settings |
| Workload and evidence | Intended workload and existing measured compatibility evidence |

The KV cache retains attention state for previously processed tokens; its memory requirements depend on model architecture and inference settings. Distinguish estimated compatibility from experimentally validated compatibility. Provide understandable reasoning, assumptions, uncertainty and warnings. Neither estimated memory requirements nor predicted model quality are guaranteed outcomes. This requirement establishes neither an exact estimation algorithm nor an implementation.

## F14: Curated model catalogue

The future catalogue supports multiple model families, parameter counts and quantisation variants, and remains extensible. Entries should support model identity and architecture, parameter count, quantisation, artifact format and size, supported modalities (such as text or images) and intended uses. They should also support publisher/provenance, version/revision pins, download URLs/checksums, licences and redistribution constraints, architecture metadata relevant to resource estimation, and compatibility/validation evidence.

Preserve explicit acquisition, artifact integrity verification and independent provenance/licence review. Advanced users may select compatible locally supplied models subject to appropriate format, runtime compatibility and provenance/integrity validation, with missing evidence disclosed. Catalogue recommendations do not imply guaranteed quality or safety. No final catalogue schema is established here.

## F10: Windows distribution and lifecycle

These are future Windows x64 delivery requirements, not currently available application packages:

| Distribution | Requirement |
|---|---|
| Source | GitHub repository with accessible, reproducible educational setup instructions |
| Standard installer | One `Setup.exe` containing the application and required application dependencies; guided runtime/model provisioning requires explicit download approval. Prefer self-contained application distribution so users need not manually install .NET |
| Portable | Extract-and-run ZIP with configurable artifact storage and straightforward cleanup |
| Complete offline bundle | Transferable application, compatible inference runtime, selected starter model and required dependencies; install and execute without network access, subject to model/dependency redistribution licences |

Validate installation, upgrade and uninstallation. Explicitly explain and control treatment of user configurations, model files and experimental results during removal; do not silently erase retained user data. Include artifact integrity verification, appropriate third-party licence notices, release checksums and clear installation/troubleshooting documentation. Consider code signing and publisher authentication separately from checksum verification. Automate Windows release packaging; Phase 7 establishes packaging and Phase 8 automates releases. The final installer technology decision is deferred to Phase 7.

No numeric performance guarantee precedes measurement. UI, retrieval, gateway, estimator, catalogue and distribution tooling are future capabilities, not Phase 1 prerequisites. Windows ARM64, Linux x64/ARM64 and macOS Intel/Apple Silicon are post-v1.0 expansion candidates, excluded from initial delivery by [ADR-011](adr/ADR-011.md). The [recorded Windows 10 configuration](phases/PHASE_1.md#phase-1b-validated-environment) is compatibility evidence, not a formal operating-system support policy.
