# Local LLM Lab

A local-first educational workbench for understanding large language models, exploring their behaviour and integrating them into software. Education and practical experimentation come first; a private local assistant is a secondary purpose. Beginners can prepare a model and chat without taking lessons, while experienced users can explore technical and mathematical explanations.

The product targets ordinary consumer hardware with mandatory CPU-only inference, transparent settings, reproducible experiments and user-owned local data. No mandatory account, cloud AI dependency or telemetry. These are approved product requirements; completed capabilities and evidence are described below.

## Status

Phases 0 and 1 are complete under approved criteria. The owner validated portable CPU-only inference from `D:\LocalLLMLab` on one Windows 10 Pro x64 machine with matching published runtime/model digests. Four runs provide preliminary performance/memory observations and response-quality limitations. The owner passed 243 storage and 49 safety assertions in Windows PowerShell 5.1: **292 successful assertions**, with synthetic native probes in the safety suite.

The owner-approved education-first realignment is committed at `241a268`, and Phases 2A/2B and 2C.1 are owner-accepted. **Phase 2C is implemented and verified, ready for owner review:** the [.NET 10 lifecycle foundation](docs/phases/PHASE_2C.md#phase-2c2-production-lifecycle-foundation) provides verified executable launch, Windows Job Object ownership and bounded whole-job cleanup. Focused synthetic checks and a contained pinned-server smoke passed. [The roadmap](ROADMAP.md) owns status; Phase 2D and the full inference adapter remain unstarted. No desktop, persistence or educational workbench application is implemented.

Independent disconnected offline operation remains **unverified and mandatory at Phase 8 acceptance**. Local GGUF execution with `--offline` is supporting evidence for a working assumption, not proof of network isolation. See [Phase 1 evidence](docs/phases/PHASE_1.md), the [current CLI tutorial](docs/tutorials/FIRST_INFERENCE.md) and [historical Phase 0 evidence](docs/phases/PHASE_0.md).

## Approved product direction

One Avalonia/.NET 10 workbench offers interchangeable Quick Start, Guided Learning and Advanced Exploration journeys. Optional Beginner, Technical and Mathematical educational depths cover eight knowledge domains and eight laboratories. Users can move freely between journeys and depths. Every result must distinguish Measured, Estimated and Simulated evidence.

Managed llama-server is the planned primary backend for interactive chat and laboratories; llama-cli remains for standalone inference, diagnostics, command-line education and independent checks. A typed application boundary separates the UI from HTTP and process arguments. Pinned server capabilities and authentication still require validation. [Architecture](docs/ARCHITECTURE.md) defines the four-project layered modular monolith; [decisions](docs/adr/README.md) identify superseded guidance.

Windows x64 is the initial release platform, with Windows 11 the primary support target. Windows 10 compatibility, exact hardware requirements and optional GPU scope await validation. Planned formats are a self-contained installer, portable ZIP, complete offline starter bundle and source distribution. Current portable artifact scripts do not constitute those application packages.

## Roadmap

0. Engineering Foundation — complete.
1. Local Inference Foundation — complete.
2. Security and Execution Isolation.
3. Inference Integration.
4. Model and Hardware Intelligence.
5. Desktop Workbench and Onboarding.
6. Educational Laboratories.
7. Product Integration and Packaging.
8. Release Acceptance and Publication.

[ROADMAP.md](ROADMAP.md) alone owns phase status, scope and exit criteria. Later phases and publication require separate authorisation.

## Documentation

- [Vision](docs/VISION.md), [requirements and v1.0 acceptance](docs/REQUIREMENTS.md)
- [Architecture](docs/ARCHITECTURE.md), [decision records](docs/adr/README.md), [privacy and security](SECURITY.md)
- [Curriculum and laboratory specifications](docs/LEARNING_PATH.md), [glossary](docs/GLOSSARY.md)
- [Hardware](docs/HARDWARE.md), [model selection](docs/MODEL_SELECTION.md), [experiments](docs/EXPERIMENTS.md)
- [Pinned manifest](config/artifacts.json), [first-inference tutorial](docs/tutorials/FIRST_INFERENCE.md), [Phase 1 validation](docs/phases/PHASE_1.md)
- [Contributing](CONTRIBUTING.md), [agent guidance](AGENTS.md)

## Licensing

Project-authored material uses the [MIT licence](LICENSE), copyright Rhys Horner. Model weights, runtimes and dependencies retain their own licences and notices; MIT does not relicense them. Review exact component redistribution rights before publishing packages.
