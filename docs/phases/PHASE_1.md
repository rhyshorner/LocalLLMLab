# Phase 1 evidence and validation

The [roadmap](../../ROADMAP.md) owns status. Phase 1A, Phase 1B and Phase 1 overall are complete under the revised acceptance criteria. The owner verified successful local inference and both complete Windows PowerShell 5.1 regression suites: 243 storage assertions plus 49 safety assertions, 292 in total. No tests or inference experiments were repeated for this checkpoint. The owner-approved deferral of independent network-disconnected inference to mandatory Phase 8 final Windows x64 release acceptance remains in force: that test is unverified, not passed or waived. Existing experimental evidence and limitations are preserved. Execution dates and raw log paths were not supplied, so none are invented.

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

The failures and corrections below are retained as chronological history. The final owner-verified results under "Latest owner validation and compiler staging" supersede historical statements that a fixture was pending or Phase 1B remained open.

The focused [fixture test](../../tests/Test-ArtifactStorage.ps1) exercises the production shared helper without downloading or running model/runtime artifacts. It checks writes through all seven configured cache/temp environment variables, a harmless child PowerShell process's inherited cache/temp locations and working directory, restoration following success and deliberate native exit-code 7 failure, restoration after missing-working-directory/cache-setup failures, default/portable manifest paths, rejected traversal/rooted/stream paths and local NTFS junction rejection. Regression checks also require the rejection wrapper and intended fixture body to execute exactly once and preserve the caller's location stack. It retains uniquely named fixtures beneath ignored repository `temp/` for manual review and implements no recursive cleanup utility.

**Failed owner run:** the owner manually ran the original fixture after applying a temporary process-scoped execution-policy bypass. The supplied outcome was `CallDepthOverflow,Invoke-ArtifactScope` at the rejection-wrapper invocation (original test line 78), `$? = False`, and a working directory left inside the fixture's `portable root`. This is a failed test, not validation of restoration or storage behaviour. The diagnostic work below did not repeat or change that policy bypass.

**Root cause and correction:** PowerShell variable names are case-insensitive and resolved through calling scopes. `Assert-Rejected`'s `$Action` parameter held the rejection wrapper, shadowing the test's `$action` fixture body. The wrapper's `Invoke-ArtifactScope -Action $action` therefore received that same wrapper and invoked it recursively. This is a test-harness name collision interacting with normal helper callback invocation, not recursion initiated by the production helper. Rename the assertion parameter to `$Operation` and the storage callback to `$fixtureAction`. A bounded regression deliberately retains a caller variable named `$action` to detect reintroduction of the collision; a second wrapper entry raises an unexpected exception immediately. Exact expected-error matching remains intact, with no increase to call-depth limits or suppression of unexpected exceptions.

**Working-directory investigation:** a bounded standalone PowerShell diagnostic reproduced repeated wrapper calls with zero intended-body calls. A disposable child PowerShell diagnostic using the same nested `Push-Location`/`try`/`finally` structure reproduced `CallDepthOverflow` and an unrestored directory even though some cleanup ran. Exhausting the interpreter's call depth prevents reliable full cleanup/unwinding; it is not equivalent to the intended ordinary fixture exception. A corrected standalone interaction invoked the intended body once, propagated its expected exception and restored the directory and one process-environment sentinel after failure. Its original stack-content check was defective and is superseded by the explicit enumeration diagnostics below. These diagnostics used literal diagnostic functions, not policy-bypassed loading of repository scripts. They isolate the language behaviour; they do not constitute a passing run of the full production storage helper. No production helper change is warranted by this diagnosed harness defect; existing success/failure restoration assertions remain.

**Subsequent stack-enumeration correction:** the owner reran the fixture in a fresh `powershell.exe -NoLogo -NoProfile` process. It failed at the initial stack snapshot with `PropertyNotFoundStrict`: `Get-Location -Stack` emits a `PathInfoStack` collection, so pipeline access to `$_.Path` treated the collection as an entry. Both snapshot sites now use explicit `GetEnumerator()` iteration. Comparisons check the count and each path at its original index, preserving order and duplicates. Fixture success/failure cases now cover controlled empty and populated caller stacks; a same-count reordered sequence must be rejected. The fixture saves and reconstructs the caller's original default-stack contents and restores its active stack/directory. Strict mode, environment/restoration, exactly-once and recursion assertions are retained; production code is unchanged.

