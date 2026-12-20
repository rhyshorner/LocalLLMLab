# Roadmap

This document alone owns phase status and sequencing. The owner-approved education-first realignment is documented at `241a268`. Phase 2, the overall Phase 3 inference foundation and Phase 4A–4C are owner-accepted. Phase 4D/4E and the integrated Phase 4 exit are implemented and verified under the owner's combined authorisation. Phase 5 and publication remain separately authorised work. Requirements and v1.0 acceptance live in [REQUIREMENTS.md](docs/REQUIREMENTS.md); curriculum and laboratories in [LEARNING_PATH.md](docs/LEARNING_PATH.md).

The former Isolation / Integration / Benchmarking / User Interface / Local Knowledge / Deployment / Publication sequence for Phases 2–8 is superseded below. In particular, full RAG implementation is deferred and Phase 6 now delivers educational laboratories. Preserve completed engineering and historical evidence rather than reopening Phase 1.

| Phase | Name | Status |
|---|---|---|
| 0 | Engineering Foundation | Complete under approved criteria |
| 1 | Local Inference Foundation | Complete: 1A/1B accepted, owner-verified inference and 292 successful assertions |
| 2 | Security and Execution Isolation | Complete and owner-accepted: safe owned launch, protected local access and termination demonstrated |
| 3 | Inference Integration | Complete and owner-accepted: typed execution, streaming, inspection, private records and safe diagnostics |
| 4 | Model and Hardware Intelligence | Complete under approved scope: 4A–4C accepted; 4D/4E and integrated exit implemented and verified |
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
| 2A | Threat model, trust boundaries and security requirements | Complete and accepted by owner |
| 2B | Pinned llama-server capability and security feasibility checks | Complete and accepted by owner |
| 2C | Process ownership, lifecycle and containment | Complete and accepted by owner |
| 2D | Local endpoint security and connectivity verification | Complete and owner-accepted: endpoint/connectivity foundation, targeted checks and contained-runtime smoke passed |

Exit: demonstrate safe launch, protected local access and termination of an owned inference process. This foundation exit is now satisfied by the combined 2B/2C/2D evidence. Distinguish application connectivity policy from OS-enforced isolation; the latter is not established. Authentication requirements remain intact under the owner-approved readiness exception. [SECURITY.md](SECURITY.md) owns requirements; [PHASE_2A.md](docs/phases/PHASE_2A.md) retains the original specification.

Phase 2A completion: SECURITY.md identifies assets, actors, entry points, trust boundaries, prioritised threats, mitigations and residual risks; S01–S12 map requirements to observable future positive/negative checks and phase allocations. The feasibility handoff prepares authentication, process ownership and resource-limit questions for 2B/2C. Local documentation links/anchors, mapping coverage, whitespace and documentation-only scope are checked. No runtime/security validation is claimed, no new ADR is needed, and Phase 0/1 evidence remains unchanged.

Phase 2B.2 checkpoint: reused the provisioned pinned artifacts; verified 51 native files against the archive; measured ordinary-user native launch, explicit owned loopback listener, inspection-route authentication, tokenisation and template application. [PHASE_2B.md](docs/phases/PHASE_2B.md) owns the capability matrix and evidence. Stopped at the public required health route before successful generation, streaming, rotation or remaining route tests. Output-limit semantics also remain unresolved. Temporary owned servers and credentials were cleaned up; no Phase 2C/2D implementation or acceptance is implied.

Earlier resumed checkpoint (historical): the owner approved only the conditional GET /health exception in SECURITY.md, recorded in ADR-012. Focused checks observed minimal startup/loading and ready health responses, no slot change across health queries, and authenticated model/metrics/property routes. The next alias gate found public GET /v1/health; stopped without extending the exception or sending generation requests. At that checkpoint health failure behaviour, credential rotation and outstanding capabilities/limits remained unverified; both servers and keys were cleaned up. The historical stop is preserved in the existing phase evidence.

