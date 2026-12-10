# Proposed architecture and research

Primary sources reviewed 2026-12-10. Findings describe upstream capabilities, not local execution evidence. Exact builds and artifacts remain to be verified in Phase 1.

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

## Technology direction

| Component | Direction | Commitment |
|---|---|---|
| Custom components | C# / .NET 10 | Accepted in ADR-006; no SDK required now |
| Initial engine / format | llama.cpp / GGUF | Accepted direction; exact build/file pending |
| Alternative provider | Ollama | Later option, no initial dependency |
| Gateway | ASP.NET Core | Proposed Phase 3 |
| Desktop | Avalonia | Proposed Phase 5 |
| Results | JSON / CSV | Proposed Phase 4 |
| Storage | SQLite only if necessary | No database now |
| Containers | Docker | Proposed Phase 7 |
| Virtualisation | Linux VM / Proxmox | Proposed Phase 7 |
| Documentation | Markdown / Mermaid | Used now |
| CI | GitHub Actions | Future when justified; no workflow now |

[Microsoft's support policy](https://dotnet.microsoft.com/en-us/platform/support/policy/dotnet-core) lists .NET 10 as LTS; choose a supported servicing release in Phase 3. Windows 11 x64 CPU-only is a proposed baseline, not tested compatibility. Process separation improves observability but adds lifecycle/HTTP overhead and is not automatically a security boundary. See the [authoritative ADRs](adr/README.md).