Windows PowerShell 5.1 strict-mode standalone diagnostics reproduced the original property error and verified zero entries for an empty stack, four individual ordered entries including duplicates for a populated stack, normal success/failure restoration for both scenarios, rejection of same-count reordered contents and exact reconstruction of an initially populated caller stack. These small collection/location diagnostics did not execute the full fixture or production helper. `AllSigned` still blocks full fixture loading here; Phase 1B remains open until the complete corrected fixture passes.

**Subsequent scope-entry defect:** the owner reported successful directory restoration but a stack increase from zero to one. Focused Windows PowerShell 5.1 diagnostics isolated the exact operation: `Push-Location` pushes the original directory before attempting to enter a missing destination, then throws. The production helper placed this call before its inner `try/finally`, so that failure bypassed `Pop-Location`. Failed `Set-Location` leaves the stack unchanged; normal callback success/failure and fixture snapshot/replay were not responsible for this additional entry.

The production helper now saves its original `PathInfo`, uses `Set-Location` rather than a push/pop pair, and restores the saved directory in the outer `finally`. A nested `finally` preserves environment restoration even if directory restoration itself errors. The helper never clears or otherwise mutates the caller's location stack. The missing-directory regression now runs with both empty and populated caller stacks, checks zero callback invocations and compares every stack entry before fixture teardown; previous enumeration, recursion, exactly-once and strict-mode checks remain intact.

Eight strict-mode standalone diagnostic cases passed: success, callback exception, missing destination and setup exception, each with empty and populated stacks containing duplicate entries. They checked exact stack contents/order, working directory, a process-environment sentinel and expected exception/callback behaviour. These literal diagnostics isolate the correction without loading unsigned repository scripts; they are not a passing full-fixture result. Production/helper syntax checks and `git diff --check` passed. The complete storage fixture still requires an approved execution context under the unchanged `AllSigned` restriction, so Phase 1B remains open. Existing inference evidence, artifact pins, containment requirements and Phase 8 disconnected acceptance are unchanged.

**Current validation status:** the owner has verified all 243 storage assertions, covering cache/temp placement, environment restoration, failure-path directory restoration and containment, and all 49 safety assertions. Earlier failures remain historical evidence. This tool session's `AllSigned` restriction did not prevent owner verification in the approved Windows PowerShell 5.1 context; no policy is changed or bypassed for this checkpoint. No Phase 1 acceptance blocker remains under the revised criteria.

Correction static checks passed: the revised fixture parses, all 48 local references/anchors in the currently changed Markdown files resolve, production scripts and artifact pins/defaults are unchanged, and `git diff --check` passes. The standalone diagnostics above are the dynamic evidence for the root-cause analysis; the full corrected repository fixture is not reported as passed.

Closure static checks passed: fixture-script parser validation, 67 local documentation references/anchors, five documentation PowerShell code blocks, unchanged runtime/model/inference manifest sections, ignored fixture storage and `git diff --check` (with a separate whitespace check for the new untracked test). These checks do not substitute for the blocked dynamic fixture run. No production implementation changes were made; closure changes remain uncommitted for review.

### Targeted robustness review

**Subsequent blocked-cache failure:** the owner reported `Action must not run`; the safety fixture was not reached. The obstruction fixture was correctly constructed. A focused reproduction showed Windows PowerShell 5.1 `New-Item -ItemType Directory -Force` returning no item and reporting success while an existing file remained unchanged. The production scope consequently assigned cache paths that were not directories and invoked the callback. Cache/temp initialization now uses `Directory.CreateDirectory`, which rejects an existing file. The regression additionally requires zero callback executions and preservation of the obstruction's file type/content, retaining all environment, directory and stack restoration checks and the existing rejection pattern.

