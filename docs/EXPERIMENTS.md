# Reproducible experiments

The methodology below guides future experiments and controlled benchmarks; no formal benchmark implementation exists. [ADR-008](adr/ADR-008.md) owns the decision. [Phase 1 evidence](phases/PHASE_1.md#preliminary-inference-evidence) records owner-supplied preliminary inference and resource observations separately from formal benchmarking. Laboratories teach concepts; experiments investigate questions through recorded evidence.

## Record

Record experiment ID/date, purpose, CPU/features/cores/threads, RAM, storage, GPU/VRAM if used, OS build and power settings. Include engine release/commit/build flags, model identity/source revision/SHA-256, quantisation, backend/drivers, context length, threads, batch/cache settings, tokenizer and prompt template.

Retain exact non-sensitive test prompts and token counts, output limit, seed where supported, temperature, top-k/top-p, stop conditions and other effective sampling options. Record invocation/configuration, warm-up, repetitions, concurrency, cache reuse and whether loading is included. Preserve raw results, failures and known limitations. [Phase 3E](phases/PHASE_3E.md) implements schema-v1 immutable in-memory execution records with explicit private-content capture and separate safe diagnostics. Experiment management, export/storage schemas and JSON/CSV export remain future work; no automatic record persistence is implemented.

An experiment may contain multiple runs. Each run records model and runtime identities and hashes, a hardware snapshot, prompt and effective chat template, effective inference/sampling settings, execution status and termination reason, measurements, generated output and evidence provenance. Mark unavailable observations explicitly. Label results Measured, Estimated or Simulated using the [curriculum definitions](LEARNING_PATH.md#evidence-classification), including exported records.

Preserve historical runs; a rerun creates a new record rather than overwriting evidence. Reproducibility does not guarantee deterministic output across environments. Introduce orchestration and persistence incrementally without a speculative plugin framework. SQLite is justified only by an implemented persistence need; exact schemas remain open. Model comparisons run sequentially with one loaded model and one active generation.

Saved experiments and exports may contain sensitive prompts and outputs: saving is explicit and retention/deletion is user-controlled. Exclude that content from diagnostic logs by default; experiment records are separate from diagnostics. Provide configurable local conversation history and temporary conversations under the [privacy requirements](../SECURITY.md#privacy-and-connectivity-policy).

## Metrics

- Time to first token: monotonic elapsed time from the stated client submission boundary to first generated token receipt; identify loading and queue inclusion.
- Prompt processing throughput: processed input tokens divided by measured prefill duration. Prefer engine timings; mark unavailable data rather than deriving it from total time.
- Generation throughput: generated tokens divided by the stated generation interval; state first-token inclusion and counting method.
- Memory: idle and peak process working set with collection method; distinguish committed memory, mapped files and GPU allocations.

Separate cold and warm trials. Use fixed prompts, repeated trials and one-variable changes where feasible. Report trial count and spread, background load, thermal/power conditions and instrumentation overhead. Fixed seeds do not guarantee identical results across builds/backends.

## Foreground process memory monitoring

For a separately authorised future inference run, use a second PowerShell terminal after `llama-cli` starts. This read-only foreground sampler does not launch inference or create a background process. First set `$runDirectory` to the actual existing results directory printed by that run, beneath your selected artifact root. Run only one `llama-cli` instance, or deliberately select its PID (process identifier) instead of using the single-process guard. Monitoring stops when the process exits or after two minutes; Ctrl+C also stops it, but may skip CSV export. This is a reproduction aid, not the owner's exact historical sampling script; no experiment is rerun during reconciliation.

```powershell
$runDirectory = 'D:\LocalLLMLab\results\<actual-run-directory>'
if (-not (Test-Path -LiteralPath $runDirectory -PathType Container)) {
    throw 'Select the existing results directory printed by this inference run.'
}
$targets = @(Get-Process -Name 'llama-cli' -ErrorAction Stop)
if ($targets.Count -ne 1) { throw 'Select exactly one inference process before monitoring.' }
$targetId = $targets[0].Id
$samples = @()
$stopAt = [DateTime]::UtcNow.AddMinutes(2)
while ([DateTime]::UtcNow -lt $stopAt) {
    try { $process = Get-Process -Id $targetId -ErrorAction Stop }
    catch { break }
    $samples += [pscustomobject]@{
        TimestampUtc = [DateTime]::UtcNow.ToString('o')
        ProcessId = $targetId
        WorkingSetMiB = $process.WorkingSet64 / 1MB
        PeakWorkingSetMiB = $process.PeakWorkingSet64 / 1MB
        PrivateMemoryMiB = $process.PrivateMemorySize64 / 1MB
        CumulativeCpuSeconds = $process.CPU
    }
    Start-Sleep -Milliseconds 500
}
$samples | Export-Csv -LiteralPath (Join-Path $runDirectory 'process-memory.csv') -NoTypeInformation -Encoding UTF8 -NoClobber
$samples | Format-Table -AutoSize
```

PowerShell's `1MB` divisor is 1,048,576 bytes, so these columns report MiB. Working set is resident process memory; private memory is private committed memory. Do not add them together. The process-reported peak may include activity before monitoring started, while sampled maxima can miss transient/final allocations. Sampling intervals include collection overhead and are approximate. CPU seconds accumulate across threads, not wall-clock time. File mapping can explain a larger working set than private memory, but these counters do not establish the allocation breakdown or prove the absence of memory leaks. Starting late can miss initial loading entirely.

## Quality is separate

Use task-specific rubrics, reference answers where useful and documented human review. Preserve failures without presenting subjective quality scores as speed measurements. Later RAG needs retrieval/source evaluation as well as answer review. Disclose small samples, prompt bias and hardware-specific limits. Never manufacture measurements.
