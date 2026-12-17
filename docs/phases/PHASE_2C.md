# Phase 2C: process ownership, lifecycle and containment

**Phase 2C outcome:** the owner accepted Phase 2C.1 and the implemented [Phase 2C.2](#phase-2c2-production-lifecycle-foundation). Phase 2C is complete within its approved scope. Subsequent endpoint/connectivity work is recorded separately in [Phase 2D](PHASE_2D.md); references below to then-future work describe these historical checkpoints. Earlier observations and implementation requirements are preserved.

## Phase 2C.1 outcome

Windows ownership/containment feasibility is complete and ready for owner review. [ROADMAP.md](../../ROADMAP.md) owns status; the remainder of Phase 2C and Phase 2D are not implemented. Existing pending Phase 2B documentation was preserved, and the owner has accepted Phase 2B. No inference runtime was launched or provisioned for this work.

Select an unnamed, non-inheritable Windows Job Object with JOB_OBJECT_LIMIT_KILL_ON_JOB_CLOSE and no breakaway permission. Create the managed child using STARTUPINFOEX / PROC_THREAD_ATTRIBUTE_JOB_LIST so assignment occurs during CreateProcess, initially suspended; confirm owned membership before ResumeThread. Retain exact native process/thread/job handles and bound every wait. Creation/configuration/assignment failure must not resume an uncontained process. [ADR-012](../adr/ADR-012.md#windows-owned-process-mechanism-phase-2c1) records the architectural refinement; [SECURITY.md](../../SECURITY.md#windows-process-ownership-and-containment) owns the requirements.

## Existing infrastructure and alternatives

Phase 1 provisioning already validates paths, stages the PowerShell 5.1 compiler under ASCII-only ignored storage and restores temporary environment/working-directory changes. The new fixture reuses those helpers. Phase 1 CLI execution is synchronous; Phase 2B temporary probes retain exact Process instances and clean up in finally. Those mechanisms supply useful argument/path/ownership controls but cannot guarantee descendant cleanup when the owner is abruptly terminated.

Process-name/port termination and PID-only rescans are unsuitable ownership mechanisms. Starting a running child and assigning it afterward permits child execution before containment. Suspended creation followed by a separate assignment avoids early execution but leaves an owner-death gap before assignment. Atomic job-list assignment avoids that gap without a broker, service or extra production process. Unsupported/incompatible assignment must fail closed; silently launching uncontained is not an alternative.

## Targeted execution evidence

Executed on the previously inventoried home Windows 11 x64 laptop using Windows PowerShell 5.1 and its existing .NET Framework compiler. The controller asserted 64-bit execution and a non-administrator token. It was already in an enclosing host job; the nested child jobs worked in that environment. This is not compatibility evidence for every debugger, CI host or supported Windows build.

Reproducible disposable harness: [Test-ProcessContainment.ps1](../../tests/Test-ProcessContainment.ps1), with [JobContainmentProbe.cs](../../tests/fixtures/JobContainmentProbe.cs). It compiles only synthetic code, uses hidden windows/no shell, and never launches llama-server or contacts a network. Workers have a 15-second self-bound; owner waits, membership observation and exit waits are bounded; the PowerShell controller wait is 45 seconds. Scenario selection permits rerunning only failed/unfinished cases.

Exact process witnesses use held handles and recorded creation timestamps, not names. Job accounting identifies associated helpers; names are diagnostic labels only. An unrelated synthetic sentinel runs outside the test-owned job, is checked after each successful scenario and is then stopped deliberately through its own handle/cooperative signal.

| Scenario | Measured result |
|---|---|
| Exact membership | Root and spawned worker both confirmed in the selected job before owner readiness; the root was associated while suspended |
| Normal shutdown | Synthetic stop signal propagated from root to worker; both exited 0 within the deadline |
| Forced termination | TerminateJobObject terminated root/worker with requested exit code 73 and all observed job members exited |
| Last-handle close | Closing the sole owner job handle terminated running root, descendant and associated helpers |
| Unexpected owner death | Controller killed the exact synthetic owner; OS handle closure terminated its owned tree and helpers |
| Owner death before resume | Owner was killed after atomic job association but before ResumeThread; suspended root exited without writing its execution marker |
| Assignment failure | Invalid job handle produced Win32 error 6; no root execution marker or surviving child |
| Resource configuration | CPU hard-cap and process/job commit-memory values set/read back; an additional synthetic worker was rejected with Win32 1816 under the two-worker limit |
| Unrelated-process preservation | Same sentinel identity stayed alive across job operations; final sentinel shutdown succeeded normally |

Five lifecycle scenarios passed in the run created at `2026-12-15T03:55:39.2603505Z` (suffix `e0991b0d3c7e4fe6b03b7694191dc008`). That run subsequently failed a resource-fixture expectation and is not represented as a full-suite pass. The resource and invalid-assignment cases passed separately in the run created at `03:57:13.1131548Z` (suffix `69a2a3e3591540a9bd758822e2faa481`). Only these unfinished cases were rerun; the native launch/containment functions used by the successful lifecycle cases were unchanged.

Recorded owner/root/worker PIDs: normal `19308/23224/4828`; force `17548/17580/24628`; last close `24388/22276/25348`; owner death `26328/7224/22520`; suspended owner death `19624/24620/no worker`; resources `132/17788/25848`. Process handles and creation timestamps, not these historical PID numbers, established identity. Exit code 0 after job closure is not evidence of graceful shutdown: root normal-completion markers were absent in close/crash/suspended-crash scenarios.

## Resource capabilities and limits

Fixture-only settings were CPU rate 2000 with ENABLE|HARD_CAP (20% of the documented system scheduling budget), 128 MiB per-process commit, 256 MiB job commit and ActiveProcessLimit=2. These demonstrate API feasibility and are **not production thresholds**. The synthetic workloads slept or performed tiny bounded file/process operations; no CPU saturation or memory-exhaustion test occurred.

CPU and memory settings were accepted and queried back. Their loaded-workload enforcement, timing precision, suitable llama-server budgets and limit-exceeded recovery were not measured. Commit limits concern committed virtual memory, not a promise to cap all physical RAM, model-file mappings or disk use. A CPU rate cap differs from CPU-thread configuration, wall-clock deadlines and cumulative CPU-time limits. Runtime context/threads/output settings are separate controls.

This Windows configuration associated conhost helpers with the job: two workers produced four accounting members, all included in cleanup verification. A fixture assumption that job membership must equal two initially failed. A four-worker configured limit allowed another worker, so using helper-inclusive accounting as the worker admission budget was incorrect. With the configured two-worker limit, a third worker was actually rejected (1816). Do not infer that an active-process limit excludes every possible helper from job accounting or universally fixes the total number of job-member PIDs; exact production semantics/budgets still need real-launch validation. Readback alone is not enforcement evidence.

The Phase 2B finding is unchanged: startup --predict 16 is not a global generation ceiling. Every future managed generation needs a validated positive request limit; jobs do not replace request bounds, application admission/backpressure or generation cancellation.

## Remaining production requirements

- Implement the selected native lifecycle inside Infrastructure when authorised, using deterministic/SafeHandle ownership, explicit executable/structured arguments, controlled working directory/environment and restricted standard-I/O handle inheritance. Never pass the job handle to the child or create unnecessary duplicates that prevent last-handle closure.
- Apply required job configuration and atomic assignment before execution; verify membership/creation identity, resume only on success and handle every partial-create/resume/configuration failure with bounded exact-handle cleanup. The invalid-handle test does not exhaust every possible policy/API failure.
- Use a bounded runtime-appropriate graceful-stop attempt, then terminate the owned job and verify quiescence. Synthetic cooperative files are not a validated llama-server shutdown protocol. Keep the job handle alive for supervision; kill-on-close provides the unexpected-owner-exit backstop.
- Validate the real pinned executable, descendants, inherited job restrictions, redirected I/O and actual model resource behaviour during later authorised lifecycle integration; do not repeat Phase 2B endpoint tests without a changed boundary justifying them.
- Select resource budgets from hardware/model/workload evidence. Evaluate user-visible failure/recovery and notifications when implementing limits. No hard CPU/memory/disk threshold, new privilege, firewall rule, service or gateway is selected here.

This is lifetime containment, not a file/network security sandbox. Malicious administrators, compromised OS and sophisticated same-user malware remain outside the promised boundary. Job-handle leaks, intentional handle duplication and incompatible enclosing jobs require explicit failure handling; ordinary child creation and the tested nested-job environment do not prove resistance to every possible escape path.

## Fixture corrections, cleanup and evidence

Initial failed runs exposed incorrect fixture assumptions about helper counts and resource admission. They were diagnosed using only job-owned member identities; production code, pinned artifacts and accepted Phase 1/2B evidence were not changed. Every recorded controller cleanup reports all held process witnesses exited. The successful lifecycle tests also waited for every observed job member, including console helpers, and both final evidence sets retain unrelated-process checks. No name-based termination occurred.

Raw text evidence is retained beneath ignored `results/phase2c1-validation/`, including the failed diagnostics and two complementary successful scenario sets. The task's generated compiler/executable staging directories are removed after preserving those records. No synthetic executable, model weights, runtime binary or generated results are tracked by Git. Source fixtures remain reviewable; no production adapter, permanent containment, Phase 2D integration or system setting change was introduced.

## Primary API references

Reviewed for this evaluation: Microsoft's [Job Objects](https://learn.microsoft.com/en-us/windows/win32/procthread/job-objects) documents descendant association and last-handle lifetime control; [UpdateProcThreadAttribute](https://learn.microsoft.com/en-us/windows/win32/api/processthreadsapi/nf-processthreadsapi-updateprocthreadattribute) documents the job-list creation attribute (Windows 10 and later). These support the selected API path, not universal deployment compatibility.

Resource semantics: [basic limits](https://learn.microsoft.com/en-us/windows/win32/api/winnt/ns-winnt-jobobject_basic_limit_information), [extended commit limits](https://learn.microsoft.com/en-us/windows/win32/api/winnt/ns-winnt-jobobject_extended_limit_information) and [CPU rate control](https://learn.microsoft.com/en-us/windows/win32/api/winnt/ns-winnt-jobobject_cpu_rate_control_information). Actual measured observations and unverified enforcement cases are distinguished above; no external example replaces local evidence.

## Phase 2C.2: production lifecycle foundation

Implemented against `854a270`, using the owner-accepted 2C.1 mechanism rather than reevaluating it. Two production projects are introduced: Application for [narrow contracts](../../src/LocalLLMLab.Application/Processes/ProcessContracts.cs), and Infrastructure for [Windows lifecycle ownership](../../src/LocalLLMLab.Infrastructure/Processes/WindowsProcessLauncher.cs) and [native interop](../../src/LocalLLMLab.Infrastructure/Processes/WindowsNative.cs). Core/Desktop and inference-specific services are not scaffolded. This is the authorised minimal prerequisite structure, not completion of Phase 3 inference integration.

### API, identity and lifetime semantics

`IProcessLauncher.StartAsync` accepts an explicit local executable, expected SHA-256, structured arguments, existing working directory, complete child environment and optional resource controls. Mutable input collections are snapshotted. Local paths reject reparse ancestors, alternate streams and network/device paths; Windows argument quoting preserves empty strings, quotes, backslashes, newlines and Unicode without a shell. Environment inheritance is replaced, with explicit SystemRoot required. Dependency trust and runtime-specific argument/model validation remain the caller's responsibility.

The executable's SHA-256 is verified against the caller's trusted artifact identity while a read-only stream denies file write/delete/replacement. That stream remains owned until disposal. Hash agreement is not publisher authenticity or safety. Existing controlled-directory assumptions still matter: ancestor replacement races and untrusted same-user mutation are not a hardened filesystem sandbox.

Infrastructure creates an unnamed, non-inheritable kill-on-close job, applies/queries requested limits, and attaches it through the startup job-list attribute during suspended creation. Membership is checked before resume. All native handles use SafeHandle, a .NET wrapper that releases an owned Windows handle exactly once; partial initialization has bounded job cleanup and deterministic release. Failed identity/configuration/creation/assignment/resume or pre-resume cancellation never returns an uncontained running process. There is no uncontained fallback.

`IOwnedProcess` exposes its native-created ID, root exit observation, bounded shutdown and asynchronous disposal. Root exit observation holds a separate native reference until the root exits, preventing concurrent disposal from closing its handle underneath a waiter. Shutdown observes the **whole job**, including descendants/helpers, rather than assuming root exit means quiescence.

- Cancelling `WaitForExitAsync` cancels observation only; the owner must still dispose/shut down.
- The caller may first send a validated runtime-specific graceful-stop signal. Shutdown itself only waits a finite grace period; it does not invent a protocol, send arbitrary signals or target windows/process names.
- If the job remains active, shutdown terminates that exact job and waits a bounded interval for quiescence. Shutdown cancellation expedites this forced cleanup, then reports cancellation; it cannot abandon the owned tree.
- Concurrent shutdown/disposal shares one termination task. Disposal expedites a pending grace period, closes job/process/executable resources and reports cleanup failures. Default disposal cleanup waits at most five seconds for job termination; configurable supervisory timeouts are distinct from OS resource budgets.
- Failures expose sanitised operation stage/native error code; a secondary cleanup failure can retain the preceding stage. Arguments, environment, paths, raw child output and inner exception content are not ordinary lifecycle diagnostic messages. Native CloseHandle failure is reported if observed; deliberately invalidating owned handles or inducing OS close failures was not necessary to verify normal release.

The foundation deliberately does not redirect/capture native stdout/stderr or implement a llama-server HTTP adapter. Native execution inherits no handles; restricted pipe inheritance, if needed, belongs to later adapter work. It does not automatically kill a process merely because an exit waiter times out; shutdown/disposal is the explicit ownership boundary. Caller startup timeouts use cancellation tokens. Windows native calls remain synchronous OS operations, not a promise of real-time cancellation of a compromised/hung kernel.

Example caller pattern, using an already trusted digest and private arguments/environment:

```csharp
await using IOwnedProcess child = await launcher.StartAsync(
    new(executablePath, recordedSha256, arguments, workingDirectory, explicitEnvironment),
    startupCancellation);
// Use the owned service; any generation request must include a finite positive output limit.
await child.ShutdownAsync(new(TimeSpan.Zero, TimeSpan.FromSeconds(5)), shutdownCancellation);
```

### Focused changed-boundary verification

The package-free [LifecycleChecks runner](../../tests/LocalLLMLab.LifecycleChecks/Program.cs) references the real production projects and links the existing Phase 2C.1 synthetic worker source. No old regression suite or Phase 2B capability matrix was repeated. Installed SDK `10.0.400` built all three projects for .NET 10, with no package source/dependency installation. The initial sandbox denied compiler DLL output; the authorised host build/checks ran as an ordinary non-administrator user. Final build: **0 warnings, 0 errors**.

| Boundary | Automated result |
|---|---|
| Verified startup and data handling | Actual contained child preserved representative structured arguments, observed the requested working directory and explicit environment, and did not inherit a private parent sentinel |
| Identity/create/configuration rejection | Wrong digest, invalid resource values and a hashed non-executable fixture rejected before returning a process; actual native create/invalid-job failures were classified without leaking input |
| Assignment, partial initialization and resume | Internal test-only fault points exercised invalid job assignment and post-create/pre-resume/resume-error cleanup. Held process witnesses exited; no worker execution marker was written. Resume failure was injected, not an artificially corrupted live OS handle |
| Cancellation | Cancellation after suspended creation prevented execution; exit-wait cancellation retained ownership; cancelled shutdown still terminated the owned job |
| Normal/forced tree shutdown | Cooperative synthetic root/leaf shutdown returned naturally without force; forced shutdown reaped descendants. Unrelated sentinel remained alive throughout the job operations |
| Concurrent shutdown/disposal | Multiple disposal calls expedited a pending grace period, shared shutdown and left no live descendant or use-after-close failure |
| Unexpected owner death | Actual production-created job reaped root/leaf after exact owner termination; owner death before resume also reaped the suspended child without user-code execution |
| Configured resources | Production resource setup/readback succeeded with fixture-only process-count, CPU and commit controls; extra worker admission was rejected. No CPU/memory exhaustion or model-load limit test |
| Resource release | Disposable executable copy denied writing while owned, then could be renamed and exclusively opened after disposal. Warmed verification-process handle count was 292 before/after another full contained lifecycle, without forced GC |

The initial cold release sample grew from 232 to 292 process handles as framework/crypto/thread-pool resources loaded; it was not labelled a native leak or proof of release. A separate warmed observation isolated per-lifecycle retention and stayed at 292. Only the unfinished release check and added working-directory assertion were subsequently rerun; prior successful lifecycle/runtime evidence was reused. The final build also covers an additive preceding-stage diagnostic field, without changing the native lifecycle mechanism.

### Pinned loaded-runtime smoke

The new component launched the verified b12858 server (executable digest from accepted Phase 2B evidence) with the existing local starter GGUF, explicit 127.0.0.1, CPU-only execution, one slot, context 1024, two CPU threads, native offline mode and the previously validated conservative flags. Artifact provisioning and old capability requests were not repeated. A fresh random key was supplied through a current-user-restricted temporary key file, never a command-line key or inherited environment value.

The owned runtime reached readiness and authenticated GET /props returned the configured single slot. A listener sample showed only IPv4 loopback for its dedicated port. This combines exact native process/job ownership and a private authenticated operation; health alone was not used to establish service identity. Recorded smoke PID `13664`, port `65102` on 2026-12-16. No generation, probability, timing or streaming benchmark was repeated.

No graceful runtime shutdown protocol was assumed or established. After a 100 ms exit-observation grace period, the approved forced-job fallback terminated the server within its five-second bound; the listener disappeared. The session file was removed in finally, including on disposal failure paths. This demonstrates loaded-runtime compatibility and bounded fallback, not graceful model-state preservation or Phase 2D endpoint acceptance.

### Resource scope and remaining limits

Resource controls have no production defaults beyond mandatory job containment. Optional active-process/commit values must be positive, a requested per-process commit limit may not exceed a simultaneously requested job limit, and CPU hard-cap rates must be 1–10000 hundredths of a percent. Explicitly requested unsupported/failed controls reject launch rather than silently running without them. Fixture budgets are not product recommendations.

Runtime settings, supervisory grace/cancellation/deadlines and optional OS controls remain distinct. Startup --predict 16 is still not a global output ceiling; future inference requests must validate and supply their own finite bounds. Production model budgets, queue admission/backpressure, loaded-model CPU/memory enforcement, exhaustive native failure injection and graceful-runtime signalling remain deferred. Ordinary Windows job inheritance does not make this a file/network sandbox or protect against malicious administrators/same-user malware.

### Reproduction, evidence and cleanup

From an ordinary Windows x64 shell with a supported installed .NET 10 SDK and the already provisioned pinned artifacts:

```powershell
$env:DOTNET_CLI_TELEMETRY_OPTOUT = '1'
$env:DOTNET_CLI_WORKLOAD_UPDATE_NOTIFY_DISABLE = 'true'
$env:DOTNET_ADD_GLOBAL_TOOLS_TO_PATH = 'false'
$env:DOTNET_CLI_HOME = Join-Path $PWD 'temp/dotnet-home'
$env:NUGET_PACKAGES = Join-Path $PWD 'cache/nuget'
dotnet restore tests/LocalLLMLab.LifecycleChecks/LocalLLMLab.LifecycleChecks.csproj --configfile tests/LocalLLMLab.LifecycleChecks/NuGet.Config -p:NuGetAudit=false
dotnet build tests/LocalLLMLab.LifecycleChecks/LocalLLMLab.LifecycleChecks.csproj --no-restore
& .\tests\LocalLLMLab.LifecycleChecks\bin\Debug\net10.0-windows\LocalLLMLab.LifecycleChecks.exe $PWD.Path
```

The verification runner has no NuGet packages; the explicit source-clearing config is scoped to it and does not establish policy for future dependencies. `--release-only` and `--arguments-only` allow focused follow-up checks. Missing SDK/reference packs/artifacts fail rather than authorising downloads. This is a future reproduction procedure, not a request to rerun completed evidence.

Ignored `results/phase2c2-validation/` holds timestamped pass records and retained non-sensitive synthetic observations. The primary pass record is `results-20261216T043726420.txt`; the warmed release record is `results-20261216T044024302.txt`. No raw credentials or acquired binaries are tracked. Test-created staging/copies are removed after retaining evidence; compiled bin/obj outputs remain ignored build outputs. All observed owned processes/descendants and the unrelated test sentinel exited, job quiescence was checked, and no smoke listener or session key remained. No firewall, execution policy, runtime version, dependency installation or persistent service change occurred.

Phase 2C exit is satisfied for the approved lifecycle foundation: reusable production ownership is implemented, changed failure/resource boundaries are verified, the pinned loaded runtime works under containment, shutdown/cleanup is bounded and material limits are explicit. Stop for owner review. The full inference adapter and Phase 2D endpoint/connectivity integration are not started.
