# Vision

Local LLM Lab is a local-first educational workbench for learning what large language models (LLMs) are, how they work and how software integrates them. Education and practical experimentation are its primary purpose; a functional, private local AI assistant is its secondary purpose.

Serve people with absolutely no prior LLM knowledge alongside developers seeking technical and mathematical exploration. Users must be able to install the application, prepare a model and chat without completing lessons. Education is optional, contextual and skippable.

The approved product principles are education-first, local-first, privacy-first, transparency backed by evidence, beginner accessibility, technical usefulness, reproducible experimentation, progressive disclosure of complexity and explicit user ownership of data and artifacts. Preserve simplicity, modularity, measurability and user control. Every abstraction should make the technology easier to understand.

One desktop workbench offers interchangeable Quick Start, Guided Learning and Advanced Exploration journeys. These are entry paths, not permanently separated application modes. Educational depth is independent of journey: users may freely choose Beginner, Technical or Mathematical explanations. [ADR-002](adr/ADR-002.md) records this decision; [the curriculum](LEARNING_PATH.md) specifies the eight knowledge domains and laboratories.

Prefer ordinary consumer hardware, CPU-compatible implementations, open standards and established engines. Windows x64 is the initial release platform; CPU-only inference is mandatory and dedicated GPU hardware is never required. [ADR-011](adr/ADR-011.md) owns platform direction. Product targets are distinct from compatibility measured on one machine.

[Requirements](REQUIREMENTS.md) own approved scope and v1.0 acceptance; [architecture](ARCHITECTURE.md) describes the approved integration direction; [the roadmap](../ROADMAP.md) owns implementation sequence and status. Approved designs are not implemented capabilities. Phases 0 and 1 retain their completed evidence; later work requires separate authorisation.

## Scope limits

Do not implement a custom inference engine or require cloud AI services. The complete deferred v1.0 scope is maintained in [requirements](REQUIREMENTS.md#deferred-scope). Explaining training, fine-tuning, retrieval and other advanced techniques does not require implementing them.

Models can produce inaccurate or biased text. Fluency and local execution do not establish truth, safety, network isolation or privacy. Evidence must distinguish measured observations, estimates and educational simulations.
