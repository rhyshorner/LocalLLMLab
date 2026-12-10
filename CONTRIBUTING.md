# Contributing

Read [AGENTS.md](AGENTS.md), the [roadmap](ROADMAP.md) and relevant [ADRs](docs/adr/README.md). Keep changes small and explain their educational benefit. Future phases require explicit authorisation; Phase 0 introduces no application projects or infrastructure.

Use plain English and the [tutorial structure](docs/LEARNING_PATH.md). Link to authoritative requirements and decisions instead of copying them. Cite primary sources with review dates and distinguish upstream documentation from local verification.

Describe the problem, change, focused verification and limitations in a pull request. Check Markdown links and run `git diff --check`. No build framework is needed for documentation. Preserve unrelated changes and keep phase status aligned with evidence.

Never commit weights, downloaded binaries, generated results, secrets, private prompts or documents. Review staged files even when ignore rules exist. Preserve third-party licences and [provenance](docs/MODEL_SELECTION.md). Follow [security reporting guidance](SECURITY.md) for sensitive findings.
