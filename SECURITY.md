# Privacy, security and offline execution

This document contains the owner-accepted Phase 2A threat assessment and security requirements against the approved architecture at `241a268`. Requirements are distinct from verification evidence: [Phase 2B](docs/phases/PHASE_2B.md) records partial pinned-server observations and a blocking required-route authentication gap, not production security acceptance. Existing Phase 1 artifact/path controls and owner evidence are preserved in [Phase 1](docs/phases/PHASE_1.md). [ROADMAP.md](ROADMAP.md) owns completion status; [the Phase 2A specification](docs/phases/PHASE_2A.md) defines the threat-model task's scope.

## Privacy and connectivity policy

Require no mandatory accounts, telemetry, automatic crash-report transmission or advertising infrastructure. Use local inference and bundled local education. External connectivity requires explicit authorisation; controlled connectivity is the default policy. Application offline mode disables application-managed external requests, not all operating-system or third-party traffic. Do not describe it as OS-enforced isolation.

Separate explicit provisioning from execution. Record sources, revisions, hashes and licences. Missing resources fail clearly; no hidden download, silent cloud/backend fallback, automatic update check or automatic install. Manual update checks and runtime/model replacement remain explicit user actions.

Permitted external application requests are user-approved artifact provisioning and explicitly requested manual update checks, limited to the purpose and destinations presented to the user. Approval for a download is not permission to transmit prompts, outputs or saved records. Destination changes or redirects must remain within the approved scope or fail for renewed approval; exact request handling awaits implementation. Browsing a source link requires an explicit user action and must not occur as a side effect of rendering content.

In application offline mode, refuse new external requests and cancel application-managed external transfers already in progress; do not resume them automatically on leaving offline mode. Local files, bundled education and the protected IPv4 loopback inference endpoint remain usable. Native execution must use local artifacts with no remote resolution or fallback. Native egress behaviour remains a separate Phase 2B/2D validation question, not a guarantee conferred by the application setting.

Provide configurable local conversation history, temporary conversations, explicitly saved experiments, user-controlled retention/deletion and exports. Exclude prompt/response content from diagnostic logs by default. Do not promise forensic-grade deletion or absence of OS traces. Existing Phase 1 result/transcript files can contain prompts and outputs; they are historical experimental records, not proof of the future diagnostic logging policy.

## Native process and endpoint requirements

Run as an ordinary Windows user; ordinary inference requires no administrator privileges. Require verified runtime identity, structured argument passing, controlled working directory/environment, owned-process lifecycle, safe shutdown/orphan prevention, bounded execution/cancellation and failure containment. Preserve existing integrity and filesystem safety controls.

Bind managed llama-server explicitly to IPv4 loopback and use session-specific endpoint authentication. Loopback binding alone is not a complete security boundary. Validate authentication support and behaviour against the actual pinned runtime; do not silently weaken the protected endpoint requirement if capabilities are absent. Exact authentication implementation is open until Phase 2B feasibility checks.

Keep session credentials out of ordinary logs, exports and error messages; replace them on a new managed-server session. All exposed inference, inspection and administrative routes must have assessed access behaviour. If a necessary route cannot be protected, block that configuration rather than silently exposing it. Credential delivery, route coverage and possible command-line/environment exposure are feasibility questions, not chosen mechanisms.

Launch only the deliberately selected verified executable with validated application settings; do not resolve an arbitrary executable from the search path, interpret shell text or adopt a pre-existing listener after a port conflict. Track the owned process instance and its children as applicable; never terminate a process solely because its name or port matches. Bound startup/readiness, generation, cancellation and shutdown waits. On failure, report the termination reason and cleanup outcome without reporting success or retrying through an unapproved backend.

Initial execution is one loaded model and one active generation with sequential comparisons. Investigate Windows Job Objects (OS facilities for grouping and controlling child processes) where justified. Do not prematurely mandate them. Exact containment mechanisms and enforceable resource limits remain open; distinguish intended limits from demonstrated enforcement.

## Artifact and output authority

Treat downloads and imported GGUF files as potentially untrusted. Preserve digest verification and safe storage; validate imports appropriately and disclose unknown provenance. Integrity means agreement of bytes; provenance describes origin; authenticity concerns trusted identity; none alone establishes safe execution. Ordinary cleanup/uninstall must never delete externally referenced models.

Treat model output as untrusted data. Never automatically execute generated commands, modify files, install software or contact external services. Render supported content without embedded script execution or automatic remote-resource fetching. Education about autonomous tools or retrieval does not grant execution authority.

## Boundaries and limitations

