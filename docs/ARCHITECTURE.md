# Architecture

Approved architecture with implemented process, endpoint-security and connectivity foundations. [ADR-012](adr/ADR-012.md) records the hybrid inference and layered modular monolith decision. [Phase 1](phases/PHASE_1.md) owns CLI/provisioning evidence; [Phase 2B](phases/PHASE_2B.md) owns runtime capabilities, [Phase 2C](phases/PHASE_2C.md) lifecycle and [Phase 2D](phases/PHASE_2D.md) protected startup/connectivity integration. These are not a complete inference adapter or desktop application.

## Application boundaries

Target C#/.NET 10 and Avalonia with four initial production projects:

| Project | Responsibility | Allowed project dependencies |
|---|---|---|
| LocalLLMLab.Core | Domain models, calculations, validation and evidence classifications | No other application project |
| LocalLLMLab.Application | Use cases, contracts, workflows and orchestration | Core |
| LocalLLMLab.Infrastructure | Native processes, llama.cpp integration, hardware detection, downloads, filesystem and persistence implementations | Application and Core |
| LocalLLMLab.Desktop | Avalonia views, view models, navigation and composition root (where implementations are connected) | Application/Core; Infrastructure for composition |

The solution `LocalLLMLab.slnx` includes Core, Application and Infrastructure, plus package-free verification executables. Core owns validated inference values; Application references Core and owns typed inference/session operations. Infrastructure implements the accepted process/endpoint boundaries and managed streaming/non-streaming inference. Desktop remains deferred until it provides functionality. Application has no Windows interop; Infrastructure implements IProcessLauncher/IOwnedProcess with verified executable selection, explicit child inputs, atomic job assignment and deterministic lifetime. [Phase 3A](phases/PHASE_3A.md) records the contracts; [Phase 3B](phases/PHASE_3B.md) and [Phase 3C](phases/PHASE_3C.md) record adapter and streaming verification.

Phase 2D extends these same projects: Application defines protected local-session contracts and explicit external approval/offline policy; Infrastructure implements credential ACLs, exact Windows TCP ownership, fixed-origin local HTTP and bounded approved external transfers. It composes the existing process launcher. Local and external transports share no session credential/client, while future .NET provisioning/update/desktop use cases must explicitly integrate policy. Legacy PowerShell provisioning remains separately owner-invoked. No inference/streaming orchestration or additional production project is introduced.

Use MVVM (Model-View-ViewModel, separating views from presentation state), conventional .NET dependency injection and logging. Application defines contracts that Infrastructure implements; application logic must not depend on those implementations. The UI uses typed application operations rather than native arguments or raw HTTP endpoints.

Use logical Inference, Models, Hardware, Education, Laboratories, Experiments, Conversations and Diagnostics modules within these projects. Do not add projects per feature, microservices, distributed schedulers, speculative plugin SDKs or provider frameworks.

```mermaid
flowchart LR
    Desktop[Avalonia desktop] --> Application[Typed application use cases]
    Application --> Contracts[Application contracts]
    Infrastructure[Infrastructure implementations] -. implements .-> Contracts
    Infrastructure -->|Managed authenticated IPv4 loopback| Server[llama-server]
    Server --> Artifacts[Verified shared runtime and GGUF artifacts]
    CLI[Standalone llama-cli] --> Artifacts
```

## Inference integration

Use managed llama-server as the primary interactive chat and laboratory backend. Retain llama-cli for standalone inference, diagnostics, command-line education and appropriate independent verification. Both reuse verified runtime/model artifacts. Defer native bindings and custom llama.cpp forks unless demonstrated requirements justify them.

Initial policy: one loaded model, one active generation, sequential model comparisons, explicit model lifecycle, streaming, cancellation, bounded execution/resource consumption, structured diagnostics and no silent backend fallback. Infrastructure owns its child processes and releases resources on success, failure and cancellation. [SECURITY.md](../SECURITY.md) owns protected endpoint and lifecycle requirements.

