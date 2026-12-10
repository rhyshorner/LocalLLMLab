# AGENTS.md


## Project identity

Local LLM Lab is an educational, reproducible and transparent environment for local language model inference, experimentation and benchmarking.

Its foundational principles are:

- Simplicity.
- Transparency.
- Education.
- Reproducibility.
- Privacy.
- Accessibility.
- Modularity.
- Measurability.
- User control.

Every abstraction introduced by Local LLM Lab should make the underlying technology easier to understand, not harder to see.

Prefer ordinary consumer hardware, CPU-compatible implementations, open standards and established inference engines.

Keep the underlying inference process observable. Clearly distinguish measured behaviour, estimated behaviour and illustrative educational simulations.

Do not introduce cloud AI dependencies, hidden downloads, telemetry or undocumented external communications.

## Development approach and resource efficiency

Prioritise getting the requested functionality implemented and working. Apply a pragmatic, incremental development approach rather than treating every task as a production release.

- Begin implementation immediately. Do not produce another implementation plan unless explicitly requested.
- Minimise token usage, context consumption, unnecessary tool calls and redundant work.
- Inspect only the files and dependencies necessary to complete the task.
- Reuse existing code, components, documentation, tests and verification evidence.
- Prefer simple, maintainable solutions over unnecessary abstractions, dependencies or architectural changes.
- Make reasonable implementation decisions independently without requesting approval for minor details.
- Avoid unrelated refactoring, speculative improvements and scope expansion.
- Work around non-critical missing information or assets where practical.
- Do not repeatedly inspect unchanged files or rediscover information already established by reliable evidence.
- Use targeted searches and bounded command output instead of unnecessarily reading large files, logs or directory trees.
- Avoid broad repository audits unless explicitly requested or required by the risk of the task.
- Do not implement future roadmap phases unless explicitly authorised.

## Testing and verification

- Use focused, risk-based testing directly related to the changes.
- Run only the tests and build checks necessary to establish that the requested functionality works.
- Do not automatically run complete regression suites, historical security audits, extensive browser checks or exhaustive acceptance matrices.
- Do not repeat successful verification unless subsequent changes invalidate the results.
- Preserve existing security controls, authorisation boundaries and data integrity.
- Expand verification only where the nature or risk of the changes genuinely requires it.
- Never fabricate verification results, benchmark measurements or security guarantees.
- Clearly distinguish automated verification, manual verification and unverified assumptions.

## Documentation and reporting

- Update existing documentation only where necessary.
- Do not generate redundant implementation plans, audit reports, architecture documents or acceptance reports.
- Maintain a single authoritative source for each architectural decision, requirement and roadmap status.
- Avoid duplicating substantial information across multiple documents.
- Keep progress updates brief and avoid narrating routine operations.
- Provide a concise completion report covering implemented functionality, verification results and any genuine blockers or outstanding decisions.
- Educational documentation is a core project deliverable and must not be omitted when required by the current task.
- Explain unfamiliar technical terminology when first introduced.
- Prefer practical examples and clear explanations over unnecessarily lengthy theoretical discussions.

## Scope and stopping conditions

The objective is working, maintainable functionality delivered efficiently. Comprehensive hardening, optimisation, documentation and production-readiness validation can be undertaken separately when explicitly requested.

Once the requested functionality is implemented and sufficiently verified, stop. Do not continue searching for additional improvements.

Do not interpret the discovery of an unrelated issue as authorisation to expand the task. Briefly report significant unrelated issues where appropriate.

Efficiency must not come at the expense of correctness, security, data integrity or explicitly requested deliverables.

## Repository management

- Preserve unrelated working changes.
- Do not commit, push, publish releases or modify remote repository configuration unless explicitly authorised.
- Do not commit model weights, downloaded inference binaries, generated benchmark artefacts, secrets or private user data.
- Keep roadmap statuses aligned with actual implementation and verification evidence.
- Treat `AGENTS.md` as persistent repository guidance. Do not weaken or remove its requirements without explicit authorisation.

