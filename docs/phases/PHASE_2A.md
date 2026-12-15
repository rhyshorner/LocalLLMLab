# Phase 2A task specification: threat model and security requirements

Status and completion evidence are owned by [ROADMAP.md](../../ROADMAP.md#phase-2-security-and-execution-isolation). This retained specification defines the authorised Phase 2A scope; the assessed threat model and requirements-to-verification mapping are maintained only in [SECURITY.md](../../SECURITY.md#threat-assessment). Completing this documentation does not authorise Phase 2B or demonstrate runtime security.

## Objective and inputs

Define a lightweight threat model, explicit trust boundaries and meaningful security requirements for the approved local desktop and managed llama-server architecture. Reuse [SECURITY.md](../../SECURITY.md), [architecture](../ARCHITECTURE.md), [ADR-007](../adr/ADR-007.md), [ADR-012](../adr/ADR-012.md), the [open decision register](../REQUIREMENTS.md#open-decisions-and-validation-register) and historical [Phase 1 evidence](PHASE_1.md). Preserve completed Phase 0/1 acceptance, manifests and existing protections; do not reopen their testing.

## Bounded work

- Identify assets, actors, entry points and trust boundaries: acquisition/import, managed versus external files, application layers, native process, loopback endpoint, saved/exported content and rendering.
- Describe plausible threats, mitigations, residual risks and supported guarantees. Cover malformed artifacts, endpoint access/exhaustion, unintended connectivity, process orphans, sensitive diagnostics and generated-output authority.
- Define normal-user execution, session authentication, explicit IPv4 loopback, verified runtime identity, structured arguments, controlled working directory/environment, ownership/shutdown, cancellation and failure-containment requirements.
- Define permitted application requests and offline-mode semantics; distinguish them from OS-enforced network isolation and the Phase 8 independently disconnected test.
- Identify candidate process/resource controls and questions for validation. Investigate Job Objects at the design level only if justified; do not select a mechanism without evidence.
- Allocate concrete future acceptance observations and negative tests to 2B capability/security feasibility, 2C lifecycle/containment and 2D endpoint/connectivity validation. Identify which claims remain blocked pending those results.

## Deliverables and exit criteria

Update the existing authoritative SECURITY.md with the assessed threat model and requirements-to-verification mapping; extend ADRs only if an actual new decision is necessary. Maintain unresolved technical choices in the existing requirements register, not a duplicate report.

Exit when assets/trust boundaries, prioritised threats, mitigations, residual risks and meaningful guarantees are reviewable; each security requirement has an observable future check and phase allocation; endpoint authentication and lifecycle/resource-limit feasibility questions are ready for 2B/2C; and no unsupported sandbox/offline guarantees remain. Focused document link/consistency checks suffice. Approval of a specification is not evidence of completed verification.

## Explicit exclusions

No application projects or code, dependency installation, downloads, model/runtime launches, capability probes, inference/benchmarks, regression-suite reruns, process-containment implementation, endpoint implementation, network disconnection, firewall changes, installer selection, commit, push or publication. Phase 2B begins only after separate authorisation; if runtime capabilities later cannot meet protected endpoint requirements, report a blocker rather than weakening those requirements.
