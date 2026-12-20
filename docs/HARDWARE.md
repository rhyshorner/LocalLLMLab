# Hardware experimentation targets

[Phase 4A](phases/PHASE_4A.md) implements explicit, read-only Windows inventory through `IHardwareInventory`/`WindowsHardwareInventory`. Snapshots distinguish OS-visible CPU topology and CPUID-advertised features from .NET/process availability; installed firmware RAM from OS-visible/available RAM and system commit; DXGI adapter memory from inference backend support; and selected-volume capacity from verified write access. Each value carries units where applicable, UTC collection time, source, scope, availability and configuration/dynamic classification. Missing data stays absent. The existing Phase 3E process environment is reused; inference does not automatically discover hardware. Inventory is not a model estimator or recommendation.

The tiers below are historical, illustrative experimentation ranges for quantised models, not product system requirements or validated compatibility. B means roughly one billion parameters. [Phase 1 evidence](phases/PHASE_1.md) records preliminary CPU-only measurements on one Windows 10 x64 machine; these do not validate the tier ranges or a general OS support policy. Windows x64 is the product target under [ADR-011](adr/ADR-011.md).

The approved product validation candidates are 8 GB RAM minimum and 16 GB recommended; neither is an established requirement. The historical 4 GB experiment tier below is not an approved product minimum. Windows 11 is the primary support target; Windows 10 and exact hardware requirements await dependency support and validation. CPU-only inference is mandatory; dedicated GPU hardware is not required. Detected GPU capability does not establish supported inference acceleration.

| Tier | System RAM | Indicative model range |
|---|---|---|
| Minimal | 4 GB | 0.5B–1B |
| Entry level | 8 GB | 1B–3B |
| Mainstream | 16 GB | 3B–7B |
| Enthusiast | 32 GB | 7B–14B |

One billion weights at four bits occupy approximately 0.5 GB in decimal units before metadata and other tensors. This is illustrative arithmetic, not a measured footprint. Quantisation layout and mixed tensor precision add overhead.

Memory also includes the context-dependent KV cache, runtime buffers, concurrent sequences, OS and other applications. Disk size is not peak RAM. GPU memory is separate, and paging can make a loadable model impractical. Architecture, context length and cache precision matter alongside parameter count.

Start with the smallest [candidate](MODEL_SELECTION.md), conservative context and no acceleration. Record CPU model/instruction support, cores/threads, installed/available RAM, OS build, storage and effective runtime settings. Do not extrapolate observations to untested machines. Optional GPU experiments require supported drivers, backend builds and sufficient device memory.

[Requirement F13](REQUIREMENTS.md#f13-hardware-compatibility-estimator) defines the future estimator's inputs and uncertainty requirements. No estimator or exact estimation algorithm is implemented; the arithmetic and tiers here are educational illustrations, not compatibility guarantees.
