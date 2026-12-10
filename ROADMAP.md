# Roadmap

Approved sequence; educational documentation is maintained in every phase. Only this document owns phase status. No future phase is implemented by Phase 0.

Initial delivery targets the complete Windows x64 product through stable v1.0. Other operating systems and architectures are post-v1.0 work under [ADR-011](docs/adr/ADR-011.md). Product requirements live in [REQUIREMENTS.md](docs/REQUIREMENTS.md); responsibilities below allocate them without authorising future implementation.

| Phase | Name | Primary deliverable | Status |
|---|---|---|---|
| 0 | Foundation | Product vision, requirements, progressive disclosure and platform decisions | Complete: documentation scope; see evidence below |
| 1 | Local Inference | Run a small language model on ordinary hardware | In progress: 1A complete; 1B local inference validated; independent offline validation pending |
| 2 | Isolation | Establish and verify network isolation | Not started |
| 3 | Integration | .NET gateway, shared configuration, catalogue and provisioning services | Not started |
| 4 | Benchmarking | Resource estimation, measured compatibility and controlled comparisons | Not started |
| 5 | User Interface | Avalonia workbench, guided onboarding and configuration modes | Not started |
| 6 | Local Knowledge | Local retrieval and task-specific model guidance | Not started |
| 7 | Deployment | Windows installer, portable distribution and offline bundle | Not started |
| 8 | Publication | Automated Windows releases, educational guides and portfolio case study | Not started |

Phase 0 evidence and unresolved implementation selections: [PHASE_0.md](docs/phases/PHASE_0.md). These do not establish runtime readiness or verified compatibility.

## Phase 0: Foundation

**Purpose:** Define an evidence-based starting point without executable infrastructure.

**Scope and deliverables:** Documentation, primary-source research, accepted ADRs and future verification criteria. Approved product direction includes progressive disclosure and Windows-first delivery; this consolidation implements no future capabilities.

**Educational outcome:** Explain the project scope and distinguish proposals from evidence.

**Acceptance:** Required documents and links pass checks; open artifact/hardware decisions are disclosed.

## Phase 1: Local Inference

Implementation stages: **Phase 1A — Preparation** provided scripts, a pinned manifest and tutorial without runtime acquisition/execution. **Phase 1B — Execution and validation** is in progress: local inference validated; independent offline validation pending. Owner-supplied evidence establishes four CPU-only runs with portable D-drive storage on the recorded Windows 10 configuration. See [evidence and remaining procedure](docs/phases/PHASE_1.md). These stages retain the approved nine-phase sequence; Phase 1 is not complete.

**Purpose:** Keep the first experiment to one engine and one small model on CPU.

**Scope and deliverables:** Explicit engine acquisition; compatible model acquisition and checksum/provenance verification; reproducible Windows reference configuration, troubleshooting, initial compatibility evidence and baseline observations.

**Educational outcome:** Explain weights, quantisation, tokenisation and inference.

**Acceptance:** Record engine/model identity, exact invocation, successful CPU output and disconnected smoke test; document hardware, runtime observations, recovery steps and limitations. Do not require a gateway, UI or benchmark harness.

**Acceptance record:** Engine/model identity, published-digest matches, reproduction settings, successful local output, preliminary resource/performance observations and quality limitations are recorded in the Phase 1 evidence. Independent network-disconnected execution remains the acceptance blocker; defer it to an authorised environment where disconnection will not disrupt business operations or remote access. The application-level offline flag does not satisfy this criterion. Phase 2 isolation remains separate.

## Phase 2: Isolation

**Purpose:** Make offline claims testable at an explicit boundary.

**Scope and deliverables:** Security boundaries, offline execution and configuration safety. Network policy and evidence are defined in SECURITY.md, including negative tests and listener checks; preserve explicit provisioning and validate supported configuration/argument boundaries.

**Educational outcome:** Distinguish local inference from enforced isolation.

**Acceptance:** Inference works under the defined restrictions; attempted prohibited traffic is detected/blocked; configuration safety controls and residual risks are recorded. Phase 1's disconnected smoke test remains separate from enforced isolation evidence.

## Phase 3: Integration

**Purpose:** Expose local inference programmatically with visible settings.