Core inference constructors validate explicit local artifact paths/digests, context capacity, CPU thread settings, roles, sampling and a mandatory positive output-token limit. A generation request has one output-limit field and copies its messages. `ValidateFor` rejects an output reservation larger than effective context; it cannot count prompt/template tokens. Requested load configuration, adapter-validated effective settings and nullable runtime-observed context are separate. Missing capability reports stay unverified. Private text and artifact paths are available only through deliberate property access; ordinary object formatting and structured failures contain no such content. Serialising or logging those properties still requires explicit privacy controls.

Application's `IInferenceRuntime`/`IInferenceSession` define ready-session loading, generation and deterministic stop/disposal. Expected cancellation, deadlines and runtime errors use structured outcomes with a separate cleanup classification. Infrastructure's `LlamaServerRuntime` composes `IProtectedLocalProcessLauncher` internally. An internal bridge observes exact owned-process exit and reuses `ProcessShutdownOptions`/`ProcessShutdownResult` without exposing transport or process controls to inference callers. A shared in-process model gate and locked session transitions reject concurrent loads/generation. Ambiguous failures/cancellation terminate and invalidate the owned session before the model gate is released; uncertain cleanup keeps the gate closed. Optional capabilities reserve space for later features; internally probed template/tokenisation and successfully exercised streaming availability are reported.

[Phase 3D](phases/PHASE_3D.md) exposes typed tokenisation/detokenisation, the selected template, effective prompt and exact context admission. Read-only inspection uses the same owned-session slot and deadline/cleanup policy; its `Inspecting` state rejects concurrent generation and inspection. Effective prompt inspection and both generation paths share template rendering and token encoding with the same special-token settings. Context accounting reports the runtime token-array length, requested output reservation and signed remaining capacity, with an explicit admission result. No caller-supplied template execution or raw HTTP route is exposed.

`GenerateInspectedAsync` uses the existing non-streaming generation path with optional bounded native candidate collection and timing extraction. Ordinary generation adds no probability request or observation parsing. Observations carry explicit availability, absence reason and runtime/application provenance; context arithmetic is marked derived. Native pre-sampling candidate IDs, pieces, bytes and log probabilities are limited lists, never a complete vocabulary distribution or hidden reasoning. Native timing counters retain milliseconds/tokens-per-second units; monotonic application elapsed time remains separate. Missing/malformed optional observations do not invalidate an otherwise validated terminal generation result. Capability reports preserve prior observations across later streaming calls.

`GenerateStreamingAsync` delivers `IAsyncEnumerable<GenerationStreamEvent>`: private partial `Text` events and one structured `Terminal` outcome. A chunk is not a token; only terminal success establishes a completed result. Streaming/non-streaming share admission, completion settings, terminal validation and lifecycle helpers. A single-item channel provides backpressure; the producer deadline remains active while waiting for consumer capacity. The scheduler stays busy through pending terminal delivery. Consumers must use `await foreach` or explicitly await enumerator disposal; early disposal cancels and awaits cleanup, including when native completion races abandonment. Stream cancellation and ambiguous failures use the same terminate/invalidate policy as non-streaming generation. Streaming capability becomes available after a validated successful stream.

The existing protected HTTP client also consumes native SSE (server-sent events, text events separated by blank lines) internally. Shared request validation, authentication, owned listener/socket checks and response opening apply to both paths. Strict UTF-8 decoding handles fragmented reads; event size is capped at 64 KiB and cumulative response bytes at the existing 4 MiB adapter limit. One 4 KiB input block and bounded line/event buffers avoid whole-response transport buffering. Only data fields and comments are accepted. Success requires the native terminal JSON, matching settings/counts, no truncation and normal HTTP-body completion; EOF or `[DONE]` alone is insufficient. Cancellation closes the response even when its iterator is suspended, so session shutdown can drain without waiting for the consumer to resume. No new HTTP client, route authority or external network capability is introduced.