The complete two-script command was attempted in the available tool context after this correction. It failed before loading `Test-ArtifactStorage.ps1` because the effective policy is `AllSigned` and the scripts are unsigned; `Test-Phase1Safety.ps1` was not reached. Policy scopes were inspected, signatures confirmed `NotSigned`, and no usable current-user code-signing private key was available. No policy was changed and no restriction bypassed. This is an execution limitation, not a suite pass; the full manual block below remains required in an approved context. Phase 1B remains open until both scripts pass.

One focused pass covered the five Phase 1 scripts, shared manifest handling and storage fixture. Existing inference measurements were reused; no downloaded engine/model was run. Findings and corrections:

| Severity | Confirmed defect | Correction and evidence |
|---|---|---|
| P1 | Windows PowerShell 5.1 legacy native binding removes prompt quotes and corrupts some trailing backslashes | Explicit Windows CRT argument quoting in legacy mode; retain normal arguments for modern native binding. A synthetic compiled argument probe reproduced corruption and verified ten corrected arguments including empty text, Unicode, quotes, backslashes and newlines. Flags/settings are unchanged |
| P1 | Null size/empty published digest bypassed both original integrity conditions | Validate required positive integer size, SHA-256 shape, HTTPS source and destination paths before provisioning. All entry points share manifest validation; no unverified-digest fallback. Confirmed by source-condition evaluation; full helper regressions await permitted execution |
| P2 | `Move-Item` nests a partial file/staging directory inside an existing destination directory, permitting misleading publication success | Reject cached directory destinations and publish through no-overwrite `File.Move`/`Directory.Move`. Synthetic filesystem diagnostics reproduced the original nesting; regressions inject destination-creation races without network access |
| P2 | Path inspection suppressed access/other errors as though the path did not exist | Suppress only `ItemNotFoundException`; propagate other inspection failures before writes. Confirmed by code inspection; a scoped access-denied fixture checks the corrected guard |

No P0 defect was established by this pass. The [additional safety fixture](../../tests/Test-Phase1Safety.ps1) complements the unchanged storage assertions and adds malformed-manifest rejection, cached-file size/hash rejection, download/extraction publication races, unexpected path-inspection errors, nested scope/originally absent cache restoration, process TLS restoration, native argument fidelity and synthetic inference-wrapper success, nonzero exit, startup and transcript failures. Its download commands are replaced with offline fixtures or fail-fast stubs. Generated executables and empty GGUF placeholders live only beneath its marked, ignored synthetic root; they are not acquired artifacts or real inference evidence. The C# probe uses Windows PowerShell 5.1's existing framework compiler, with no installation/dependency added.

Earlier parser checks covered all seven PowerShell files; `git diff --check` and unchanged runtime/model/inference manifest-section checks passed. Native stderr with exit code zero was also checked with a harmless Windows command and did not produce a misleading failure. These checks were not suite passes; the latest owner evidence superseding the earlier pending storage status follows.

### Latest owner validation and compiler staging

The owner reports successful completion of both full suites in Windows PowerShell 5.1:

| Suite | Owner-verified result | Native execution |
|---|---|---|
| `Test-ArtifactStorage.ps1` | PASS: 243 fixture assertions | No model/runtime executed |
| `Test-Phase1Safety.ps1` | PASS: 49 safety assertions | Synthetic probes only, not models |
| Combined | **292 successful regression assertions** | No new model inference experiments |

PowerShell returned successful execution status and the owner reported `Phase 1 safety validation succeeded: True`. The storage suite passed before the final test-only compiler staging correction; production code remained unchanged between these successful executions. This is owner-verified dynamic evidence, not agent-executed test evidence or a new rerun. The earlier safety run's `Add-Type` failure at original line 167 ("Could not write to output file ... The directory name is invalid") is retained below as correction history, not the current result.

Targeted compiler diagnostics reproduced the failure with Unicode output and `TEMP`/`TMP` paths. Unicode output with ASCII temporary paths compiled successfully, as did ASCII output/temporary paths and ASCII staging containing spaces. Thus Unicode output alone was not the cause; the legacy compiler's temporary-path handling was implicated. An ASCII-compiled synthetic executable was copied byte-for-byte and successfully launched from a Unicode/space-containing path. No inference engine or model was executed.

