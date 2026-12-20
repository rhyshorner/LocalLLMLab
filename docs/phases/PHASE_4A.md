# Phase 4A: hardware and execution environment inventory

Implemented and verified on 2026-12-20 after owner acceptance of Phase 3. [ROADMAP.md](../../ROADMAP.md) owns status; [ARCHITECTURE.md](../ARCHITECTURE.md) owns boundaries. The implementation adds no dependency, production project, native inference request, installation or system configuration change.

## Contracts and discovery

Core defines immutable CPU, memory, graphics and selected-storage inventory values. Application exposes `IHardwareInventory`, bounded `HardwareDiscoveryRequest` and `HardwareInventorySnapshot`, reusing `ExecutionEnvironmentSnapshot` for .NET/OS/process information. Infrastructure implements `WindowsHardwareInventory` with local Windows/.NET APIs. Discovery is explicit, requires no elevation and is not invoked per generation. Snapshots can be retained by future onboarding/records without introducing another environment representation or automatically modifying existing records. The reused lightweight environment's hardware-discovery flag still describes that lightweight view; actual inventory availability is carried by the inventory components/fields.

Every field has source, scope, UTC collection timestamp and availability/issue metadata. Numeric units distinguish counts, bytes and flags. Configuration and dynamic availability are distinct; collection occurs over a timestamped interval, not one atomic system instant. Missing, unsupported, unverified, malformed and failed values remain nullable with fixed classifications; they never become zero. Collections are snapshotted/read-only. Root paths are private properties; ordinary formatting excludes them. No machine/user names, serial numbers, MAC addresses, volume labels or persistent device identifiers are retained. API structure fields unrelated to the requested aggregate data are not exposed or retained.

