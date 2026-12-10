# Phase 1 evidence and validation

The [roadmap](../../ROADMAP.md) owns status. Phase 1A is complete; Phase 1B has validated local inference and awaits focused portable storage/restoration fixture verification. The owner has approved deferring independent network-disconnected inference to mandatory Phase 8 final Windows x64 release acceptance. It remains unverified, not passed. This document preserves owner-supplied execution evidence; closure work does not repeat the experiments or modify the existing artifact directory. The execution date and raw log paths were not supplied, so no run date or log location is invented.

## Preparation evidence

The [artifact manifest](../../config/artifacts.json) pins an official Windows x64 CPU runtime and one Qwen-published small GGUF with published size/digest metadata. Phase 1A prepared [scripts](../../scripts/Start-Inference.ps1) and the [first tutorial](../tutorials/FIRST_INFERENCE.md) without downloading or running artifacts. Its historical static checks below did not establish runtime compatibility; subsequent owner evidence is recorded separately.

The original proposed Windows 11 baseline remains untested. The selected runtime is an upstream pre-release. Compatibility on other machines, detailed native allocation/cache behaviour and independent offline execution are not established by the owner runs. Exact manifest provenance and limitations accompany the results below.

Phase 1A also added optional portable storage through `-ArtifactRoot` on both installers and inference. Omitting it keeps repository-relative artifact locations. Runtime/model/download paths, extraction staging, supported temporary/cache settings and per-invocation inference results resolve beneath the selected root, with lexical containment and reparse-point checks. Version pins, digest comparisons and provenance metadata are unchanged. The [tutorial's portable profile and manual cleanup instructions](../tutorials/FIRST_INFERENCE.md#portable-storage-and-the-low-resource-work-machine-profile) own execution examples and storage layout. The owner subsequently validated provisioning and inference from `D:\LocalLLMLab`.

## Phase 1A verification

This section records preparation-session evidence and restrictions at that time, before the owner provisioned and executed the artifacts. Its `AllSigned` policy observation is historical; the owner later reported an effective `RemoteSigned` policy. This reconciliation changes neither policy.

On 2026-12-10, PowerShell parser validation passed for all five script files (four entry points and one shared provisioning helper). Manifest JSON parsing, required fields, SHA-256 shape, filenames, positive sizes and repository-relative destination checks passed. All five representative artifact/temporary/result paths were Git-ignored, and no selected artifacts were present. Forty local links/anchors in changed Markdown files passed. Changed/new file whitespace checks and `git diff --check` passed.

Static review confirmed script-root path resolution, both missing-artifact errors preceding native launch, explicit zero GPU layers/offline mode, and no download call in the inference script. Pinned upstream argument/build source was inspected for CLI flags, executable target and packaging. Installers were not executed; no provisioning request, binary download or real inference occurred.

A safe missing-runtime invocation from another working directory was attempted but blocked before script execution by this machine's unsigned-script policy. Execution policy was not changed or bypassed. Consequently dynamic path/error handling, hardware reporting, download/extraction behaviour and native argument handling remain unvalidated; static checks are not presented as runtime tests. These limitations are carried into Phase 1B.

Portable-storage follow-up on 2026-12-11: all five PowerShell files passed parser validation. Abstract syntax tree (AST, the parser's structured representation of source) checks confirmed `-ArtifactRoot` and shared validation/storage scope on all three relevant entry points. Checks using path patterns read from that AST rejected relative/UNC/device roots, rooted child paths, parent traversal, alternate data streams, wildcards and ambiguous trailing-dot paths. Eighteen read-only .NET path-resolution cases covered manifest destinations plus temporary/cache/result locations beneath the checkout, `D:\LocalLLMLab` and a spaced external root; default manifest destinations matched the original repository-relative layout. These checks did not execute the authored helper functions or access/create D-drive artifacts. Static review confirmed reparse-point guards, archive-entry validation, process-only environment restoration, CPU-only arguments and missing-artifact checks before results creation/native launch. New default cache/temp/result paths are Git-ignored; version/provenance pins are unchanged; `git diff --check` passed. The local `AllSigned` policy was read and respected. No scripts, downloads, extraction or native inference were executed, and no system configuration was changed. Real cache redirection, transcript capture, environment restoration on failure and native compatibility remain Phase 1B verification work.

## Reconciliation verification

Targeted verification passed: the changed inference script parses; its native flags retain the corrected owner-supplied help-compatible sequence without additional arguments. All 43 local references/anchors in the five changed Markdown documents resolved, and all five PowerShell code blocks passed syntax parsing without execution. Runtime/model pins, integrity/provenance fields and inference defaults are unchanged; only manifest status/compatibility commentary was reconciled. Representative downloads, binaries, model weights, raw result logs, monitoring CSV, cache and temporary files remain Git-ignored, with none tracked in the artifact directories. Reported arithmetic means were checked with decimal arithmetic, and `git diff --check` passed. No downloads, extraction, inference, monitoring, artifact-directory changes or system/network configuration changes were performed during reconciliation. Changes remain uncommitted for owner review.

## Phase 1B validated environment

All values in this section and the experiments below are owner-supplied observations, not measurements made during reconciliation.

| Property | Recorded value |
|---|---|
| Operating system | Windows 10 Pro x64, build 19045 |
| Processor | Intel Core i5-9600K @ 3.70 GHz |
| Physical cores / logical processors | 6 / 6 |
| Installed / available RAM before provisioning | 15.87 GiB / 6.58 GiB |
| PowerShell | 5.1.19041.2673 |
| Effective execution policy | RemoteSigned |
| Artifact storage | Local fixed NTFS D drive; `D:\LocalLLMLab` |
| Runtime | llama.cpp b12858, commit bf062c601, version 1.1.0-dev; pinned upstream pre-release |
| Model | Qwen2.5-0.5B-Instruct, Q4_K_M; 491,400,032 bytes |

Windows 10 compatibility is demonstrated for this specific configuration only. Successful version reporting, model loading and generation establish that this engine/model combination ran there; they do not establish universal Windows 10 or CPU compatibility.

### Artifact integrity and argument compatibility

Both locally calculated SHA-256 digests matched the published values recorded in the manifest:

| Artifact | Locally calculated and matching recorded SHA-256 |
|---|---|
| Runtime archive | `6be1a0b1e55219299935126468fe50f5b9b74656bbb940492627574dc1c77f31` |
| Model | `74a4da8c9fdbcd15bd1f6d01d621410d31c6fc00986f5eb687824e7b93d7a9db` |

These comparisons verify byte agreement with the pinned manifest, not independent publisher authentication or artifact safety. The archive digest does not independently rehash every extracted executable/DLL. Runtime/model versions, source revisions, download URLs and licence/provenance records remain pinned in the manifest.

The initial invocation failed with `error: invalid argument: --conversation`. The owner inspected the pinned executable's `--help`: that flag was unsupported, while `--single-turn` and `--prompt` supplied the required behaviour. The owner removed the unsupported flag, retaining `'--offline', '--single-turn', '--prompt', $Prompt`; all four subsequent runs succeeded and visibly exited automatically. Executable help and observed behaviour supersede the earlier source-only compatibility assumption. No new inference flags were added.

## Preliminary inference evidence

Common settings: two CPU threads, zero GPU layers, 1024 context tokens, temperature 0.2, seed 42 and engine-default remaining sampling settings. Every run used `--offline`, `--single-turn` and an explicit local model path beneath `D:\LocalLLMLab`. The [tutorial](../tutorials/FIRST_INFERENCE.md#reproducing-the-four-recorded-prompts) supplies equivalent reproduction commands; these are not claimed as raw captured invocations.

| Experiment | Output limit (tokens) | Prompt tokens/s | Generation tokens/s |
|---|---:|---:|---:|
| 1. Basic factual knowledge | 128 | 127.2 | 43.6 |
| 2. Formatting constraints | 128 | 138.3 | 45.3 |
| 3. Technical knowledge | 128 | 132.3 | 43.5 |
| 4. Sustained generation | 512 | 134.0 | 39.7 |
| Arithmetic mean | — | 132.95 | 43.025 |

These are preliminary observations from four different prompts, not repeated controlled benchmarks. The means are unweighted arithmetic means of the reported rates, not aggregate token throughput. Prompt processing and generation are separate activities; their rates are not interchangeable. Wall-clock latency, exact generated token counts, cold/warm conditions and controlled background load were not supplied. Formal benchmarking infrastructure remains Phase 4.

1. **Basic factual knowledge.** Prompt: `What is the capital of France? Answer in one sentence.` Response: `The capital of France is Paris.` Correct answer and instruction followed. Numeric exit code explicitly verified as **0**.
2. **Formatting constraints.** Prompt: `List exactly three colours, one per line, with no explanation.` Response: `Red, Yellow, Blue`. Successful inference and three colours, but the one-colour-per-line formatting requirement failed.
3. **Technical knowledge.** Prompt: `Explain the difference between model training and inference in two sentences.` Successful inference with a broadly correct conceptual explanation, but four sentences instead of two and an overgeneralisation that training requires labelled data. The full response was not supplied and is not reconstructed here.
4. **Sustained generation.** Prompt: `Explain how a computer works, including its processor, memory, storage and operating system. Provide a detailed explanation for a beginner.` Structured generation covered the requested topics, with repetition and limited technical precision. The incomplete final sentence is consistent with reaching the 512-token output limit; the exact generated token count and termination reason were not independently measured. The full response was not supplied.

All four runs visibly exited automatically; numeric exit codes for runs 2–4 were not explicitly supplied. Successful execution does not imply factual accuracy, precision or instruction-following success.

### Preliminary resource observations

During Experiment 4 the owner sampled `llama-cli` through PowerShell `Get-Process` at approximately 500 ms intervals, collecting 28 samples.

| Measurement | Observed value |
|---|---:|
| Initial working set | 37.28 MiB |
| Working set after initial loading | 501.00 MiB |
| Highest observed working set | 504.18 MiB |
| Highest observed peak working set | 504.18 MiB |
| Highest observed private memory | 203.17 MiB |
| Last observed cumulative CPU time | 26.171875 seconds |

Working set is resident process memory; private memory is private committed memory. They describe different, overlapping aspects of memory use and must not be added together. Working set remained approximately 503–504 MiB during sustained generation. This is consistent with memory-mapped model loading (file-backed data accessed through virtual memory), but the actual allocation breakdown has not been independently established. Sampled values can miss final or transient allocations. CPU time accumulates across threads and is not elapsed wall-clock time. A short experiment does not establish the absence of memory leaks. See the [foreground monitoring procedure](../EXPERIMENTS.md#foreground-process-memory-monitoring).

## Portable fixture verification

The focused [fixture test](../../tests/Test-ArtifactStorage.ps1) exercises the production shared helper without downloading or running model/runtime artifacts. It checks writes through all seven configured cache/temp environment variables, a harmless child PowerShell process's inherited cache/temp locations and working directory, restoration following success and deliberate native exit-code 7 failure, restoration after missing-working-directory/cache-setup failures, default/portable manifest paths, rejected traversal/rooted/stream paths and local NTFS junction rejection. It retains uniquely named fixtures beneath ignored repository `temp/` for manual review and implements no recursive cleanup utility.

**Execution blocker:** this tool session's effective policy is `AllSigned`. A normal attempt to dot-source `scripts/Provisioning.ps1` failed with `PSSecurityException` because it is unsigned, before any helper execution. Policy was neither changed nor bypassed. The fixture test is prepared for an already approved PowerShell session but has not passed here; cache/temp placement, environment restoration and failure-path working-directory restoration are not marked dynamically validated. No production defect has yet been demonstrated by fixture execution. Complete these checks before closing Phase 1B.

Closure static checks passed: fixture-script parser validation, 67 local documentation references/anchors, five documentation PowerShell code blocks, unchanged runtime/model/inference manifest sections, ignored fixture storage and `git diff --check` (with a separate whitespace check for the new untracked test). These checks do not substitute for the blocked dynamic fixture run. No production implementation changes were made; closure changes remain uncommitted for review.

From the checkout root in an already approved session, without changing execution policy:

```powershell
.\tests\Test-ArtifactStorage.ps1
```

Fixtures test supported application/cache settings and harmless child behaviour, not every possible native runtime write, complete native transcript capture, OS logging or sandbox enforcement. The existing D-drive model runs and static path checks remain separate evidence. No actual model inference, downloads, network disconnection or system configuration changes are part of these tests.

## Remaining validation and acceptance

Local provisioning, digest comparisons, portable D-drive execution and single-turn generation are supported by the supplied evidence. The tutorial documents reproduction and troubleshooting; raw private results remain excluded from Git. Under revised owner-approved criteria, the remaining Phase 1 blocker is successful execution of the focused storage/restoration/containment fixtures. Phase 1B is not marked complete while this evidence is missing. Phase 2 is the next development phase after closure, with no implementation authorised by this work.

Successful local GGUF execution using `--offline` supports offline inference as a reasonable working assumption, but independent network-disconnected execution has not been performed. The owner-approved deferral is neither a passed test nor formal network isolation, sandboxing or security certification. Phase 2 still designs and implements appropriate isolation controls and validates their behaviour.

**Mandatory deferred release validation:** [Phase 8 final Windows x64 release acceptance](../../ROADMAP.md#phase-8-publication) requires an independent network-disconnected inference smoke test on the final release. In an authorised environment where disconnection will not disrupt business operations or remote access, use already provisioned final-release artifacts, disconnect through ordinary approved controls ensuring no alternative active connection, run the tutorial's factual prompt with the recorded portable settings, and retain release/artifact identity, actual invocation, output, exit status and how disconnection was established. Restore connectivity afterward; defer wherever this would disrupt access. This future test does not replace Phase 2 isolation-control validation. No network disconnection is authorised or performed during this closure task.
