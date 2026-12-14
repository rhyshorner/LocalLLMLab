# Learning path and laboratory specifications

This is the approved curriculum and v1.0 laboratory target, not a claim of completed lessons or desktop features. Current executable learning starts with the [first-inference tutorial](tutorials/FIRST_INFERENCE.md); use the [glossary](GLOSSARY.md) as terms appear. No lessons are prerequisites for chat.

## Eight interconnected knowledge domains

| Domain | Learning scope | Practical connections |
|---|---|---|
| AI Fundamentals | AI, machine learning, neural networks, training versus inference, limitations and bias | Explain learned weights versus an inference engine; recognise unreliable output |
| Models and Architecture | Transformers, attention (relating tokens), embeddings (numerical representations), parameters and model families | Inspect architecture metadata; connect contextual relationships to generation |
| Hardware and Resources | CPU, GPU, RAM, storage, precision and backend compatibility | Explain a resource estimate and compare it with a recorded observation |
| Model Files and Quantisation | GGUF, tensor representations, numerical precision, quantisation, provenance and licensing | Inspect metadata and distinguish family, variant, representation and artifact |
| Inference and Generation | Tokens, prompt processing, chat templates, context, sampling and stopping | Observe supported runtime stages and vary generation settings |
| Prompting and Conversations | Instructions, examples, conversation history, roles and limitations | Compare prompts and trace the effective multi-turn template |
| Performance and Evaluation | Latency, throughput, memory, quality rubrics, controls and reproducibility | Change one variable and interpret measured results and uncertainty |
| AI Application Engineering | Typed integration, streaming, cancellation, persistence, security, embeddings and retrieval-augmented generation (RAG) | Trace application-to-engine boundaries; explain retrieval versus training |

Cover the wider lifecycle, including training, transformers, attention, embeddings, inference, RAG and software integration. Educational coverage does not require production-scale training, fine-tuning or implementation of every technique. Concepts link across domains and laboratories.

## Independent educational depths

Users may freely switch among Beginner (plain explanations and intuitive examples), Technical (engineering concepts, implementation and terminology) and Mathematical (formulas, assumptions and underlying relationships). Depth is independent of Quick Start, Guided Learning and Advanced Exploration journeys. For example, sampling can show an intuitive weighted choice, explain temperature/filter order, or explore a temperature-scaled softmax formula with its assumptions.

Selected learning activities must work without downloading or loading a model: for example, reading lessons, working through labelled memory arithmetic or exploring a synthetic sampling distribution. These examples are illustrative content designs, not new runtime capability claims.

## Evidence classification

[ADR-002](adr/ADR-002.md) establishes the mandatory classifications:

| Label | Meaning | Presentation requirement |
|---|---|---|
| Measured | Actual inference-engine or hardware observation | Identify artifact/runtime/configuration and collection method |
| Estimated | Calculation using documented assumptions and available metadata | Show inputs, assumptions and uncertainty |
| Simulated | Educational representation illustrating a concept | Mark synthetic inputs and explain limits |

Label each result according to its provenance, including mixed laboratory views and exports. Never present simulated internal model activity as measured activity. Unsupported observations must be explicitly unavailable; a simulation is not a substitute for missing measured evidence.

## Eight laboratories for v1.0

| Laboratory | Objective and configuration | Observation, interpretation and limits |
|---|---|---|
| Tokenisation Explorer | Enter text and use supported encoding/decoding capabilities | Actual token IDs, boundaries, counts and round-trip decoding where validated; explain model-specific encodings |
| Sampling Playground | Compare next-token prediction, temperature, top-k, top-p and seeds | Comparative generation; actual candidate probabilities only where supported and validated; labelled synthetic distributions may teach the mathematics |
| Context Explorer | Vary prompt length, history, context capacity and generation limits | Explain available token budget and context-related resource use; label estimates separately from engine observations |
| Model Inspector | Select a GGUF artifact and inspect metadata | Architecture, parameters, quantisation, identity and provenance; disclose absent metadata and unknown provenance |
| Hardware and Memory Explorer | Inspect CPU/memory/GPU/storage/runtime capabilities and numerical precision | Explain resource estimates and configuration trade-offs; detection does not confirm backend compatibility |
| Inference Inspector | Inspect prompt processing, effective chat template, generation stages and settings | Only supported runtime observations; no claims about private reasoning or unsupported internal activations |
| Performance Laboratory | Control CPU threads, context and other supported settings | Prompt processing and generation throughput and resource consumption; disclose timing boundaries, collection method and environmental effects |
| Model Comparison Laboratory | Select models, prompts, rubric and inference settings | Sequential response, instruction-following, performance and limitation comparisons; do not require simultaneous model loading |

Every laboratory follows Objective, Optional explanation, Configuration, Execution, Observation, Interpretation and Export. A laboratory teaches concepts; an experiment investigates a question through recorded evidence. Live inference, analytical calculations and simulations may coexist with explicit provenance. Export relevant configuration, observations and provenance using [experiment conventions](EXPERIMENTS.md).

Deliver each laboratory as a bounded vertical slice in Phase 6. Introduce shared orchestration and experiment persistence incrementally as working features require them, without a speculative plugin framework. Curriculum completion includes all eight domains at all three depths; a domain table alone is not completed educational content.

## Tutorial structure

1. What you will learn: outcomes and prerequisites.
2. Why it matters: the practical decision the concept informs.
3. How it works: plain definitions and visible mechanisms.
4. Practical instructions: exact versions, commands, paths and explicit acquisition.
5. Expected results: label examples; never invent execution captures.
6. Verification: learner checks, troubleshooting and recovery.
7. Optional experimentation: bounded changes, trade-offs and recording guidance.

Introduce unfamiliar terminology when first used. Equivalent CLI commands may be exposed for education only after verification against the relevant runtime. Use non-sensitive example prompts. Bundle reusable content locally with versioned concept metadata as defined in [architecture](ARCHITECTURE.md#content-artifacts-and-persistence).
