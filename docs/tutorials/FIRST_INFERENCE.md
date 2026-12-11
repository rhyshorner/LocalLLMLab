# First CPU inference on Windows

## 1. What you will learn

Inspect a Windows machine, explicitly provision a pinned engine and model, and submit one local prompt. The owner has validated portable CPU-only execution on the specific Windows 10 machine recorded in [Phase 1 evidence](../phases/PHASE_1.md), including published-digest matches and four inference runs. Independent network-disconnected inference remains unverified and is now a mandatory Phase 8 final Windows x64 release acceptance test. Commands below are reproduction instructions for authorised sessions, not a request to repeat completed experiments or downloads during documentation reconciliation.

Prerequisites: Windows x64, 64-bit Windows PowerShell 5.1 or PowerShell 7, Git checkout, internet during initial provisioning and enough free disk/RAM. Windows 10 Pro x64 with PowerShell 5.1 worked on the recorded machine; this does not establish compatibility for all Windows 10 systems, PowerShell hosts or CPUs. Windows 11 remains an untested proposed baseline. Administrator access is not required.

## 2. Why it matters

An engine and model are separate artifacts with separate licences. Explicit provisioning makes their origins visible and lets later execution use local files. Read the [hardware targets](../HARDWARE.md); model disk size alone does not establish sufficient memory.

## 3. How it works

llama.cpp loads pretrained weights and performs inference: it generates tokens without training a new model. GGUF contains tensors and metadata, including information used for tokenisation and the chat template. Our selected Q4_K_M artifact uses approximately four-bit quantisation with mixed precision; it is not exactly four bits for every stored number. See [parameters and weights, training/inference, tokenisation, quantisation and GGUF](../GLOSSARY.md).

The [manifest](../../config/artifacts.json) is authoritative for downloads, filenames, sizes, revisions, checksums, licences and destinations relative to the selected artifact root. The default root is the checkout. It selects official llama.cpp `b12858` Windows CPU x64 (an upstream pre-release) and Qwen's Qwen2.5-0.5B-Instruct Q4_K_M GGUF at an immutable repository revision. This combination ran on the recorded machine. The smaller model minimises the first experiment; quality is not guaranteed.

