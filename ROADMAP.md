# Roadmap

This document alone owns phase status and sequencing. The owner-approved education-first product and architectural realignment is documented at `241a268`. The owner subsequently authorised Phase 2A only; later work and publication require separate authorisation. Requirements and v1.0 acceptance live in [REQUIREMENTS.md](docs/REQUIREMENTS.md); curriculum and laboratories in [LEARNING_PATH.md](docs/LEARNING_PATH.md).

The former Isolation / Integration / Benchmarking / User Interface / Local Knowledge / Deployment / Publication sequence for Phases 2–8 is superseded below. In particular, full RAG implementation is deferred and Phase 6 now delivers educational laboratories. Preserve completed engineering and historical evidence rather than reopening Phase 1.

| Phase | Name | Status |
|---|---|---|
| 0 | Engineering Foundation | Complete under approved criteria |
| 1 | Local Inference Foundation | Complete: 1A/1B accepted, owner-verified inference and 292 successful assertions |
| 2 | Security and Execution Isolation | In progress: 2A documentation complete, ready for owner review; 2B–2D not started |
| 3 | Inference Integration | Not started |
| 4 | Model and Hardware Intelligence | Not started |
| 5 | Desktop Workbench and Onboarding | Not started |
| 6 | Educational Laboratories | Not started |
| 7 | Product Integration and Packaging | Not started |
| 8 | Release Acceptance and Publication | Not started |

## Phase 0: Engineering Foundation

Preserve the repository foundation, MIT licensing, persistent AGENTS.md, initial requirements, educational material and historical decisions. [Phase 0 evidence](docs/phases/PHASE_0.md) remains the historical acceptance record; original open questions are dated, not current status declarations.

## Phase 1: Local Inference Foundation

Preserve portable artifact storage/provisioning, pinned llama.cpp/GGUF manifests, integrity and filesystem protections, exact inference observations and limitations. [Phase 1 evidence](docs/phases/PHASE_1.md) records four owner-supplied CPU-only runs on one Windows 10 Pro x64 machine and owner-passed Windows PowerShell 5.1 suites: 243 storage plus 49 safety assertions, 292 in total. Safety uses synthetic native probes; this is not llama-server verification.

Phase 1A, Phase 1B and overall Phase 1 are complete under approved criteria. Do not rerun completed tests or inference for this documentation task. Local GGUF execution with `--offline` supports a reasonable offline working assumption only. Independent disconnected offline acceptance remains unverified and mandatory in Phase 8, neither passed nor waived. The historical acceptance and observations remain intact.

## Phase 2: Security and Execution Isolation

| Slice | Scope | Status |
|---|---|---|
| 2A | Threat model, trust boundaries and security requirements | Complete: documentation deliverables and focused consistency checks; ready for owner review |
| 2B | Pinned llama-server capability and security feasibility checks | Not started |
| 2C | Process ownership, lifecycle and containment | Not started |
| 2D | Local endpoint security and connectivity verification | Not started |

Exit: demonstrate safe launch, protected local access and termination of an owned inference process. This overall Phase 2 exit is not yet met. Distinguish application connectivity policy from OS-enforced isolation. Authentication requirements must not be silently weakened if the runtime cannot satisfy them. [SECURITY.md](SECURITY.md) owns the assessed threat model and requirements; [PHASE_2A.md](docs/phases/PHASE_2A.md) retains the bounded task specification.

Phase 2A completion: SECURITY.md identifies assets, actors, entry points, trust boundaries, prioritised threats, mitigations and residual risks; S01–S12 map requirements to observable future positive/negative checks and phase allocations. The feasibility handoff prepares authentication, process ownership and resource-limit questions for 2B/2C. Local documentation links/anchors, mapping coverage, whitespace and documentation-only scope are checked. No runtime/security validation is claimed, no new ADR is needed, and Phase 0/1 evidence remains unchanged.

## Phase 3: Inference Integration

| Slice | Scope |
|---|---|
| 3A | .NET solution and application contracts |
| 3B | Managed llama-server adapter and model lifecycle |
| 3C | Streaming generation and cancellation |
| 3D | Tokenisation, chat templates, timings and supported inspection |
| 3E | Structured inference records and diagnostics |

Exit: reusable .NET integration supports verified model execution, streaming, inspection and safe resource release. Implement the approved four-project structure incrementally, without unused feature scaffolding. Teach the request, contract, process and evidence boundaries. Respect pinned capability results from 2B.

