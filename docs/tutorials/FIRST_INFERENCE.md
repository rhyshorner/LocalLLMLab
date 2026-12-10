# First CPU inference on Windows

## 1. What you will learn

Inspect a Windows machine, explicitly provision a pinned engine and model, and submit one local prompt. This tutorial is **prepared, not validated against downloaded artifacts**. All provisioning/execution commands below are for later authorised Phase 1B use on the home machine. There is no captured inference output or performance result yet.

Prerequisites: Windows 11 x64, 64-bit Windows PowerShell 5.1 or PowerShell 7, Git checkout, internet during provisioning and enough free disk/RAM. Administrator access is not required. CPU instruction support, native DLL prerequisites, archive layout and actual model compatibility remain unverified.

## 2. Why it matters

An engine and model are separate artifacts with separate licences. Explicit provisioning makes their origins visible and lets later execution use local files. Read the [hardware targets](../HARDWARE.md); model disk size alone does not establish sufficient memory.

## 3. How it works

llama.cpp loads pretrained weights and performs inference: it generates tokens without training a new model. GGUF contains tensors and metadata, including information used for tokenisation and the chat template. Our selected Q4_K_M artifact uses approximately four-bit quantisation with mixed precision; it is not exactly four bits for every stored number. See [parameters and weights, training/inference, tokenisation, quantisation and GGUF](../GLOSSARY.md).

The [manifest](../../config/artifacts.json) is authoritative for downloads, filenames, sizes, revisions, checksums, licences and repository-relative destinations. It selects official llama.cpp `b12858` Windows CPU x64 (a pre-release, not a tested stable baseline) and Qwen's Qwen2.5-0.5B-Instruct Q4_K_M GGUF at an immutable repository revision. The smaller model minimises the first experiment; quality is not guaranteed.

Research reviewed 2026-12-10: [official runtime release](https://github.com/ggml-org/llama.cpp/releases/tag/b12858), [release asset metadata](https://api.github.com/repos/ggml-org/llama.cpp/releases/assets/811810623), [official model metadata](https://huggingface.co/api/models/Qwen/Qwen2.5-0.5B-Instruct-GGUF?blobs=true), and [pinned CLI argument source](https://github.com/ggml-org/llama.cpp/blob/b12858/common/arg.cpp). Source inspection supports the flags and single-turn behaviour; it does not substitute for running the archive. The Windows build workflow includes multiple CPU variants, but feature dispatch must still be tested on the actual CPU.

## 4. Practical instructions — deferred to Phase 1B

Open PowerShell in the checkout root. If necessary, first use `Set-Location 'C:\path\to\LocalLLMLab'`, substituting the actual checkout path. Scripts resolve artifact paths from their own location; they also work when invoked by absolute path from another directory.

```powershell
Get-Content .\config\artifacts.json
.\scripts\Get-HardwareInfo.ps1
.\scripts\Install-Runtime.ps1
.\scripts\Install-Model.ps1
.\scripts\Start-Inference.ps1 -Prompt 'What is the capital of France? Answer in one sentence.'
```

Inspect the manifest and scripts before running them. Follow your organisation's script policy; these commands do not change execution policy. Do not bypass a managed restriction. Hardware output contains machine specifications: review it before sharing.

Both installers disclose the source URL and local destination. Downloads go to unique temporary files, are size/hash checked and only then become final files. Existing artifacts are checked and reused, avoiding repeat downloads. Failed temporary downloads are removed; rejected existing files are left for inspection. Runtime extraction is staged and checks for the expected executable without running it. Keep the entire extracted directory, including DLLs and notices. On repeat installation the archive is rechecked; a matching extraction marker allows reuse but does not independently verify every extracted file.

The manifest records a GitHub-published SHA-256 for the runtime archive and Qwen's published Git LFS SHA-256 for the model. Scripts compare the calculated hashes to those recorded digests. A matching digest establishes agreement with the manifest, not independent publisher authentication or safety. No acquired bytes have been checked yet. Review [runtime MIT terms](https://github.com/ggml-org/llama.cpp/blob/b12858/LICENSE), [model Apache-2.0 terms](https://huggingface.co/Qwen/Qwen2.5-0.5B-Instruct-GGUF/blob/9217f5db79a29953eb74d5343926648285ec7e67/LICENSE) and bundled third-party notices; project MIT terms do not replace them.

Optional explicit controls:

```powershell
.\scripts\Start-Inference.ps1 -Prompt 'Explain tokenisation in two sentences.' -ContextTokens 2048 -OutputTokens 96 -Threads 2
```

Defaults: 2048-token context, 128 output tokens, four CPU threads, zero GPU layers, temperature 0.2 and seed 42. Other sampling settings use the pinned engine defaults; record effective settings when validating. The prompt and chat template also consume context, so a long prompt can exhaust the budget. `--conversation --single-turn` requests one template-formatted reply and exit. `--offline` requests engine offline behaviour; no remote model identifier is supplied. This is not an OS-enforced network boundary.

## 5. Expected behaviour — not yet observed

Installers should report local SHA-256 identifiers and whether they match published values. Inference should display model/configuration, native engine diagnostics and a generated answer, then exit. A sensible factual answer is expected but not guaranteed. No terminal output here represents a measured run.

Engine diagnostics may include loading time, prompt processing rate and generation rate. Preserve actual labels, units and effective backend/thread settings. Loading time, time to first token and total request time are different; tokens/second for prompt processing is not generation throughput. Missing metrics should be marked unavailable. See [measurement definitions](../EXPERIMENTS.md). Phase 1 needs baseline observations, not a benchmark harness. Sampling and fixed seeds do not guarantee identical answers across builds.

## 6. Verification and troubleshooting

Follow the [Phase 1B validation procedure](../phases/PHASE_1.md). Retain actual artifact hashes, hardware snapshot, invocations, output, exit status and limitations in an ignored local results folder. Verify CPU backend selection in actual diagnostics, not just the zero-GPU-layer request.

| Symptom | Action |
|---|---|
| Missing runtime/model | Run the corresponding explicit installer only on the authorised machine; inference never downloads |
| Download/TLS/proxy failure | Review the printed source and network policy; retry after resolving access; do not disable certificate verification |
| Hash/size mismatch | Stop. Inspect/remove only the rejected artifact after review; compare metadata to the pinned publisher source before retrying |
| Extraction layout differs | Inspect the verified archive and update the documented executable path deliberately; do not guess and execute another binary |
| Incomplete runtime directory | Move the named directory aside after inspection and rerun extraction from the cached verified archive |
| Missing DLL or illegal instruction | Keep bundled DLLs together, check x64 architecture and upstream runtime prerequisites/CPU features; record the incompatibility rather than silently choosing another build |
| Model load or out-of-memory failure | Close other applications or reduce context; check the exact GGUF/build combination; do not assume disk size equals RAM |
| Garbled output or weak answers | Check model identity/chat template and preserve an example; small quantised models have limited quality |
| Unknown option or nonzero exit | Record diagnostics and pinned build; correct the prepared instructions based on evidence |
| Script blocked by policy | Follow approved local policy; no system-wide policy changes are part of this workflow |

## 7. Optional experimentation

After a successful authorised baseline, change only thread count or context within script limits and record observations. Avoid large model acquisition or broad benchmarking in this first experiment. Offline smoke testing is defined in the phase procedure; formal isolation remains Phase 2.
