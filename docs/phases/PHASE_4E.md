# Phase 4E: explicit provisioning and managed artifact storage

Implemented and verified 2026-12-21 under combined authorisation to complete Phase 4. [ROADMAP.md](../../ROADMAP.md) owns status; this document owns provisioning evidence and the integrated exit review. No live external acquisition or native process launch occurred.

## Service and workflow

Application exposes immutable provisioning package, stage/progress, structured failure/recovery, verified artifact and root-status contracts through `IArtifactProvisioner`. Infrastructure `ProvisioningManifest.LoadAsync` reads the existing `config/artifacts.json`, reuses catalogue validation and binds packages to its pinned model and assessed b12858 runtime. No second manifest, source discovery, database or background downloader exists. Runtime revision/URL/package digest are explicitly restricted to the assessed package; destinations remain under the manifest's downloads/runtimes/models layout. Configuration changes require reviewed metadata rather than silent remote resolution.

```csharp
var packages = await ProvisioningManifest.LoadAsync(manifestPath, cancellationToken);
using var policy = new ConnectivityPolicy();
using var transfer = new ApprovedExternalTransfer(policy);
IArtifactProvisioner provisioner = new ArtifactProvisioner(transfer);
var storage = await provisioner.InspectRootAsync(selectedRoot, cancellationToken);
// A no-approval call reuses verified local bytes, or reports ApprovalRequired if missing.
var local = await provisioner.ProvisionAsync(packages[1], selectedRoot,
    TimeSpan.FromSeconds(30), token: cancellationToken);
// Only after an explicit user action approving the displayed package URL, size and destination:
var approval = policy.ApproveExternalRequest(packages[1].Source,
    ExternalRequestPurpose.ArtifactAcquisition);
var acquired = await provisioner.ProvisionAsync(packages[1], selectedRoot,
    TimeSpan.FromMinutes(10), approval, progress: progress, token: cancellationToken);
```

Check outcomes before using identities; the example approval is not an automatic missing-file fallback. Public packages expose exact expected size, source and relative destination so future onboarding can display acquisition information. The selected root is explicit and already exists. `InspectRootAsync` reports locality/filesystem/free-space availability without claiming write access. Actual provisioning can return access-denied, unavailable, insufficient-space or busy outcomes. A missing offline artifact remains missing; existing verified files can be reused with no network approval. `explicitlySelectedLocalSource` authorises copying that selected file into managed storage through the same staging/integrity boundary. External references are never automatically copied.

Supported roots use eligible local fixed/removable/RAM storage and NTFS, ReFS or exFAT. Windows lexical/ancestor reparse checks are reused. UNC/device/ADS/root-drive/escaping/trailing-alias paths are rejected; spaces and valid Unicode work. No unexpected storage fallback, persistent environment change or elevation is used. Selected roots can contain legacy Phase 1 layout:

- `downloads/`: verified runtime archive at the manifest destination.
- `models/`: verified model at the manifest destination.
- `runtimes/`: extracted runtime directory at the manifest destination.
- `temp/provisioning/<operation GUID>/`: invocation-owned partial data and extraction staging.

An empty `.provisioning.lock` file coordinates cooperating writers per root, including separate instances/processes; it is intentionally retained and Git-ignored. The lock is not proof against hostile same-user filesystem modification. Managed designation does not grant deletion authority. No installed-artifact deletion, eviction or broad stale-directory cleanup is provided. Existing `LocalModelReferences.ReferenceManagedAsync` associates provisioned model bytes with the catalogue; removing either managed or external references still only forgets metadata.

## Transfer, verification and publication

Missing artifacts require an exact-URL `ArtifactAcquisition` approval or an explicitly selected local source. `ApprovedExternalTransfer` is reused unchanged: HTTPS, no proxy/cookies/redirect following, bounded bytes, finite deadline, cancellation and offline revocation. Approval for an update check or another URL cannot acquire a package. Offline transitions cancel active application-managed transfers and invalidate stale approvals; returning online never resumes work. This remains application policy, not OS network isolation.

Transfers/copies use owned staging with create-new files and progress by bytes. SHA-256 is incremental and exact size/digest must agree before a same-root file move publishes without replacement. A conflicting target is preserved. Previously existing targets are read-pinned and reverified before reuse. Disk-space checks use actual free space and conservative runtime extraction allowance, not proof that space cannot change during an operation. Cancellation/deadlines cover transfer, hashing, local copying and extraction. Synchronous filesystem calls remain cooperatively bounded rather than forcibly interruptible.