## Phase 4: Model and Hardware Intelligence

| Slice | Scope |
|---|---|
| 4A | Hardware and runtime capability inventory |
| 4B | Curated model catalogue and local GGUF import |
| 4C | GGUF metadata inspection |
| 4D | Resource estimation and explainable recommendations |
| 4E | Model provisioning and storage management |

Exit: hardware-aware model selection, inspection, import and verified provisioning. Teach detected hardware versus validated backend support, explain assumptions and preserve artifact ownership/provenance.

## Phase 5: Desktop Workbench and Onboarding

| Slice | Scope |
|---|---|
| 5A | Avalonia shell and navigation |
| 5B | Zero-prerequisite onboarding and guided journeys |
| 5C | Functional local chat |
| 5D | Model management and hardware interfaces |
| 5E | Educational content and contextual explanations |
| 5F | Settings, privacy controls and conversation persistence |

Exit: a beginner can prepare and use a local model without a terminal or mandatory lessons. Support interchangeable journeys and optional educational depth, not permanently separated modes.

## Phase 6: Educational Laboratories

| Slice | Scope |
|---|---|
| 6A | Tokenisation Explorer |
| 6B | Sampling Playground |
| 6C | Context Explorer |
| 6D | Model Inspector |
| 6E | Hardware and Memory Explorer |
| 6F | Inference Inspector |
| 6G | Performance Laboratory |
| 6H | Model Comparison Laboratory |
| 6I | Curriculum completion |

Deliver bounded vertical slices with incremental shared orchestration and experiment persistence. Exit: all eight laboratories are functional, educationally meaningful and explicit about evidence provenance. Complete the eight-domain curriculum at three independent depths. Laboratories teach concepts; recorded experiments investigate questions. No speculative plugin framework or mandatory full RAG implementation.

## Phase 7: Product Integration and Packaging

| Slice | Scope |
|---|---|
| 7A | Integrated workflows and experiment portability |
| 7B | Accessibility, usability and error recovery |
| 7C | Self-contained Windows release publishing |
| 7D | Installer and portable edition |
| 7E | Complete offline starter bundle |
| 7F | Upgrade, migration and uninstall behaviour |

Exit: intended distributions are ready for release acceptance, subject to redistribution rights. Require repeatable versioned artifacts, checksums/notices, retained user data and explicit runtime/model replacement. Test migrations if persistent schemas exist. Packaging is not authorisation to publish. Teach installation versus provisioning and application-managed versus externally referenced storage.

## Phase 8: Release Acceptance and Publication

| Slice | Scope |
|---|---|
| 8A | Clean-machine installation and onboarding |
| 8B | Independently disconnected offline verification |
| 8C | Security, data integrity and lifecycle acceptance |
| 8D | Documentation and educational accuracy review |
| 8E | GitHub presentation, screenshots and portfolio case study |
| 8F | Owner-approved v1.0 publication |

Exit: satisfy all [mandatory v1.0 acceptance criteria](docs/REQUIREMENTS.md#mandatory-v10-acceptance), including the [offline scenario](docs/REQUIREMENTS.md#offline-acceptance-scenario) and release quality gates. The deferred independent Phase 1 offline requirement is explicitly included, with a separate Phase 1 configuration check if the bundled configuration changes. A disconnected smoke test does not certify sustained isolation. Publish claims traceable to evidence and obtain explicit owner approval before release.

## Potential intermediate milestones

Phase 3 Developer Preview; Phase 5 Early Alpha; Phase 6 Educational Alpha; Phase 7 Beta; Phase 8 v1.0. These are potential checkpoints, not automatic publication authorisations.

## Next authorised task boundary

Phase 2A documentation is complete and ready for owner review. Stop here: Phase 2B capability/security feasibility checks await separate authorisation. No application code, dependencies, artifacts, native processes or network settings were introduced or changed in Phase 2A; no tests or inference were rerun. Open technical decisions remain in the [requirements register](docs/REQUIREMENTS.md#open-decisions-and-validation-register). Endpoint protection cannot be weakened to work around a later feasibility failure.

<!-- Historical anchor compatibility for retained Phase 0/1 records. -->
<a id="phase-1-local-inference"></a>
<a id="phase-8-publication"></a>

Historical Phase 1 and Phase 8 links refer to the current foundation evidence and release acceptance above; their old names do not restore superseded roadmap scope.
