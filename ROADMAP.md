# Roadmap

Approved sequence; educational documentation is maintained in every phase. Only this document owns phase status. No future phase is implemented by Phase 0.

| Phase | Name | Primary deliverable | Status |
|---|---|---|---|
| 0 | Foundation | Research, requirements and architecture decisions | Complete: documentation scope; see evidence below |
| 1 | Local Inference | Run a small language model on ordinary hardware | In progress: 1A complete; 1B local inference validated; independent offline validation pending |
| 2 | Isolation | Establish and verify network isolation | Not started |
| 3 | Integration | Develop a .NET inference gateway | Not started |
| 4 | Benchmarking | Compare models, quantisation and hardware | Not started |
| 5 | User Interface | Develop an Avalonia AI workbench | Not started |
| 6 | Local Knowledge | Experiment with RAG and document retrieval | Not started |
| 7 | Deployment | Reproducible Docker and VM deployment | Not started |
| 8 | Publication | GitHub documentation, tutorials and portfolio case study | Not started |

Phase 0 evidence and unresolved implementation selections: [PHASE_0.md](docs/phases/PHASE_0.md). These do not establish runtime readiness or verified compatibility.

## Phase 0: Foundation

**Purpose:** Define an evidence-based starting point without executable infrastructure.

**Scope and deliverables:** Documentation, primary-source research, ten ADRs and future verification criteria.

**Educational outcome:** Explain the project scope and distinguish proposals from evidence.

**Acceptance:** Required documents and links pass checks; open artifact/hardware decisions are disclosed.

## Phase 1: Local Inference

Implementation stages: **Phase 1A — Preparation** provided scripts, a pinned manifest and tutorial without runtime acquisition/execution. **Phase 1B — Execution and validation** is in progress: local inference validated; independent offline validation pending. Owner-supplied evidence establishes four CPU-only runs with portable D-drive storage on the recorded Windows 10 configuration. See [evidence and remaining procedure](docs/phases/PHASE_1.md). These stages retain the approved nine-phase sequence; Phase 1 is not complete.

**Purpose:** Keep the first experiment to one engine and one small model on CPU.

**Scope and deliverables:** Explicit engine acquisition; compatible model acquisition and checksum/provenance verification; reproducible Windows installation, troubleshooting and baseline observations.

**Educational outcome:** Explain weights, quantisation, tokenisation and inference.

**Acceptance:** Record engine/model identity, exact invocation, successful CPU output and disconnected smoke test; document hardware, runtime observations, recovery steps and limitations. Do not require a gateway, UI or benchmark harness.

**Acceptance record:** Engine/model identity, published-digest matches, reproduction settings, successful local output, preliminary resource/performance observations and quality limitations are recorded in the Phase 1 evidence. Independent network-disconnected execution remains the acceptance blocker; defer it to an authorised environment where disconnection will not disrupt business operations or remote access. The application-level offline flag does not satisfy this criterion. Phase 2 isolation remains separate.

## Phase 2: Isolation

**Purpose:** Make offline claims testable at an explicit boundary.

**Scope and deliverables:** Network policy and evidence defined in SECURITY.md, including negative tests and listener checks.

**Educational outcome:** Distinguish local inference from enforced isolation.

**Acceptance:** Inference works under the defined restrictions; attempted prohibited traffic is detected/blocked; residual risks are recorded.

## Phase 3: Integration

**Purpose:** Expose local inference programmatically with visible settings.

**Scope and deliverables:** C#/.NET 10 ASP.NET Core gateway using the established local engine interface, configuration and error documentation.

**Educational outcome:** Trace HTTP requests and process boundaries.

**Acceptance:** A documented local client request succeeds; streaming where supported, failures and lifecycle handling are verified without commercial AI APIs.

## Phase 4: Benchmarking

**Purpose:** Separate performance measurement from quality evaluation.

**Scope and deliverables:** Repeatable experiments with manifests, raw JSON/CSV data and metric definitions from docs/EXPERIMENTS.md.

**Educational outcome:** Explain latency, throughput, memory and controlled comparisons.

**Acceptance:** Repeat trials with pinned artifacts/configuration and disclose spread, errors, quality rubric and limits; optional acceleration is labelled.

## Phase 5: User Interface

**Purpose:** Make local experimentation approachable while exposing inference settings.

**Scope and deliverables:** Desktop workflow over the gateway with visible model/configuration, status and metrics.

**Educational outcome:** Relate UI choices to underlying engine behaviour.

**Acceptance:** Users can configure and run local inference, inspect effective settings and recover from common errors on tested platforms.

## Phase 6: Local Knowledge

**Purpose:** Ground prompts in explicitly selected local material.

**Scope and deliverables:** Local ingestion, embeddings/retrieval, source attribution and storage/deletion controls.

**Educational outcome:** Distinguish retrieval from training and inspect retrieval errors.

**Acceptance:** A repeatable local document experiment shows retrieved sources, evaluation, failure cases and deletion verification without unapproved data exposure.

## Phase 7: Deployment

**Purpose:** Reproduce the established workflow in isolated deployment environments.

**Scope and deliverables:** Docker and Linux VM instructions, Proxmox notes where tested, explicit provisioning and boundary documentation.

**Educational outcome:** Explain host/guest/container and networking trade-offs.

**Acceptance:** Repeat installation/inference in clean documented environments; retain artifact and network evidence and mark untested environments.

## Phase 8: Publication

**Purpose:** Publish an honest, evidence-based educational account.

**Scope and deliverables:** Curated tutorials, reproducible examples, measured findings and portfolio case study.

**Educational outcome:** Communicate decisions, limitations and reproducibility.

**Acceptance:** Published claims trace to evidence; links/examples are checked; publication receives explicit owner authorisation.
