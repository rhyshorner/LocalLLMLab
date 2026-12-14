# Phase 0 evidence and handoff

Date: 2026-12-10. Phase status is owned by [ROADMAP.md](../../ROADMAP.md).

## Delivered scope

Documentation-first repository foundation, exact persistent agent guidance, MIT licence, ignore rules, requirements, researched architecture, ten accepted ADRs, educational glossary/curriculum, hardware targets, model selection gates, security boundaries and future experimental methodology. Primary-source research and review dates are recorded in architecture and model selection.

The existing unborn `main` branch and remote configuration were preserved. No application code, build system, CI workflow, model weights, runtime binary, isolation controls or benchmark results were introduced. No commit, push or publication was performed.

## Verification

Automated verification passed: 49 local Markdown references/anchors, exact AGENTS.md correspondence with the supplied instructions, all ten ADRs' required fields, copyright, and eight representative ignore cases. Whitespace checks passed across all 27 deliverable files. `git diff --check` passed; because all deliverables are untracked, the separate file-content whitespace check supplies meaningful coverage. Final Git status shows only the new foundation files on the existing unborn `main` branch.

Manual review confirmed the approved phase order, requirements/ADR/roadmap consistency, and explicit proposed/unverified wording for future capabilities. External primary sources were consulted, but no runtime, hardware, security or benchmark validation was performed. There is no build or application test to run in this documentation-only phase.

## Open implementation selections

The following records the Phase 0 handoff. Phase 1A's subsequent artifact selections and outstanding validation are recorded in [Phase 1 evidence](PHASE_1.md); phase status remains authoritative in the roadmap.

- Exact llama.cpp release/build and CPU instruction compatibility: select and test in Phase 1.
- Exact GGUF publisher, revision, quantisation, licence evidence and trusted digest: verify in Phase 1; model cards are candidate research only.
- Actual baseline hardware profile, memory use, throughput and output quality: unmeasured.
- .NET servicing version and optional UI/deployment dependency versions: choose in their implementation phases.
- Offline enforcement and platform compatibility: not verified; Phase 1 disconnected smoke testing does not replace Phase 2 controls.

These are expected implementation gates, not missing Phase 0 architecture decisions. No blocker prevents beginning the small Phase 1 experiment once authorised. Phase 1 has not started; its authoritative acceptance criteria are in the roadmap.

## Owner checkpoint

Phase 0 was reviewed and approved before Phase 1A. The foundation already exists in commit `2acdb60` (`Phase 0`); its recorded verification evidence is reused. The requested foundation checkpoint preserves that existing history rather than rewriting it. Phase 1A preparation is authorised; Phase 1B provisioning and inference are deferred to a separate machine and are not authorised in this session.

## Historical context after product realignment, 2026-12-15

The original evidence and handoff above are retained as historical records. Their phase allocations, open selections and offline-test timing describe that checkpoint, not the current roadmap. The accepted Phase 1 evidence subsequently closes its approved criteria; independent disconnected acceptance is mandatory in Phase 8. The owner-approved realignment supersedes the old gateway, configuration modes and Phase 6 retrieval direction. [Current roadmap](../../ROADMAP.md), [requirements](../REQUIREMENTS.md) and [ADR index](../adr/README.md) own the updated direction. No historical verification is withdrawn or new runtime evidence claimed.