- **CPU:** read only manufacturer/model from the primary processor registry key; physical cores and OS-visible logical processors come from bounded native topology records, not division of logical counts. Primary-group affinity and system/process group counts are separate. CPUID-advertised SSE2, SSE4.2, AVX, AVX2, FMA, BMI2 and AVX-512F flags are separate from .NET intrinsic availability. CPUID describes the executing processor's exposed capabilities and can reflect hypervisor masking; it is not certification of every installed socket/disabled core. [Windows processor relationships](https://learn.microsoft.com/en-us/windows/win32/api/winnt/ns-winnt-processor_relationship) define the topology/group masks used.
- **Process limits:** the reused `Environment.ProcessorCount` is .NET's process-available logical count, which can reflect affinity/quota limits and is fixed at runtime startup. The current primary-group affinity count is not an all-group quota measurement; a successful zero mask is left unverified rather than reported as zero CPUs. Exact job CPU quota remains unverified. Features, configured threads and processor model strings are not measured inference performance. [Microsoft documents the processor-count limitations](https://learn.microsoft.com/en-us/dotnet/api/system.environment.processorcount?view=net-10.0).
- **Memory:** installed RAM comes from firmware-reported `GetPhysicallyInstalledSystemMemory` converted from KiB to bytes; OS-visible/available physical bytes use `GlobalMemoryStatusEx`. System committed bytes and current commit limit use checked page-count conversions from `GetPerformanceInfo`. Available memory is dynamic; commit is not resident physical memory, free memory or a safely allocatable model budget. See [installed versus OS-visible memory](https://learn.microsoft.com/en-us/windows/win32/api/sysinfoapi/nf-sysinfoapi-getphysicallyinstalledsystemmemory) and [native performance units](https://learn.microsoft.com/en-us/windows/win32/api/psapi/ns-psapi-performance_information).
- **Graphics:** DXGI enumerates adapter descriptions, vendor names where known, dedicated video/system bytes, shared-system maximum and the reliable software-adapter flag. Physical integrated/discrete classification remains unverified because this descriptor does not establish it. Shared-system memory is a reported maximum, not current free VRAM. Repeated adapter descriptions are preserved rather than incorrectly deduplicated into presumed physical devices. Detection does not establish CUDA/Vulkan/DirectML availability; backend availability is unverified and approved inference remains CPU-only. [DXGI descriptor semantics](https://learn.microsoft.com/en-us/windows/win32/api/dxgi/ns-dxgi-dxgi_adapter_desc1) govern the returned memory fields.
- **Storage:** inspect at most eight explicitly supplied existing roots. Reuse accepted absolute/existence/ancestor-reparse validation; reject UNC/device/relative/alternate-stream/normalisation-alias paths and unsupported drive types. Eligible classes include local fixed, removable and RAM disks; class alone does not establish suitability. Report filesystem, caller-visible total and available capacity from local volume APIs, with quota effects possible. No recursive discovery, drive listing, file creation, write test or delete occurs. Read success does not verify write permission, model suitability or sustained throughput. Access/path failures remain explicit.

The Phase 1 script's CPU/model/count and OS/memory concepts are retained, with native APIs avoiding a production CIM dependency. Its historical `InstalledRAMGiB` field used `Win32_ComputerSystem.TotalPhysicalMemory`; the new contract explicitly separates firmware-installed, OS-visible and dynamically available values rather than treating that label as proof of all three.

## Bounded execution and limitations

Requests require a positive timer-compatible deadline and at most eight bounded root strings. Topology buffers are capped at 1 MiB with two attempts; graphics enumeration is capped at 16 adapters; metadata strings and feature collections are bounded. Individual query/provider failures do not suppress other useful components. Caller cancellation throws `OperationCanceledException`; elapsed discovery deadlines return partial snapshots with timed-out observations. Raw exception details and paths are not diagnostic output.

Synchronous Windows/driver calls cannot safely be forcibly interrupted on a managed thread. The service bounds the caller's await and retains one in-flight slot per component/root index until its native call actually returns (at most eleven such workers per host process). Late results are discarded, native resources are released by their worker's `finally`, and subsequent requests report busy for an occupied slot instead of starting unlimited workers. Tests cover this behaviour. This is not a hard deadline on a faulty OS/driver itself; strict killable provider isolation would be separate work. No child process, polling loop, background monitoring service, telemetry or remote hardware reporting is created.

Discovery is scoped to Windows 64-bit APIs and the approved Windows x64 process environment. Unsupported platforms return useful managed environment information with unsupported components rather than fabricated hardware. Multi-socket/multi-group, virtualised, external/removable and other Windows-version combinations are not comprehensively validated. No hardware recommendation, compatibility guarantee, memory budget, GPU inference or additional backend is inferred.

## Use

```csharp
IHardwareInventory inventory = new WindowsHardwareInventory();
var snapshot = await inventory.DiscoverAsync(
    new HardwareDiscoveryRequest(new[] { artifactRoot }, TimeSpan.FromSeconds(5)), cancellationToken);
var available = snapshot.Memory.Value?.AvailablePhysicalBytes;
// Check available.Evidence.Availability and timestamp before consuming available.Value.
```

Use an empty root collection when storage discovery is not requested. Future record/history code may explicitly retain the immutable snapshot with its original timestamps; discovery does not persist or attach one to every execution. The existing inference and connectivity policy remain unchanged.

## Verification and real observations

```powershell
dotnet restore LocalLLMLab.slnx --configfile tests/LocalLLMLab.HardwareChecks/NuGet.Config
dotnet build LocalLLMLab.slnx --no-restore -m:1
dotnet run --project tests/LocalLLMLab.HardwareChecks --no-build --no-restore -- . --host
dotnet run --project tests/LocalLLMLab.InferenceChecks --no-build --no-restore
```

The solution build passed with **zero warnings/errors**. The hardware runner passed **29 synthetic assertions** and **12 host assertions**, **41 total**; a final fixture-only check after tightening unavailable-query handling passed the same 29 synthetic assertions. The existing **118 contract/dependency assertions** passed. Synthetic cases cover immutable collections and roots, explicit units/sources, missing versus zero, malformed topology/counts, hardware versus process features, memory meanings, GPU/backend distinction, removable storage/no write claim, partial provider failure, cancellation, bounded waits and retained/released worker slots. No inference, previous native suite or benchmark was run.

The real smoke ran as an ordinary user. Native OS cross-checks independently matched topology logical count with `GetActiveProcessorCount` and OS-visible physical bytes with `GetPerformanceInfo`, separately from the production topology/physical-status sources. The legacy CIM comparison was access-denied on this host; it supplied no verified values and is not a production dependency. Verification fell back to those independent existing Windows APIs without elevation or policy changes.

Observed development-host snapshot (dynamic values are from the recorded smoke interval):

| Observation | Actual result |
|---|---|
| OS/kernel version and architecture | `Microsoft Windows 10.0.26300`, version/build `10.0.26300.0`; x64 OS and process. This is the API version string, not a marketing-edition inference. |
| Framework | `.NET 10.0.11` |
| CPU | `Intel(R) Core(TM) 5 210H`, registry vendor `GenuineIntel`; 8 OS-visible physical cores / 12 logical processors |
| Process availability | 12 .NET-available logical processors; primary-group affinity count 12; system/process groups 1 / 1 |
| Instruction features | SSE2, SSE4.2, AVX, AVX2, FMA, BMI2 advertised and process-available; AVX-512F reported false in both views |
| Installed / OS-visible physical RAM | 34,359,738,368 bytes (32 GiB) / 33,943,740,416 bytes (31.61 GiB) |
| Available physical RAM | 15,686,537,216 bytes (14.61 GiB), dynamic |
| System commit / commit limit | 23,732,953,088 / 37,970,272,256 bytes, dynamic |
| Intel graphics entries | Two returned `Intel(R) Graphics` descriptions; each reports 134,217,728 dedicated video bytes. No unique-physical-device count is inferred. |
| NVIDIA adapter | `NVIDIA GeForce RTX 4050 Laptop GPU`; 6,207,569,920 reported dedicated video bytes (5.78 GiB) |
| Software graphics entry | `Microsoft Basic Render Driver`, explicitly software, zero reported dedicated video bytes |
| Shared-system graphics maximum | Each returned descriptor reports 16,971,870,208 bytes; not a free-memory measurement or additional independent RAM pool |
| Selected artifact volume | Local fixed / NTFS; 510,362,193,920 caller-visible total bytes; 61,663,358,976 caller-available bytes; write access unverified |

The host smoke completed in 43.9 ms in that run; this is a bounded smoke observation, not an inference performance benchmark or latency guarantee. Discovery wrote no files and created no native processes or session credentials. Existing Phase 3 working changes were preserved. No runtime version, firewall, execution policy, GPU driver or system setting was changed.

No material blocker remains at Phase 4A. Full hardware discovery is now reusable on explicit request, while suitability/memory estimation, model catalogues, provisioning, GPU execution, persistent monitoring and UI integration remain deferred.