| Boundary | Meaning and limitation |
|---|---|
| Local inference | Computation stays local; this alone says nothing about egress or retention |
| Application offline mode | Disables application-managed external requests; not OS network isolation |
| Authenticated IPv4 loopback endpoint | Reduces unintended service exposure; local processes and credential handling still matter |
| Separate owned process | Enables lifecycle control and failure handling; is not a security sandbox |
| OS-enforced network isolation | Requires separately defined/enforced rules; not a mandatory v1.0 sandbox commitment |
| Independently disconnected environment | External connectivity is independently removed for acceptance; does not certify sustained isolation |

Do not claim protection against a compromised OS, malicious administrators or sophisticated same-user malware. No sandbox, universal egress guarantee or security certification is established. The prior security text's implication that mandatory Phase 2 OS egress-denial controls were already selected is superseded by this application-policy baseline; preserve the requirement to define boundaries and validate actual claims.

## Threat assessment

Scope is the planned ordinary-user Windows desktop, its application/infrastructure boundaries, managed llama-server and user-selected local artifacts. Assume a functioning OS permission boundary and a dedicated user-controlled artifact directory without hostile concurrent modification. A legitimate user can make mistakes or choose malicious content. Remote publishers, downloaded/imported files, generated text and unrelated local clients are untrusted. Publishers are not authenticated merely because bytes match a manifest. Other local clients can attempt access; sophisticated same-user malware, malicious administrators and a compromised OS exceed the promised protection.

Assets are private prompts/responses and conversation/experiment history; integrity and provenance of model/runtime/configuration/evidence files; session credentials; user-owned external models; and host CPU, RAM, disk and process availability. The principal actors are the authorised user, application and native child, external artifact providers, unrelated local clients and authors of untrusted files/output. The application may request approved downloads and manage its own files/processes; neither a model nor its output gains those permissions.

### Entry points and trust boundaries

| Boundary | Entry point and authority at risk | Required handling |
|---|---|---|
| External source to local artifacts | Download URLs, redirects, archives, manifests and imported GGUF | Approved acquisition, provenance/integrity checks, safe extraction and format/compatibility checks before use |
| User-selected storage to managed operations | Managed directories, externally referenced files, configuration paths and cleanup | Validate paths and ownership; preserve existing containment/reparse protections; never treat an external reference as deletable managed storage |
| Desktop to Application to Infrastructure | Settings, prompts, navigation actions and typed use cases | Validate settings at the application boundary and native translation; a view cannot grant arbitrary shell or network authority |
| Infrastructure to native process | Executable/dependencies, arguments, working directory/environment, readiness and shutdown | Verified runtime identity, explicit executable, structured arguments and owned lifecycle; separate process is not a sandbox |
| Local client to managed endpoint | Loopback requests, credential delivery, routes and port selection | Explicit IPv4 loopback, session authentication and bounded requests; refuse a foreign listener or unprotected required route |
| Runtime/output to display and records | Streaming text/errors, templates, Markdown, diagnostics and exports | Treat as untrusted data; no executable rendering/remote fetch; separate private records from content-free default diagnostics |
| Persistent records to user deletion/export | Saved history, experiments, temporary conversations and export destinations | Explicit saving/export/deletion, retention controls and preservation of prior runs; no external-model cleanup |

Application layer separation aids validation and observability; it is not an OS privilege boundary. The native process has the ordinary user's potential file/network authority, so lifecycle controls cannot promise protection from arbitrary malicious native execution.

### Prioritised threats

Priorities below are qualitative implementation sequencing, not measured likelihoods or release defect grades. High means potential private-data disclosure, arbitrary execution, destructive writes or loss of host availability; Medium means bounded failures or misleading diagnostics/evidence. Requirement IDs refer to the verification mapping below.

| Threat | Priority and plausible failure | Mitigation requirements | Residual risk or blocked claim |
|---|---|---|---|
| T1 Malformed or substituted artifact | High: malicious GGUF/parser input, replaced executable/dependency, archive escape | S01, S02, S04 | Digest agreement is not authenticity/safety; parser flaws and hostile file replacement remain possible |
| T2 Unauthorised endpoint use | High: unrelated client invokes generation/admin routes, consumes resources or reads responses; app connects to a foreign listener | S03, S05, S06 | Authentication coverage and credential exposure unknown until 2B; no defence promised against sophisticated same-user malware |
| T3 Unintended communication | High: hidden acquisition, redirect, remote reference or output resource discloses data | S07, S08, S10 | Application policy cannot suppress all native/OS traffic; native behaviour unverified |
| T4 Lost process ownership or exhaustion | High: hung load/generation, crash/restart, orphaned child, concurrent model load or unbounded disk/memory consumption | S05, S06 | Hard limits and termination after abrupt parent death need mechanism-specific evidence; no current enforceable memory ceiling |
| T5 Filesystem damage | High: path traversal/reparse redirection, mistaken cleanup of an external model, partial writes after failure | S01, S02, S09 | Phase 1 checks are not protection against hostile concurrent path replacement; new persistence behaviour is unverified |
| T6 Private content/credential disclosure | High: prompts in errors/logs, exported records or session secrets persist unexpectedly | S03, S09 | Explicit exports remain sensitive; OS paging/crash traces and forensic recovery are outside deletion guarantees |
| T7 Generated output gains authority | High: command-like text, embedded script or remote image/link triggers actions | S08 | Output can still mislead a user who chooses to act on it; it is not authoritative advice |
| T8 Misleading success or evidence | Medium: cleanup masks original failure, unsupported observation appears measured, rerun overwrites history | S06, S09, S11 | Missing runtime observations remain unavailable; diagnostics do not prove absence of other failures |

