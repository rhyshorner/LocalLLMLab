# Local LLM Lab

An accessible, transparent and reproducible environment for learning, configuring, running, benchmarking and experimenting with local language models on ordinary consumer hardware.

The motivation is understanding: see which model runs, which settings affect it, where data goes and what measurements show. The principles are simplicity, transparency, education, reproducibility, privacy, accessibility, modularity, measurability and user control.

For people with no previous AI or programming experience and technical users seeking advanced experimentation. The planned product guides users from first inference to advanced controls with explainable, overridable recommendations and inspectable configuration. Start with the [learning path](docs/LEARNING_PATH.md); [VISION.md](docs/VISION.md) defines the product direction.

## Status

Phase 0 is approved. Phase 1, including 1A and 1B, is complete under the revised acceptance criteria. The owner validated portable CPU-only inference from `D:\LocalLLMLab` on one Windows 10 Pro x64 machine, using the pinned runtime/model with matching published digests. Four runs provide preliminary performance and memory observations, alongside response-quality limitations. The owner also passed 243 storage assertions and 49 safety assertions in Windows PowerShell 5.1: 292 successful regression assertions, with synthetic native probes rather than models in the safety suite. Independent disconnected inference remains unverified and mandatory at Phase 8 final release acceptance. The next milestone is **Education-First Product Vision and Architectural Realignment**, before Phase 2 implementation; that work has not started. See [Phase 1 evidence and acceptance](docs/phases/PHASE_1.md), the [reproduction tutorial](docs/tutorials/FIRST_INFERENCE.md) and historical [Phase 0 evidence](docs/phases/PHASE_0.md).

## Proposed architecture

```mermaid
flowchart LR
    CLI[Engine CLI: Phase 1] --> Engine[llama.cpp process]
    UI[Avalonia: Phase 5] --> Gateway[ASP.NET Core: Phase 3]
    Gateway -->|Loopback HTTP| Engine
    Engine --> Weights[User-provisioned GGUF]
    Gateway -. Phase 6 .-> Retrieval[Local retrieval]
```

The engine/model combination has run locally on the recorded machine; later application components remain proposed. Provisioning explicitly acquires resources. Successful local GGUF execution with `--offline` supports offline inference as a reasonable working assumption, but independent network-disconnected execution remains unverified until Phase 8 final release acceptance. This deferral is not a passed test or proof of privacy/network isolation; Phase 2 still owns isolation controls and validation.

Future product work includes hardware compatibility estimates, an extensible model catalogue, guided onboarding and three configuration modes sharing the same settings; terminal inference remains independent of the GUI. These capabilities are requirements, not implemented features. [REQUIREMENTS.md](docs/REQUIREMENTS.md) owns their details and the planned source, installer, portable and complete offline distributions.

Windows x64 is the sole supported platform target through completion of stable Windows v1.0. Avalonia remains the planned desktop framework; other platforms are post-v1.0 work under [ADR-011](docs/adr/ADR-011.md). Design for portability, implement for Windows, validate before expanding. The one validated Windows 10 configuration does not establish a formal operating-system support policy.

## Roadmap

0. Foundation
1. Local Inference
2. Isolation
3. Integration
4. Benchmarking
5. User Interface
6. Local Knowledge
7. Deployment
8. Publication

[ROADMAP.md](ROADMAP.md) owns phase status, scope and acceptance. Education accompanies every phase.

## Documentation

- [Vision](docs/VISION.md) and [requirements](docs/REQUIREMENTS.md)
- [Architecture and research](docs/ARCHITECTURE.md) and [decisions](docs/adr/README.md)
- [Glossary](docs/GLOSSARY.md) and [learning path](docs/LEARNING_PATH.md)
- [Hardware](docs/HARDWARE.md), [model selection](docs/MODEL_SELECTION.md) and [experiments](docs/EXPERIMENTS.md)
- [Pinned artifact manifest](config/artifacts.json), [first-inference tutorial](docs/tutorials/FIRST_INFERENCE.md) and [Phase 1 validation](docs/phases/PHASE_1.md)
- [Contributing](CONTRIBUTING.md), [security](SECURITY.md) and [agent guidance](AGENTS.md)

## Licensing

Project-authored material uses the [MIT licence](LICENSE), copyright Rhys Horner. Model weights, runtimes and dependencies retain their own licences and notices; MIT does not relicense those artifacts. Review the exact acquired versions before use or redistribution.