Final Phase 2B exit: the owner refined the readiness exception to individually assessed read-only endpoints. Both health URLs meet the scoped conditions, including unavailable endpoints after missing-model failure. Remaining relevant routes reject unauthenticated access; actual old-session credentials are rejected by a new session. Authenticated generation/streaming, nonempty token round-trip, candidate log-probabilities, engine timings, context rejection, explicit request output bounds and representative single-slot scheduling are measured. [Current evidence](docs/phases/PHASE_2B.md#final-validation-under-the-behavioural-readiness-policy) preserves earlier stops and scopes all claims. Startup --predict is not a hard global ceiling; production requests must carry validated finite limits. All owned servers/keys were cleaned up. No security feasibility blocker remains for this configuration; hard caps, production lifecycle/admission and general network guarantees remain later work.

Phase 2C.1 exit: [synthetic evidence](docs/phases/PHASE_2C.md) supports unnamed kill-on-close Job Objects with suspended startup job-list assignment, exact handle ownership, normal/forced and owner-death descendant cleanup, unrelated-process preservation and fail-closed invalid assignment. Resource API readback and extra-worker rejection are measured without exhausting resources; no production thresholds or loaded-model enforcement guarantees are selected. Windows console-helper accounting is explicitly disclosed. The validation harness and evidence are reviewable, all observed validation processes exited, and generated compilation staging was cleaned up. No inference runtime or prior regression suite was executed. Remaining Phase 2C lifecycle implementation and all Phase 2D integration require separate authorisation.

Phase 2C.2 exit: the authorised [production foundation](docs/phases/PHASE_2C.md#phase-2c2-production-lifecycle-foundation) adds only Application process contracts, Infrastructure Windows lifecycle/interop and a package-free verification runner. Build and changed-boundary tests pass, including safe partial starts, cancellation, concurrent disposal, resource controls, unrelated preservation and unexpected owner death. The verified pinned server loads inside the job, authenticates on IPv4 loopback and exits through bounded forced-job fallback; no graceful protocol is assumed. Executable/file locks release and a warmed handle-count observation shows no per-lifecycle retention. Phase 2C is complete; Phase 2D and the complete inference adapter remain unstarted. The preceding 2C.1 paragraph is its historical checkpoint, not current implementation status.

Phase 2D exit: [endpoint/connectivity evidence](docs/phases/PHASE_2D.md) demonstrates explicit IPv4 startup, exact live listener and established-connection ownership before HTTP credentials, current-user-restricted key creation/cleanup, bounded authenticated requests/readiness, redirect/proxy rejection and safe occupied-port/race failure. Application offline controls block unauthorised requests, revoke approvals and cancel integrated transfers without auto-resume. The accepted lifecycle and new endpoint components work together with the pinned runtime; targeted checks/build pass and no unrelated listener was contacted or terminated. Earlier 2C checkpoint references to unstarted Phase 2D are historical. Overall Phase 2 is complete within its approved foundation scope; workflow integration, exhaustive security acceptance and disconnected operation remain later work.

## Phase 3: Inference Integration

| Slice | Scope |
|---|---|
| 3A | .NET solution and application contracts — owner-accepted; see [evidence](docs/phases/PHASE_3A.md) |
| 3B | Managed llama-server adapter and model lifecycle — owner-accepted; see [evidence](docs/phases/PHASE_3B.md) |
| 3C | Streaming generation and cancellation — owner-accepted; see [evidence](docs/phases/PHASE_3C.md) |
| 3D | Tokenisation, chat templates, timings and supported inspection — owner-accepted; see [evidence](docs/phases/PHASE_3D.md) |
| 3E | Structured inference records and diagnostics — owner-accepted; see [evidence and exit review](docs/phases/PHASE_3E.md) |

Exit: reusable .NET integration supports verified model execution, streaming, inspection and safe resource release. Implement the approved four-project structure incrementally, without unused feature scaffolding. Teach the request, contract, process and evidence boundaries. Respect pinned capability results from 2B. This scoped exit is satisfied by accepted 3A–3D evidence and the [3E implementation/exit review](docs/phases/PHASE_3E.md); no release-wide or persistent workbench acceptance is implied.

## Phase 4: Model and Hardware Intelligence

| Slice | Scope |
|---|---|
| 4A | Hardware and runtime capability inventory — Windows hardware/environment discovery owner-accepted; see [evidence](docs/phases/PHASE_4A.md) |
| 4B | Curated model catalogue and local GGUF import — owner-accepted; see [evidence](docs/phases/PHASE_4B.md) |
| 4C | Bounded GGUF structural and metadata inspection — owner-accepted; see [evidence](docs/phases/PHASE_4C.md) |
| 4D | Resource estimation and explainable recommendations — implemented and verified; see [evidence](docs/phases/PHASE_4D.md) |
| 4E | Model provisioning and storage management — implemented and verified, including overall Phase 4 exit; see [evidence](docs/phases/PHASE_4E.md) |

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

Phase 4 is complete under its approved foundation scope; stop before Phase 5. Provisioning adopts the existing connectivity policy. Desktop work, restricted I/O capture, runtime-specific graceful signalling, enforced model budgets and release work remain deferred. The [requirements register](docs/REQUIREMENTS.md#open-decisions-and-validation-register) retains open decisions. Phase 8 independent disconnected acceptance remains mandatory and unverified.

<!-- Historical anchor compatibility for retained Phase 0/1 records. -->
<a id="phase-1-local-inference"></a>
<a id="phase-8-publication"></a>

Historical Phase 1 and Phase 8 links refer to the current foundation evidence and release acceptance above; their old names do not restore superseded roadmap scope.