The safety fixture compiles in a unique, validated ASCII-only directory beneath the checkout's ignored `temp/`, using that root for process-local compiler temporary/cache paths and the working directory. A non-ASCII checkout path fails clearly rather than using an uncontrolled fallback. It copies the generated probe to the original Unicode/space fixture directory, verifies SHA-256 agreement, and retains every original native argument round-trip assertion. Both roots are marked synthetic and retained for manual review/cleanup; no recursive deletion utility is introduced. Production code was unchanged by this compiler correction. The owner-verified full safety pass completes Phase 1B; Phase 8 disconnected release acceptance is unchanged.

Remaining unverified risks are disclosed rather than expanded into new infrastructure: hostile concurrent path replacement between inspection and use; forced termination/disk exhaustion/locked-file cleanup; caller-directory removal during cleanup masking an earlier exception; concurrent mutation of the manifest between parsing and result-file copying; shared-process parallel environment scopes; other PowerShell hosts/native binding modes. Reparse/lexical checks are not a sandbox, extracted DLLs are not individually rehashed on reuse, and checksum agreement is not publisher authentication. These limits do not replace Phase 2 controls or the mandatory independent Phase 8 final Windows x64 disconnected smoke test. No future-phase work was implemented.

Historical independent safety-rerun command after the compiler correction, from a fresh approved Windows PowerShell 5.1 session at the checkout root (retained for reproducibility; no rerun is required or performed for this checkpoint):

```powershell
& {
    $ErrorActionPreference = 'Stop'
    .\tests\Test-Phase1Safety.ps1
}
```

Fixtures test supported application/cache settings and harmless child behaviour, not every possible native runtime write, complete native transcript capture, OS logging or sandbox enforcement. The existing D-drive model runs and static path checks remain separate evidence. No actual model inference, downloads, network disconnection or system configuration changes are part of these tests.

## Remaining validation and acceptance

**Final acceptance: complete.** Local provisioning, digest comparisons, portable D-drive execution and single-turn generation are supported by the supplied evidence. The owner has verified all 243 storage/restoration/containment assertions and all 49 safety assertions. The tutorial documents reproduction and troubleshooting; raw private results and retained synthetic/generated artifacts remain excluded from Git. Phase 1A, Phase 1B and Phase 1 are accepted under the revised criteria, with no remaining Phase 1 blocker. No dynamic suite, inference experiment or production implementation change was repeated for this checkpoint.

**Next milestone:** Education-First Product Vision and Architectural Realignment, before Phase 2 implementation. Neither architectural realignment nor Phase 2 implementation is authorised or begun by this checkpoint.

Successful local GGUF execution using `--offline` supports offline inference as a reasonable working assumption, but independent network-disconnected execution has not been performed. The owner-approved deferral is neither a passed test nor formal network isolation, sandboxing or security certification. Phase 2 still designs and implements appropriate isolation controls and validates their behaviour.

**Mandatory deferred release validation:** [Phase 8 final Windows x64 release acceptance](../../ROADMAP.md#phase-8-publication) requires an independent network-disconnected inference smoke test on the final release. In an authorised environment where disconnection will not disrupt business operations or remote access, use already provisioned final-release artifacts, disconnect through ordinary approved controls ensuring no alternative active connection, run the tutorial's factual prompt with the recorded portable settings, and retain release/artifact identity, actual invocation, output, exit status and how disconnection was established. Restore connectivity afterward; defer wherever this would disrupt access. This future test does not replace Phase 2 isolation-control validation. No network disconnection is authorised or performed during this closure task.

## Historical context after product realignment, 2026-12-15

The checkpoint statements above about realignment being the next unauthorised milestone are historical. The owner subsequently approved all ten product design decisions and authorised documentation-only realignment. [Current roadmap](../../ROADMAP.md), [requirements](../REQUIREMENTS.md) and [ADR index](../adr/README.md) supersede the old gateway, configuration-mode and Phase 6 retrieval guidance. Phase 2, including 2A, remains unstarted; [PHASE_2A.md](PHASE_2A.md) is a task specification only. All original observations, 292 owner-passed assertions, acceptance decisions and limitations above remain unchanged. No test or inference was rerun. Mandatory independent Phase 8 disconnected acceptance remains unverified, with a separate Phase 1 configuration check if the final bundle differs as specified in the current requirements.
