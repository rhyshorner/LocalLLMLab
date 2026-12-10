# Vision

Local LLM Lab is an accessible, transparent and reproducible environment for learning, configuring, running, benchmarking and experimenting with local language models. It guides users from their first inference through advanced AI experimentation while maintaining full visibility and control over the underlying technology.

The project serves people with no previous AI or programming experience and experienced technical users seeking advanced experimentation capabilities. Guided entry points should help newcomers begin while allowing users to inspect configuration and progressively explore advanced controls.

The foundational principles are simplicity, transparency, education, reproducibility, privacy, accessibility, modularity, measurability and user control. Each abstraction should reveal underlying technology. Prefer ordinary consumer hardware, CPU-compatible workflows, open standards and established engines.

Scope progresses from small local inference through isolation, integration, benchmarking, a desktop workbench, local retrieval and reproducible deployment. [Requirements](REQUIREMENTS.md) define capabilities; the [roadmap](../ROADMAP.md) owns timing. Education grows throughout development. Recommendations must explain their reasoning and remain overridable within technical and security constraints; beginner abstractions must not restrict advanced experimentation. [ADR-002](adr/ADR-002.md) records progressive disclosure of complexity.

Windows x64 is the sole supported platform target through completion of a stable Windows v1.0 product. Design for portability, implement for Windows, validate before expanding. Other operating systems and architectures are post-v1.0 work; [ADR-011](adr/ADR-011.md) owns this platform decision. Product targets are distinct from measured compatibility on a specific machine.

## Non-goals

- Training foundational language models from scratch.
- Implementing a custom neural network inference engine.
- Competing with commercial AI assistants.
- Requiring specialised enterprise hardware.
- Depending on commercial AI APIs.
- Introducing unnecessary microservices.
- Obscuring inference through excessive abstraction.

Models can produce inaccurate or biased text. Fluency, local execution and offline operation do not establish truth, safety or privacy.