Runtime archives are hash-verified and held read-pinned. Extraction validates **at most 512 entries**, **128 MiB per entry**, **512 MiB total**, path containment, case-insensitive duplicates, file/directory conflicts, unsupported Unix file types/symlinks, reparse attributes, absolute/traversal/ADS paths, reserved Windows names and trailing aliases. Both root `llama-cli.exe` and `llama-server.exe` are required. Extraction streams with checked byte counts into a GUID staging directory, then compares every file to the archive before a no-overwrite directory move. Existing runtime reuse likewise compares executable and dependency contents to the verified archive, rejects unexpected files and does not trust the legacy marker as identity proof. Installed-tree walks are limited to **1,024 entries and 32 levels**, checking each directory before descending.

New installations retain the `.archive-sha256` marker expected by the legacy PowerShell installer. The marker is not executable verification evidence. Package consumers and scripts retain the same manifest/layout. The returned server identity plugs into existing `RuntimeIdentity`; models plug into existing `ModelIdentity` and Phase 4B managed references. Existing inference rehashing/read-pinning and native dependency trust limits are preserved. Integrity still does not authenticate publishers or establish native safety.

Failures leave prior artifacts untouched. A verified cached archive may remain if extraction is cancelled or unsupported; retry is an explicit operation that reverifies it. No partial extraction becomes an installed runtime. Cleanup removes only this invocation's GUID directory after validating its tree. Interrupted-process staging can remain and is never silently swept by later invocations. `CleanupSucceeded=false` is reported if safe cleanup cannot complete; callers must not treat a progress event alone as final success. Ordinary diagnostics use fixed states and suppress paths/raw exceptions; explicit result serialisation is private data.

## Verification and overall Phase 4 exit

```powershell
dotnet restore tests/LocalLLMLab.Phase4Checks --configfile tests/LocalLLMLab.ModelChecks/NuGet.Config
dotnet build LocalLLMLab.slnx --no-restore -m:1
dotnet run --project tests/LocalLLMLab.Phase4Checks --no-build --no-restore -- .
# Explicit existing-artifact integration (performed once):
dotnet run --project tests/LocalLLMLab.Phase4Checks --no-build --no-restore -- . --existing
dotnet run --project tests/LocalLLMLab.ModelChecks --no-build --no-restore -- .
dotnet run --project tests/LocalLLMLab.InferenceChecks --no-build --no-restore
```

The focused final synthetic runner passed **75 assertions**, including resource estimation, scoped synthetic execution validation and provisioning. The earlier integrated run passed **9 additional assertions** over then-current synthetic coverage. Later additions tested limits, script-marker preservation, partial subtotals and scoped validation without changing the reported starter calculations. Shared-boundary regressions passed **356 catalogue/reference assertions** and **118 inference contract/dependency assertions**. Solution builds passed with **zero warnings/errors**. Accepted Phase 1–4C evidence was reused; unrelated suites and native inference benchmarks were not repeated.

Synthetic HTTPS-message-handler fixtures verify success, missing/wrong/stale approval, offline blocking/cancellation, redirect rejection, byte progress, short/digest-mismatched bodies, cancellation, concurrent root access, interrupted copy and retry/reuse. Archive fixtures verify safe install/reuse, traversal/absolute/alias paths, symlinks, duplicate/conflicting entries, entry/extraction limits and modified dependency rejection. Unicode/spaced roots, external-source preservation, no overwrite and owned staging cleanup pass. Unavailable/unsupported roots return structured failures. Actual external acquisition was **not** tested; transport behavior is synthetic. Read-only media, real removable-drive disconnects, disk exhaustion, power loss and a broader filesystem matrix were not physically exercised and are not claimed as measured guarantees.

The actual offline integration used the existing **25,421,298-byte pinned archive**, compared installed runtime members against it, returned the server identity, reused the **491,400,032-byte pinned model**, loaded the catalogue, created a managed reference, discovered selected host resources, inspected GGUF and assessed contexts **1,024 and 4,096**. It translated identities through existing inference contracts without executing native code. Reference removal preserved the model; exclusive runtime reopening confirmed handle release. Actual estimates and suitability are recorded in [Phase 4D](PHASE_4D.md#actual-starter-and-development-host-assessment), avoiding a second copy here.

This satisfies the approved Phase 4 foundation exit: hardware-aware explicit model assessment, catalogue/import ownership, guarded provisioning, GGUF inspection and verified identities form a coherent application-level workflow. Acquisition approval was exercised synthetically; the real workflow required no acquisition. The single starter is sufficient for selection/assessment; no comparative quality ranking is claimed. No demonstration application or desktop UI was introduced.

No material blocker remains. Fixtures owned by the new runner and temporary fetched source files were cleaned; streams and root locks were released. The empty root lock file is retained by design. Existing model-reference regression fixtures remain ignored under their established test convention. No listener, native process, credential, account, telemetry, update check, system change, model download, commit or push occurred. Prior uncommitted 4C changes were preserved. Phase 5, GPU inference, release packaging, persistent model management, live acquisition acceptance, complete memory prediction and independent disconnected Phase 8 acceptance remain deferred.