Research reviewed 2026-12-10: [official runtime release](https://github.com/ggml-org/llama.cpp/releases/tag/b12858), [release asset metadata](https://api.github.com/repos/ggml-org/llama.cpp/releases/assets/811810623), [official model metadata](https://huggingface.co/api/models/Qwen/Qwen2.5-0.5B-Instruct-GGUF?blobs=true), and [pinned CLI argument source](https://github.com/ggml-org/llama.cpp/blob/b12858/common/arg.cpp). Source inspection did not establish packaged CLI compatibility: the initial `--conversation` argument failed. The owner inspected the pinned executable's help and confirmed `--single-turn` with `--prompt`; removing the unsupported argument enabled the four successful runs. Executable evidence supersedes that earlier assumption. Other CPUs/builds still need their own compatibility evidence.

## 4. Practical instructions

Open PowerShell in the checkout root. If necessary, first use `Set-Location 'C:\path\to\LocalLLMLab'`, substituting the actual checkout path. Scripts resolve artifact paths from their own location; they also work when invoked by absolute path from another directory.

The following uses default repository storage for a new installation. On the already provisioned D-drive machine, skip provisioning and use the portable reproduction commands below.

```powershell
Get-Content .\config\artifacts.json
.\scripts\Get-HardwareInfo.ps1
.\scripts\Install-Runtime.ps1
.\scripts\Install-Model.ps1
.\scripts\Start-Inference.ps1 -Prompt 'What is the capital of France? Answer in one sentence.'
```

Inspect the manifest and scripts before running them. Follow your organisation's script policy; these commands do not change execution policy. Do not bypass a managed restriction. Hardware output contains machine specifications: review it before sharing.

Both installers disclose the source URL and local destination. Downloads go to unique temporary files, are size/hash checked and only then become final files. Existing artifacts are checked and reused, avoiding repeat downloads. Failed temporary downloads are removed; rejected existing files are left for inspection. Runtime extraction is staged and checks for the expected executable without running it. Keep the entire extracted directory, including DLLs and notices. On repeat installation the archive is rechecked; a matching extraction marker allows reuse but does not independently verify every extracted file.

The manifest records a GitHub-published SHA-256 for the runtime archive and Qwen's published Git LFS SHA-256 for the model. Scripts compare the calculated hashes to those recorded digests. The owner reported both matches; [Phase 1 evidence](../phases/PHASE_1.md#artifact-integrity-and-argument-compatibility) records the exact digests. A matching digest establishes byte agreement with the manifest, not independent publisher authentication or safety. Review [runtime MIT terms](https://github.com/ggml-org/llama.cpp/blob/b12858/LICENSE), [model Apache-2.0 terms](https://huggingface.co/Qwen/Qwen2.5-0.5B-Instruct-GGUF/blob/9217f5db79a29953eb74d5343926648285ec7e67/LICENSE) and bundled third-party notices; project MIT terms do not replace them.

Optional explicit controls:

```powershell
.\scripts\Start-Inference.ps1 -Prompt 'Explain tokenisation in two sentences.' -ContextTokens 2048 -OutputTokens 96 -Threads 2
```

Defaults: 2048-token context, 128 output tokens, four CPU threads, zero GPU layers, temperature 0.2 and seed 42. Other sampling settings use the pinned engine defaults; record effective settings when validating. The prompt and chat template also consume context, so a long prompt can exhaust the budget. `--single-turn --prompt` supplies the single-turn prompt and requests exit after one reply. The unsupported conversation argument is absent from the script. `--offline` requests engine offline behaviour; no remote model identifier is supplied. This is not an OS-enforced network boundary.

### Portable storage and the low-resource work-machine profile

Pass the same optional `-ArtifactRoot` to both installers and inference. Omitting it preserves `downloads/`, `runtimes/` and `models/` beneath the checkout, independent of the caller's current directory. An explicit root must be an absolute local drive directory, such as `D:\LocalLLMLab`, rather than a drive root, network path or provider path. Rooted child paths, parent traversal, alternate data streams and paths through junctions or symbolic links (reparse points that redirect filesystem access) are rejected. Runtime archive entries are checked before extraction. Use a dedicated directory you control; do not modify its paths concurrently with scripts.

Work-machine profile: Intel i5-9600K, nominally 16 GB RAM and Windows 10 Pro x64, with approximately 165 GB free on D: reported during preparation. The [validated environment](../phases/PHASE_1.md#phase-1b-validated-environment) records exact owner-supplied specifications. The low-resource baseline uses two CPU threads, 1024 context tokens, at most 128 generated tokens, zero GPU layers and `D:\LocalLLMLab`. The sustained-generation experiment increased only the output limit to 512. These settings are not resource or performance guarantees. Context includes the prompt, chat template and generated reply; an output token is a piece of text rather than necessarily a whole word. CPU threads control parallel CPU work. GPU layers remain fixed at zero; there is no GPU-enabling parameter.

For an authorised new portable installation, from the checkout root (skip installers when already provisioned):

```powershell
.\scripts\Install-Runtime.ps1 -ArtifactRoot 'D:\LocalLLMLab'
.\scripts\Install-Model.ps1 -ArtifactRoot 'D:\LocalLLMLab'
```

### Reproducing the four recorded prompts

Use already provisioned local artifacts. These equivalent commands reproduce the owner-supplied prompts/settings; the historical raw command lines were not supplied. Temperature 0.2, seed 42, zero GPU layers and remaining engine-default sampling settings are retained by the script. Fixed settings do not guarantee identical text or timings. Run only in a separately authorised execution session:

```powershell
$inferenceSettings = @{ ArtifactRoot = 'D:\LocalLLMLab'; Threads = 2; ContextTokens = 1024 }
.\scripts\Start-Inference.ps1 @inferenceSettings -OutputTokens 128 -Prompt 'What is the capital of France? Answer in one sentence.'
.\scripts\Start-Inference.ps1 @inferenceSettings -OutputTokens 128 -Prompt 'List exactly three colours, one per line, with no explanation.'
.\scripts\Start-Inference.ps1 @inferenceSettings -OutputTokens 128 -Prompt 'Explain the difference between model training and inference in two sentences.'
.\scripts\Start-Inference.ps1 @inferenceSettings -OutputTokens 512 -Prompt 'Explain how a computer works, including its processor, memory, storage and operating system. Provide a detailed explanation for a beginner.'
```

The external layout is:

| Directory under the selected root | Contents |
|---|---|
| `downloads/` | Pinned runtime archive and its temporary partial download |
| `runtimes/` | Complete extracted runtime, notices, digest marker and temporary extraction staging |
| `models/` | Pinned model and its temporary partial download |
| `temp/` | Temporary files requested through process-local `TEMP` and `TMP` |
| `cache/` | Engine/library caches and process-local application-data locations |
| `results/<UTC timestamp>-<unique ID>/` | Inference arguments, manifest snapshot, console transcript and native exit code when available |

Scripts temporarily direct supported cache and temporary-file environment settings beneath this root, run the engine from its results directory, and restore the caller's environment and working directory afterward, including on failure. No persistent environment variables, PATH, registry, policies, services or installations are changed. Installers run in the foreground and do not execute acquired binaries; inference invokes one foreground CLI process. The hardware-reporting script writes no artifacts and needs no root parameter.

Each inference invocation retains its exact native arguments and manifest snapshot; transcripts may omit native output depending on the PowerShell host, so review capture during authorised execution and retain missing diagnostics manually beneath the selected `results/`. Prompts and outputs may be private. Failed native startup can leave a partial results directory without an exit-code file. Inference checks that local files exist but does not independently rehash them; rerun explicit installers to recheck archive/model integrity when needed, not simply to repeat completed verification. Moving the entire root preserves its relative layout; pass its new absolute path on every invocation. Previous result records retain their historical absolute paths. No artifacts are migrated automatically when selecting a different root.

Path validation prevents accidental script writes through redirected paths; these scripts are not an operating-system sandbox. Native code, PowerShell hosts, OS logs, paging and security software can write elsewhere. The supplied runs validate D-drive execution, but do not independently establish every native cache/temp write location. [Focused fixture verification](../phases/PHASE_1.md#portable-fixture-verification) records final owner-verified passes of all 243 storage assertions and all 49 safety assertions, alongside the retained correction history and limitations. Existing versions, published digest comparisons and provenance limitations remain unchanged.

### Safe manual cleanup

Wait for the foreground installer/inference command to finish and close any process using the runtime or model. Inspect the exact selected directory in File Explorer (for this profile, `D:\LocalLLMLab`), including private results you may want to keep. Back up needed evidence and licences before deleting anything. Manually delete only the reviewed artifact files or dedicated root using File Explorer; do not delete the checkout when using default storage. With default storage, review only `downloads`, `runtimes`, `models`, `temp`, `cache` and `results` beneath the checkout. Never follow or delete an unexpected junction target. Removing caches/temp files loses reusable data; removing runtime/model files requires later explicit provisioning. Scripts remove only their own failed download/extraction staging, not existing artifacts. There is no recursive artifact-deletion command or cleanup utility.

## 5. Observed behaviour and limitations

The owner reported matching artifact digests, successful native version reporting, model loading and four generated responses with automatic exit. The factual answer was correct. The colours response contained three colours but failed the requested line formatting; the training explanation exceeded the sentence limit and overgeneralised labelled-data requirements. Longer generation showed repetition, limited precision and an incomplete final sentence. Successful execution and response quality are separate outcomes. Only run 1's numeric exit code was explicitly supplied (0).

See [preliminary inference/resource evidence](../phases/PHASE_1.md#preliminary-inference-evidence) for the authoritative measurements and responses. These are owner observations, not controlled benchmarks or new measurements from this reconciliation. Use the [foreground monitoring procedure](../EXPERIMENTS.md#foreground-process-memory-monitoring) to collect comparable memory/CPU samples during an authorised future run.

Engine diagnostics may include loading time, prompt processing rate and generation rate. Preserve actual labels, units and effective backend/thread settings. Loading time, time to first token and total request time are different; tokens/second for prompt processing is not generation throughput. Missing metrics should be marked unavailable. See [measurement definitions](../EXPERIMENTS.md). Phase 1 needs baseline observations, not a benchmark harness. Sampling and fixed seeds do not guarantee identical answers across builds.

## 6. Verification and troubleshooting

Follow the [Phase 1 validation and acceptance record](../phases/PHASE_1.md#remaining-validation-and-acceptance). Retain actual artifact hashes, hardware snapshot, invocations, output, exit status and limitations beneath the selected root's `results/` folder (Git-ignored with default storage). Verify CPU backend selection in actual diagnostics, not just the zero-GPU-layer request. Offline inference is a reasonable working assumption from successful local GGUF execution with `--offline`, not independently verified. The mandatory disconnected smoke test belongs to Phase 8 final Windows x64 release acceptance in an authorised non-disruptive environment. This approved deferral is not a passed test. Phase 2 still implements and validates isolation controls; application-level offline behaviour is not formal isolation or security certification.

| Symptom | Action |
|---|---|
| Missing runtime/model | Check the same `-ArtifactRoot` was used for installation and inference; run the corresponding explicit installer only on the authorised machine; inference never downloads |
| Rejected artifact path | Use an absolute local directory without junctions/symlinks or traversal; inspect the reported path instead of bypassing validation |
| Download/TLS/proxy failure | Review the printed source and network policy; retry after resolving access; do not disable certificate verification |
| Hash/size mismatch | Stop. Inspect/remove only the rejected artifact after review; compare metadata to the pinned publisher source before retrying |
| Extraction layout differs | Inspect the verified archive and update the documented executable path deliberately; do not guess and execute another binary |
| Incomplete runtime directory | Move the named directory aside after inspection and rerun extraction from the cached verified archive |
| Missing DLL or illegal instruction | Keep bundled DLLs together, check x64 architecture and upstream runtime prerequisites/CPU features; record the incompatibility rather than silently choosing another build |
| Model load or out-of-memory failure | Close other applications or reduce context; check the exact GGUF/build combination; do not assume disk size equals RAM |
| Garbled output or weak answers | Check model identity/chat template and preserve an example; small quantised models have limited quality |
| Unknown option or nonzero exit | Record diagnostics and pinned build; correct the prepared instructions based on evidence |
| `invalid argument: --conversation` | Use the corrected script; pinned executable help supports `--single-turn` and `--prompt` for the observed single-turn behaviour |
| Script blocked by policy | Follow approved local policy; no system-wide policy changes are part of this workflow |

## 7. Optional experimentation

After a successful authorised baseline, change only thread count or context within script limits and record observations. Avoid large model acquisition or broad benchmarking in this first experiment. Offline smoke testing is defined in the phase procedure; formal isolation remains Phase 2.
