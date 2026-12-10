# Local LLM Lab

Learn to run, configure and evaluate small language models locally on ordinary consumer hardware.

The motivation is understanding: see which model runs, which settings affect it, where data goes and what measurements show. The principles are simplicity, transparency, education, reproducibility, privacy, accessibility, modularity, measurability and user control.

For beginners exploring AI, .NET developers integrating inference and experimenters comparing configurations. Start with the [learning path](docs/LEARNING_PATH.md).

## Status

Phase 0 is approved. Phase 1A provides preparation scripts, a pinned artifact manifest and a [first-inference tutorial](docs/tutorials/FIRST_INFERENCE.md). No runtime or model has been downloaded or executed, and no inference or benchmark result exists. Windows 11 x64 with CPU-only inference remains an untested baseline. Phase 1 is in progress; execution and validation are deferred to Phase 1B on the home machine. See [Phase 1 evidence and procedure](docs/phases/PHASE_1.md) and historical [Phase 0 evidence](docs/phases/PHASE_0.md).

## Proposed architecture

```mermaid
flowchart LR
    CLI[Engine CLI: Phase 1] --> Engine[llama.cpp process]
    UI[Avalonia: Phase 5] --> Gateway[ASP.NET Core: Phase 3]
    Gateway -->|Loopback HTTP| Engine
    Engine --> Weights[User-provisioned GGUF]
    Gateway -. Phase 6 .-> Retrieval[Local retrieval]
```

The engine, model and application components above remain unvalidated or proposed. Preparation scripts are available; provisioning explicitly acquires resources and execution is intended to work offline. Local execution alone does not establish privacy or network isolation.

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
