# Phase 2C: process ownership, lifecycle and containment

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