The adapter targets the assessed b12858 protocol, verifies/read-pins runtime executable and GGUF bytes, and launches with an allowlist of CPU-only, local/offline arguments and a dedicated working/cache environment. Authenticated runtime metadata must agree on model path, context and one slot; CPU threads are validated launch settings because the assessed metadata does not report them. Generation renders the runtime template, tokenises with special tokens enabled, reserves output space and submits exactly that token array to native completion with one positive `n_predict`. Runtime prompt counts, output bounds, sampling echoes and non-truncation are checked before returning private text with observed prompt/output counts. No raw HTTP/native arguments cross the inference API. Request deadlines cover template, tokenisation and completion; cleanup drain is separately capped at five seconds. This is local application policy, not OS network isolation or a host resource budget.

Phase 2B must validate the actual pinned executable's tokenisation, detokenisation, chat templates, generation settings, candidate probabilities, timings, authentication and endpoint behaviour before application code relies on them. Record supported, unsupported and unverified capabilities explicitly. Upstream docs are research leads, not packaged-runtime evidence. Simulations may teach unavailable concepts but cannot replace unavailable measured observations. Do not claim private reasoning or unsupported internal activations.

## Content, artifacts and persistence

Bundle Markdown educational content and structured JSON metadata locally. Use stable concept identifiers, educational depths, related concepts, laboratory references and content versions. Reuse the same material in onboarding, contextual explanations, laboratories and Learn. [LEARNING_PATH.md](LEARNING_PATH.md) owns curriculum and laboratory specifications.

Use JSON for settings, manifests and catalogue metadata; Markdown/JSON for education; JSON/CSV for experiment exports; ordinary files for GGUF weights, runtime binaries and diagnostics. Introduce SQLite only when implemented persistent records justify it; never store model binaries in the database. Exact schemas remain open. [EXPERIMENTS.md](EXPERIMENTS.md) owns reproducibility and historical record rules.

Extend the existing [artifact manifest](../config/artifacts.json), portable provisioning and verified artifact reuse. Keep application-managed artifacts distinct from externally referenced local files. Exact import ownership semantics remain open; ordinary cleanup/uninstall must never delete externally referenced models. [Requirements](REQUIREMENTS.md) own catalogue, storage, onboarding and distribution requirements.

## Historical direction and supersession

The pre-realignment architecture proposed an ASP.NET Core gateway, Beginner/Guided/Advanced configuration modes and Phase 6 local retrieval. The owner-approved realignment supersedes those proposals: use the typed in-process application boundary with managed llama-server, interchangeable journeys and Phase 6 educational laboratories. Full retrieval-augmented generation (RAG) implementation is deferred. No separate ASP.NET gateway is required. Ollama/ONNX comparisons remain historical research, not v1.0 backend commitments.

Historical phase records and prior ADR text remain available, with explicit supersession notes. .NET 10, llama.cpp/GGUF, Windows-first delivery, incremental implementation and existing artifact protections remain approved.

## Research provenance

Sources reviewed during Phase 0 on 2026-12-10: [llama.cpp](https://github.com/ggml-org/llama.cpp), [build/backends](https://github.com/ggml-org/llama.cpp/blob/master/docs/build.md), [server documentation](https://github.com/ggml-org/llama.cpp/blob/master/tools/server/README.md), [GGUF specification](https://github.com/ggml-org/ggml/blob/master/docs/gguf.md), [Ollama FAQ](https://docs.ollama.com/faq), [ONNX execution providers](https://onnxruntime.ai/docs/execution-providers/), [Generate API](https://onnxruntime.ai/docs/genai/) and [Microsoft support policy](https://dotnet.microsoft.com/en-us/platform/support/policy/dotnet-core). These are retained historical research references, not newly reviewed claims. Upstream branches can change; validate the pinned artifacts before relying on capabilities.
