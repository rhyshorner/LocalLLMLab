# Proposed architecture and research

Primary sources below were reviewed 2026-12-10 and describe upstream capabilities. The pinned Phase 1 engine/model and machine-specific owner execution evidence are recorded separately in the [manifest](../config/artifacts.json) and [Phase 1 evidence](phases/PHASE_1.md). Local GGUF execution with `--offline` supports a reasonable offline working assumption; independent disconnected validation is unverified and mandatory at Phase 8 final Windows x64 release acceptance. Phase 2 retains isolation-control design, implementation and behaviour validation.

| Engine | Documented capability | Trade-off and role |
|---|---|---|
| llama.cpp | C/C++ inference, CPU and optional GPU backends, GGUF loading | Initial educational choice: visible configuration; manual build/artifact management |
| Ollama | Managed acquisition and local HTTP API | Later alternative; lifecycle automation needs offline scrutiny |
| ONNX Runtime | Hardware-specific execution providers; Generate API documented as preview | Secondary comparison; ONNX packaging/export adds work and is not a GGUF drop-in |

Sources: [llama.cpp](https://github.com/ggml-org/llama.cpp), [build/backends](https://github.com/ggml-org/llama.cpp/blob/master/docs/build.md), [Ollama FAQ](https://docs.ollama.com/faq), [ONNX execution providers](https://onnxruntime.ai/docs/execution-providers/), [Generate API](https://onnxruntime.ai/docs/genai/). Upstream branches change: pin versions when producing installation instructions.

The [GGUF specification](https://github.com/ggml-org/ggml/blob/master/docs/gguf.md) describes a tensor-and-metadata container. File format alone does not establish architecture or quantisation compatibility with a given build. See [model selection](MODEL_SELECTION.md).

## Boundaries

Phase 1 uses a user-provisioned engine CLI and local model file, with CPU execution explicitly selected and recorded. GPU backends such as CUDA or Vulkan require separate hardware, driver and build validation.

The proposed Phase 3 ASP.NET Core gateway communicates with a separate engine over loopback HTTP. The [llama.cpp server documentation](https://github.com/ggml-org/llama.cpp/blob/master/tools/server/README.md) describes local inference and OpenAI-compatible routes. That is a protocol convention, not a commercial API dependency. Streaming, errors and endpoint compatibility require testing against a pinned build; no gateway contract is created now.

Phase 5 adds an Avalonia client; Phase 6 adds local retrieval. Model, log and document paths must be user-controlled. Provisioning may use the internet explicitly; execution uses acquired artifacts. The [security document](../SECURITY.md) owns isolation and threat modelling. Ollama's FAQ documents automatic Windows/macOS updates, illustrating why local inference does not establish absent egress.

## Configuration and guided workflows

[Requirements F11–F15](REQUIREMENTS.md) own the onboarding flow, three configuration modes, estimator inputs, catalogue information and reproducible configuration requirements. These are future responsibilities, not implemented services. [ADR-002](adr/ADR-002.md) establishes progressive disclosure: every abstraction should make the underlying technology easier to understand, with explanations and inspectable settings rather than a separate beginner-only system.

Phase 3 establishes shared configuration, catalogue and provisioning services for terminal and future desktop workflows. Beginner, Guided and Advanced modes are presentations of the same underlying configuration. Import/export, reproducible profiles and equivalent terminal commands must preserve effective settings across mode transitions. The Avalonia GUI remains optional for inference. Supported advanced settings remain subject to the configuration safety boundaries established in Phase 2; a recommendation override does not override technical or security constraints.

Catalogue/provisioning services keep model metadata, artifact identity, licence evidence and acquisition separate from execution. Provisioning requires explicit approval of downloads and storage destinations. Locally supplied compatible models follow appropriate validation rather than bypassing controls. Phase 4 supplies resource estimates and measured compatibility evidence; Phase 5 explains their assumptions and uncertainty during onboarding and configuration. Estimates, observed behaviour and educational simulations must remain visibly distinct. No estimator algorithm, final catalogue schema, service contract or new abstraction is established by this documentation.

## Platform and distribution boundaries

[ADR-011](adr/ADR-011.md) owns the Windows-first decision: Windows x64 is the sole supported platform target until the complete Windows product reaches stable v1.0. Design for portability, implement for Windows, validate before expanding. Retain Avalonia and keep core application logic platform-independent where practical, without speculative abstractions, cross-platform build pipelines or unneeded compatibility layers. Windows ARM64, Linux x64/ARM64 and macOS Intel/Apple Silicon are post-v1.0 initiatives. Container and Linux VM/Proxmox deployment are deferred beyond initial Windows delivery.

[Requirement F10](REQUIREMENTS.md#f10-windows-distribution-and-lifecycle) owns source, installer, portable and complete offline distribution requirements. Phase 7 selects installer technology and validates Windows packaging/lifecycle behaviour, including retained user data. Phase 8 provides automated Windows releases and publication. Prefer self-contained application distribution; whether runtime/models can be bundled depends on exact redistribution terms. Neither an installer technology nor a code-signing arrangement is selected now. Current portable PowerShell artifact storage is not an implemented desktop portable ZIP or complete offline application bundle.

## Technology direction

| Component | Direction | Commitment |
|---|---|---|
| Custom components | C# / .NET 10 | Accepted in ADR-006; no SDK required now |
| Initial engine / format | llama.cpp / GGUF | Pinned Phase 1 artifacts; machine-specific evidence recorded separately |
| Alternative provider | Ollama | Later option, no initial dependency |
| Gateway | ASP.NET Core | Proposed Phase 3 |
| Desktop | Avalonia | Proposed Phase 5 |
| Results | JSON / CSV | Proposed Phase 4 |
| Storage | SQLite only if necessary | No database now |
| Distribution | Windows x64 source, installer, portable ZIP and offline bundle | Future Phase 7; installer technology deferred |
| Containers / virtualisation | Docker, Linux VM / Proxmox | Deferred beyond initial Windows v1.0 delivery |
| Documentation | Markdown / Mermaid | Used now |
| CI | GitHub Actions for automated Windows releases | Future Phase 8; no workflow now |

[Microsoft's support policy](https://dotnet.microsoft.com/en-us/platform/support/policy/dotnet-core) informed the .NET 10 LTS direction; choose a supported servicing release in Phase 3. The recorded Windows 10 execution is specific compatibility evidence, not a formal operating-system support policy; supported Windows versions and prerequisites must be determined and validated before distribution. Process separation improves observability but adds lifecycle/HTTP overhead and is not automatically a security boundary. See the [authoritative ADRs](adr/README.md).