Preserve the existing Phase 1 disclosures: extracted DLLs are not individually rehashed on reuse; concurrent manifest/path mutation, forced termination, disk exhaustion, locked-file cleanup and shared-process environment scopes remain unverified. They are inputs to future checks, not reasons to reopen completed Phase 1 acceptance or claim that existing suites cover managed-server security.

## Requirements-to-verification mapping

These IDs identify the requirements in this document without creating a second requirements catalogue. They are verification obligations, not passed checks. [Phase 2B evidence](docs/phases/PHASE_2B.md) identifies the limited observations already made and what remains blocked or unexecuted. Phase 2B establishes capability/security feasibility; 2C implements lifecycle/containment; 2D validates endpoint/connectivity behaviour. Later feature checks stay with their implementation phases. A negative test deliberately exercises a prohibited action or failure. Document checks performed in Phase 2A do not satisfy any runtime check here. The observed public health route is a blocker under the current requirements, not an approved exception.

| ID / requirement reference | Observable acceptance and negative checks | Allocation |
|---|---|---|
| S01 Artifact identity and trust: Artifact and output authority | Record selected runtime/model identity and digest/provenance; reject wrong digest, missing/replaced executable, malformed import and escaping archive/path inputs before use. Assess executable/dependency identity coverage and disclose unknown provenance rather than calling it safe | 2B identity feasibility; 2C launch gate; 4B/4E import/provisioning; 8 integrity acceptance |
| S02 Storage/ownership: Artifact and output authority; entry-point boundaries | Retain existing filesystem controls; reject traversal/reparse escapes, distinguish managed/external ownership and show cleanup never removes an externally referenced model. Record residual path-replacement risk | 2C working/temp path controls; 4E ownership; 7F uninstall; 8 integrity acceptance |
| S03 Session authentication: Native process and endpoint requirements | Using the pinned server, inventory routes/methods including health/inspection/admin; valid session succeeds, absent/wrong/previous-session credentials fail on protected routes. Verify secrets absent from ordinary errors/logs/exports; assess command-line/environment delivery exposure. Any necessary unprotectable route blocks the configuration | 2B feasibility and route coverage; 2D endpoint/session checks; 3/5 logging integration |
| S04 Normal-user structured launch: Native process and endpoint requirements | Launch as ordinary user with selected executable and controlled working directory/environment; reject unsupported/unsafe arguments, shell metacharacter injection and unexpected executable resolution. Identify loaded-dependency trust assumptions; no elevation prompt for ordinary inference | 2B runtime argument feasibility; 2C lifecycle implementation; 2D integrated checks |
| S05 Endpoint binding and ownership: Native process and endpoint requirements | Record explicit 127.0.0.1 listener and intended owner; check absence of unintended IPv6/non-loopback listener and remote access. A port occupied by an unrelated process must cause clear failure, never adoption or termination of that process | 2B bind/readiness feasibility; 2C ownership/conflict behaviour; 2D listener/access checks |
| S06 Bounded lifecycle/resources: Native process and endpoint requirements | Record startup, generation, cancellation and shutdown bounds, one-model/one-generation enforcement and termination reason. Exercise load failure, hangs/timeouts, cancellation, crash, restart, abrupt parent exit and disk-full/locked cleanup; verify owned descendants terminate and unrelated processes survive, or record a blocker. Distinguish rejected configuration limits from OS-enforced caps | 2B runtime feasibility; 2C containment and failure tests; 2D integrated lifecycle; 3 streaming/cancellation integration |
| S07 Permitted requests/offline policy: Privacy and connectivity policy | Approved request succeeds only within its scope; absent approval, unapproved redirect, missing local artifact and remote reference fail clearly. Enter offline mode during a transfer: cancel it, block subsequent external requests and avoid automatic resumption. Verify local files/education/authenticated loopback remain usable; inspect native network behaviour separately | 2B native local-only feasibility; 2D endpoint/native connectivity evidence; 3/4/5 application request/setting integration |
| S08 Output authority: Artifact and output authority | Render script-like text, command text and remote-resource references without execution, file mutation, install or external fetch; explicit user actions remain distinct. Reject unsafe settings before native translation | 2C argument/control boundary; 3/5 rendering integration; 6 laboratory reuse |
| S09 Private data and record integrity: Privacy and connectivity policy | Marked test prompts/responses/session credentials absent from default diagnostics and failure output; explicit saved records/export preserve intended content and historical runs. Verify temporary/history retention, explicit deletion and interrupted writes without silently losing prior records. Cleanup preserves external models | 2C lifecycle diagnostic redaction; 3 structured records; 5 history/retention; 6/7 exports, persistence and migration; 8 acceptance |
| S10 No implicit services: Privacy and connectivity policy | Ordinary startup/inference has no account requirement, telemetry, crash transmission, advertising request, automatic update or fallback; missing resources fail locally. Check helpers and negative cases, not just successful generation | 2B runtime feasibility; 2D native/request-path checks; 5/7 application/distribution integration |
| S11 Honest diagnostics/claims: Boundaries and limitations; threat assessment | Preserve original error plus cleanup outcome; mark unsupported observations unavailable and separate measured/estimated/simulated results. Do not equate zero observed packets, loopback or a child process with enforced isolation; retain identity/configuration and collection limits with evidence | 2B capability record; 2C/2D failure evidence; 3/6 records/education; 8 documentation accuracy |
| S12 Independent disconnection: Boundaries and limitations | Execute the existing offline acceptance scenario, including separate Phase 1 pinned-configuration evidence if the bundle differs; record how disconnection was independently established | 8B only; remains unverified and mandatory |