**Scope and deliverables:** C#/.NET 10 ASP.NET Core gateway using the established local engine interface; shared configuration, extensible model catalogue and explicit provisioning services (F12, F14 and F15 foundations). Preserve a terminal workflow independent of the future GUI; define configuration/error behaviour.

**Educational outcome:** Trace HTTP requests and process boundaries.

**Acceptance:** A documented local client request succeeds; streaming where supported, failures and lifecycle handling are verified without commercial AI APIs. Shared settings, catalogue validation and approved acquisition behave consistently across consumers and preserve artifact integrity/provenance controls.

## Phase 4: Benchmarking

**Purpose:** Separate performance measurement from quality evaluation.

**Scope and deliverables:** Repeatable experiments with manifests, raw JSON/CSV data and metric definitions from docs/EXPERIMENTS.md. Hardware compatibility estimation and resource prediction use F13 inputs and are compared with measured validation; no algorithm is selected in this consolidation.

**Educational outcome:** Explain latency, throughput, memory and controlled comparisons.

**Acceptance:** Repeat trials with pinned artifacts/configuration and disclose spread, errors, quality rubric and limits; optional acceleration is labelled. Distinguish estimates from validated compatibility, explain uncertainty and compare resource predictions against measurements without promising memory use or model quality.

## Phase 5: User Interface

**Purpose:** Make local experimentation approachable while exposing inference settings.

**Scope and deliverables:** Avalonia workbench over the shared integration services, with guided onboarding, model selection and Beginner/Guided/Advanced modes (F08, F11, F12). Provide configuration import/export, reproducible profiles and equivalent terminal commands (F15), with visible status, estimates and metrics.

**Educational outcome:** Relate UI choices to underlying engine behaviour.

**Acceptance:** Newcomers can reach first inference with explainable recommendations and explicit provisioning approval; experienced users can inspect/override supported settings. Mode transitions retain configuration without reinstalling, exported profiles/terminal commands reproduce settings, and inference remains usable without the GUI. Validate on the Windows x64 target and document recovery from common errors.

## Phase 6: Local Knowledge

**Purpose:** Ground prompts in explicitly selected local material.

**Scope and deliverables:** Local ingestion, embeddings/retrieval, source attribution and storage/deletion controls; task-specific model guidance for local knowledge workloads (F09).

**Educational outcome:** Distinguish retrieval from training and inspect retrieval errors.

**Acceptance:** A repeatable local document experiment shows retrieved sources, evaluation, failure cases and deletion verification without unapproved data exposure. Explain task-specific recommendations and their evidence/limits without guaranteeing quality.

## Phase 7: Deployment

**Purpose:** Make the Windows x64 product accessible and reproducible through validated distributions.

**Scope and deliverables:** Windows source setup, one `Setup.exe`, portable ZIP and complete offline bundle under F10. Select installer technology here; prefer self-contained application distribution. Validate dependency/model redistribution rights, release integrity, notices, installation, upgrade, uninstallation and treatment of user configurations/models/results. Establish automated Windows packaging for Phase 8 releases. Docker and Linux VM/Proxmox workflows are deferred beyond initial Windows v1.0 delivery.

**Educational outcome:** Explain distribution choices, explicit provisioning, offline dependencies, storage ownership and safe cleanup.

**Acceptance:** Validate Windows installation/upgrade/removal and clean portable execution; the complete offline bundle installs and executes without network access under appropriate redistribution licences. Preserve user data according to explicit choices, publish checksums/notices, document troubleshooting and record code-signing/publisher-authentication decisions. Do not generalise validation to untested Windows versions or other platforms.

## Phase 8: Publication

**Purpose:** Publish an honest, evidence-based educational account.

**Scope and deliverables:** Automated Windows releases using Phase 7 packaging; comprehensive educational guides from onboarding through advanced experimentation, reproducible examples, measured findings and portfolio case study.

**Educational outcome:** Communicate decisions, limitations and reproducibility.

**Acceptance:** Windows release automation produces the approved distributions with integrity/licence material and validated setup guidance. Published claims trace to evidence; links/examples are checked; publication receives explicit owner authorisation. Cross-platform expansion starts only after completion of the stable Windows v1.0 product and separate approval.
