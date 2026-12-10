# Phase 1 evidence and validation

The [roadmap](../../ROADMAP.md) owns status. Phase 1A prepares scripts and documentation; Phase 1B provisions and validates on the home development machine. Phase 1B is not authorised in the preparation session.

## Preparation evidence

The [artifact manifest](../../config/artifacts.json) pins an official Windows x64 CPU runtime and one Qwen-published small GGUF with published size/digest metadata. [Scripts](../../scripts/Start-Inference.ps1) and the [first tutorial](../tutorials/FIRST_INFERENCE.md) are prepared. No binary/weight download or real runtime invocation has occurred. Checks of scripts do not establish hardware, model, DLL or offline compatibility.

Remaining assumptions: Windows 11 x64 and a 64-bit PowerShell environment; adequate free RAM/disk; supported CPU instructions; bundled/native dependencies; expected root-level executable; GGUF/tokenizer/chat-template support; actual output and metrics. The selected runtime is an upstream pre-release. Published digests were recorded from metadata, not checked against acquired artifacts. Exact manifest provenance and limitations should accompany later results.

## Phase 1A verification

On 2026-12-10, PowerShell parser validation passed for all five script files (four entry points and one shared provisioning helper). Manifest JSON parsing, required fields, SHA-256 shape, filenames, positive sizes and repository-relative destination checks passed. All five representative artifact/temporary/result paths were Git-ignored, and no selected artifacts were present. Forty local links/anchors in changed Markdown files passed. Changed/new file whitespace checks and `git diff --check` passed.

Static review confirmed script-root path resolution, both missing-artifact errors preceding native launch, explicit zero GPU layers/offline mode, and no download call in the inference script. Pinned upstream argument/build source was inspected for CLI flags, executable target and packaging. Installers were not executed; no provisioning request, binary download or real inference occurred.

A safe missing-runtime invocation from another working directory was attempted but blocked before script execution by this machine's unsigned-script policy. Execution policy was not changed or bypassed. Consequently dynamic path/error handling, hardware reporting, download/extraction behaviour and native argument handling remain unvalidated; static checks are not presented as runtime tests. These limitations are carried into Phase 1B.

## Phase 1B procedure — later authorisation required

Use a local checkout containing the reviewed Phase 1A changes; they remain uncommitted for owner review in this session. No push/publication is implied. The [tutorial](../tutorials/FIRST_INFERENCE.md) provides prerequisites and troubleshooting.

1. Inspect `config/artifacts.json` and the scripts. Run `scripts/Get-HardwareInfo.ps1` and record actual OS, CPU, cores, RAM and PowerShell; determine CPU/native prerequisites without assuming architecture alone proves compatibility.
2. Explicitly run `scripts/Install-Runtime.ps1`. Record URL, version, archive size and calculated/published SHA-256 comparison. Inspect extraction layout and preserve notices.
3. Explicitly run `scripts/Install-Model.ps1`. Record revision, size, quantisation, SHA-256 comparison and exact licence evidence.
4. Confirm both size/digest matches, model lineage and complete runtime DLL set. Check available memory/disk and actual runtime compatibility. Metadata verification alone is not this step's completion evidence.
5. Run the factual prompt below; record the answer and process exit status. France's capital is Paris; retain errors/inaccuracies honestly.
6. Run the instruction-following prompt; check exactly three requested items and no extra explanation.
7. Run the technical explanation prompt; assess accuracy and two-sentence instruction adherence separately from speed.
8. Retain actual invocations, hashes, backend/CPU selection, effective sampling/context/threads, startup/generation observations and available memory/timing diagnostics. Record unavailable metrics rather than guessing. Keep private/raw logs under ignored `results/`; add a sanitised summary to this document only after review.
9. For a safe offline smoke test, first finish provisioning. On a locally controlled machine with no remote-access dependency, disconnect using its ordinary network controls or unplug its network cable, ensuring no alternative active connection. Do not change firewall policy or adapters through these scripts. Re-run the factual prompt and record outcome and how disconnection was established; restore normal connectivity afterward. Defer if disconnection could disrupt access. This smoke test does not prove formal network isolation.
10. Correct any inaccurate setup paths, flags, prerequisites or expected behaviour based on observations. Repeat only checks affected by those corrections.
11. Compare the evidence to the [Phase 1 acceptance criteria](../../ROADMAP.md#phase-1-local-inference). Update phase status only after successful CPU inference, reproducible instructions, educational explanations, baseline observations, troubleshooting and limitations are documented. Phase 2 isolation remains separate.

From the checkout root, these are the commands for later Phase 1B execution:

```powershell
.\scripts\Get-HardwareInfo.ps1
.\scripts\Install-Runtime.ps1
.\scripts\Install-Model.ps1
.\scripts\Start-Inference.ps1 -Prompt 'What is the capital of France? Answer in one sentence.'
.\scripts\Start-Inference.ps1 -Prompt 'List exactly three colours, one per line, with no explanation.'
.\scripts\Start-Inference.ps1 -Prompt 'Explain the difference between training and inference in two sentences.'
```

Record the actual run date and evidence here during the authorised validation session. There are no Phase 1B results yet.