Future evidence must identify OS/user context, pinned artifact/runtime/configuration, action, expected versus actual result, listener/process ownership where relevant and collection limits. Keep secrets and private content out of diagnostic evidence. Where additional OS restrictions are selected, record exact rules and test enforcement separately. A capture with no observed packets alone is not enforcement evidence. Repeat checks only when changed boundaries/builds invalidate them.

## Feasibility handoff and supported claims

The authoritative [open decision register](docs/REQUIREMENTS.md#open-decisions-and-validation-register) holds unresolved choices. The following questions bound future evaluation; no mechanism or runtime capability is selected here.

- **2B endpoint feasibility:** Can the pinned executable bind explicitly to IPv4 loopback and authenticate every needed route? How are session credentials delivered, rotated and kept out of logs/errors? What readiness behaviour is safe before authenticated use? Can local-only artifact execution avoid remote resolution? If protection cannot be met, report a blocker and seek an approved resolution; never remove authentication to proceed.
- **2C lifecycle candidates:** Consider tracking the owned process/children with bounded graceful shutdown and verified forced termination of owned instances. Compare whether a Windows Job Object is justified for descendant lifetime and abrupt parent-exit handling; assess assignment/failure behaviour in the intended ordinary-user environment. Do not rely only on a remembered PID or process name. No particular containment mechanism is mandated before evidence.
- **2B/2C resource feasibility:** Identify runtime-supported context/output/concurrency limits, supervisory timeouts and any justified OS-enforced resource controls. Define exact limits and units when implemented; assess memory/CPU/disk behaviour, cleanup and failure reporting. Admission estimates and one-active-generation policy are not hard memory/CPU/disk caps. If an essential bound cannot be enforced, disclose the gap and block claims that depend on it.

After successful implementation and the mapped checks, support only scoped claims: rejection of unauthorised requests on verified routes, management/termination of the application's owned process under tested failure cases, enforcement of application-managed connectivity policy, and documented record/ownership controls. These are intended guarantees, **not currently demonstrated**. Phase 1's 292 owner-passed assertions remain separate evidence for their original scope.

No new architectural decision is necessary: ADR-007 and ADR-012 already authorise this direction. Authentication, containment and enforceable resource limits remain unresolved rather than implicitly chosen by this assessment. Independent disconnected acceptance remains mandatory and unverified in Phase 8 under the [offline scenario](docs/REQUIREMENTS.md#offline-acceptance-scenario). Successful CLI `--offline` execution does not satisfy it. No network disconnection or firewall change occurs in Phase 2A.

## Reporting

Do not put secrets, private documents or sensitive exploit details in public issues. Use private GitHub vulnerability reporting if offered by the repository. No private channel or feature has been verified; otherwise request a private channel from the maintainer with a non-sensitive message. No response SLA or supported release series is established yet.
