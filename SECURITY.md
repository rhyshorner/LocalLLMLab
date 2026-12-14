# Privacy, security and offline execution

Approved product requirements, not verified security guarantees. Existing Phase 1 artifact/path controls and owner evidence are preserved in [Phase 1](docs/phases/PHASE_1.md). Managed-server security is not implemented or validated. [Phase 2A](docs/phases/PHASE_2A.md) specifies the future threat-modelling task; this document sets its approved baseline rather than claiming that task is complete.

## Privacy and connectivity policy

Require no mandatory accounts, telemetry, automatic crash-report transmission or advertising infrastructure. Use local inference and bundled local education. External connectivity requires explicit authorisation; controlled connectivity is the default policy. Application offline mode disables application-managed external requests, not all operating-system or third-party traffic. Do not describe it as OS-enforced isolation.

Separate explicit provisioning from execution. Record sources, revisions, hashes and licences. Missing resources fail clearly; no hidden download, silent cloud/backend fallback, automatic update check or automatic install. Manual update checks and runtime/model replacement remain explicit user actions.

Provide configurable local conversation history, temporary conversations, explicitly saved experiments, user-controlled retention/deletion and exports. Exclude prompt/response content from diagnostic logs by default. Do not promise forensic-grade deletion or absence of OS traces. Existing Phase 1 result/transcript files can contain prompts and outputs; they are historical experimental records, not proof of the future diagnostic logging policy.

## Native process and endpoint requirements

Run as an ordinary Windows user; ordinary inference requires no administrator privileges. Require verified runtime identity, structured argument passing, controlled working directory/environment, owned-process lifecycle, safe shutdown/orphan prevention, bounded execution/cancellation and failure containment. Preserve existing integrity and filesystem safety controls.

Bind managed llama-server explicitly to IPv4 loopback and use session-specific endpoint authentication. Loopback binding alone is not a complete security boundary. Validate authentication support and behaviour against the actual pinned runtime; do not silently weaken the protected endpoint requirement if capabilities are absent. Exact authentication implementation is open until Phase 2B feasibility checks.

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

## Threat-model baseline and verification allocation

Assets include prompts, responses, experiment/conversation history, artifacts, manifests, endpoint credentials and host resources. Candidate trust boundaries include acquisition/import, filesystem ownership, UI/application/infrastructure, managed native process and loopback clients. These are approved starting inputs; Phase 2A must assess threats and meaningful guarantees without inventing evidence.

| Risk area | Required treatment and future evidence |
|---|---|
| Unintended requests, downloads or fallback | Authorised request paths, offline-policy behaviour, missing-resource and remote-reference failures |
| Malformed/compromised artifacts | Provenance, digest/identity checks, parser validation and least privilege; disclose residual native parser risk |
| Unauthorised endpoint access or exhaustion | Explicit IPv4 loopback, session authentication, rejected unauthenticated/incorrectly authenticated requests, bounded owned execution |
| Orphans or runaway execution | Owned lifecycle, cancellation, shutdown, restart/crash/failure cases and resource-limit feasibility |
| Sensitive content in logs/exports | Default content exclusion, explicit saving/export and retention/deletion behaviour |
| Generated-content misuse | Data-only rendering, no script execution, remote fetch or automatic command authority |

Phase 2B tests actual pinned server capabilities and security feasibility, without assuming upstream support. Phase 2C implements owned lifecycle/containment. Phase 2D records runtime/configuration/OS, listener addresses, endpoint access behaviour and application connectivity behaviour, including negative tests demonstrating rejection of prohibited requests. Check unintended IPv6 or non-loopback exposure and restart/missing-resource cases. Where additional OS restrictions are selected, record their exact rules and test their claimed enforcement separately. Observation with no packets alone is not enforcement evidence.

Independent disconnected acceptance remains mandatory and unverified in Phase 8. Follow the [offline acceptance scenario](docs/REQUIREMENTS.md#offline-acceptance-scenario), explicitly retaining the deferred Phase 1 configuration requirement. Successful CLI `--offline` execution is a working assumption, not independent verification. Do not disconnect networks or alter firewall policy during documentation realignment.

## Reporting

Do not put secrets, private documents or sensitive exploit details in public issues. Use private GitHub vulnerability reporting if offered by the repository. No private channel or feature has been verified; otherwise request a private channel from the maintainer with a non-sensitive message. No response SLA or supported release series is established yet.
