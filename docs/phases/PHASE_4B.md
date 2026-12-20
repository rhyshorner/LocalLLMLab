# Phase 4B: curated model catalogue and local GGUF references

Implemented and verified on 2026-12-20 after owner acceptance of Phase 4A. [ROADMAP.md](../../ROADMAP.md) owns status; [ARCHITECTURE.md](../ARCHITECTURE.md) owns boundaries. No model was downloaded or loaded into an inference runtime.

## Catalogue and provenance

`config/artifacts.json` is the authoritative source. Its additive `catalogue` section has schema version 1 and stable identities/relationships for family, variant, quantised representation and physical artifact. The existing `model` section is referenced rather than duplicating its size, digest, quantisation, URL, pinned revision, licence or relative local destination. Comparisons against the prior manifest confirmed `runtime`, `model`, `inference` and `compatibility_assumptions` are unchanged. No second catalogue file or remote-discovery mechanism was introduced.

The initial catalogue contains exactly one physical artifact: **Qwen2.5-0.5B-Instruct Q4_K_M GGUF**, publisher **Qwen**, **491,400,032 bytes**, SHA-256 **`74a4da8c9fdbcd15bd1f6d01d621410d31c6fc00986f5eb687824e7b93d7a9db`**, pinned revision **`9217f5db79a29953eb74d5343926648285ec7e67`**. Declared licence is **Apache-2.0**; redistribution status is explicitly **Unknown**, without interpreting the licence as packaging authorisation. No other historical candidate is silently promoted into this catalogue.

Core provides immutable `ModelFamily`, `ModelVariant`, `QuantisedModelRepresentation`, `ModelArtifact`, `ModelCatalogue` and `LocalModelReference` contracts. Metadata origins distinguish publisher declarations, application verification, user input, curator declarations and unknown values. Display/educational grouping and purposes are curated; artifact source attributes remain publisher-declared. Architecture, exact parameter count, publisher-declared context and capability declarations remain unknown in this entry. They are not guessed from its name or from configured inference context. Local digest/header/size checks are application-verified observations, while a user label stays user-supplied.

Compatibility metadata links retained Phase 1/3B/3D evidence with its historical Windows x64 CPU/runtime scope. These links are curator declarations of retained evidence, not a compatibility test performed by the loader. `VerifiesCurrentRuntimeCompatibility` is false. Importing/hash-matching an artifact does not upgrade its declared metadata into a current runtime compatibility, safety, authenticity or hardware-suitability guarantee.

`JsonModelCatalogueLoader` reads only an explicitly selected local manifest. It bounds the document to **256 KiB**, depth **16**, catalogue collections to **32 per type**, metadata strings to **2048 characters**, capability lists to **16**, and purpose/limitation/evidence collections to their explicit smaller bounds. It rejects duplicate JSON properties, duplicate identities/digests, dangling or unused relationship entries, inconsistent paths/filenames, invalid sizes/digests, unpinned sources/revisions, conflicting metadata origins and unsupported schema/fields. Missing/null optional metadata is unknown. Schema v1 resolves only the existing `model` manifest source; adding other physical sources/entries requires reviewed metadata and loader/schema work, not a hidden network lookup.

## Local reference operations and ownership

Application exposes `IModelCatalogueLoader` and `ILocalModelReferences`; Infrastructure owns JSON/filesystem/hash implementation. `ImportAsync` takes a selected local file and selected root, optional catalogue expectation/user digest and optional user label. It always creates an **external reference** and leaves the file in place. `ReferenceManagedAsync` resolves a selected catalogue artifact's relative destination beneath an explicit existing dedicated artifact root and marks that already-present file **application-managed**. Neither operation acquires, copies or creates a model. Managed designation does not grant deletion authority.

Both paths reuse the accepted absolute-drive, eligible fixed/removable/RAM storage and ancestor-reparse guards. UNC/device/relative/alternate-stream/trailing-alias paths and selection-root escapes are rejected. Missing/inaccessible storage fails locally. Known split-file GGUF filename forms, non-GGUF extensions, files shorter than the basic 24-byte header, wrong magic and unsupported header versions are rejected. The basic reader accepts little-endian GGUF header versions 2/3; it does not parse metadata/tensor directories or prove that the remaining file is a valid usable model. That remains Phase 4C.

SHA-256 is computed incrementally with bounded buffers while the selected file is read-pinned with write/delete-denying sharing. Known catalogue size/digest or an explicit user digest must agree. Conflicting expectations are rejected. A positive timer-compatible deadline and cancellation token cover asynchronous hashing, with no full-file allocation. As with accepted filesystem mechanisms, synchronous metadata/open calls cannot be forcibly preempted, and ancestor replacement/trusted-directory assumptions are not eliminated. All handles are released before returning a snapshot reference; subsequent mutation remains possible.

References are held only in the service instance's in-memory dictionary, capped at **256**. Each import gets a new reference identity. `InspectAsync` checks current bytes against the immutable identity and reports available, missing, changed, unavailable, unsupported or removed state; it does not substitute another model. Unknown IDs are removed/not present in that instance. An inspection is a point-in-time check and does not reserve the file or revoke an already obtained identity.

`RemoveReference` only removes the dictionary entry, for both ownership classes. The service has no file move, rename, overwrite, copy or delete operation. Removing an external reference cannot delete its underlying file; removing a managed reference is also metadata-only in this slice. Future durable management/copy/delete authority is deferred. References translate directly to existing `ModelIdentity`/`LocalArtifactIdentity`; the Phase 3 adapter must still reverify and pin bytes at inference use time.

Structured outcomes use fixed operation/failure enums for malformed catalogue, unsupported artifact/path, missing/access/unavailable data, integrity mismatch, cancellation, deadline and reference limits. Ordinary formatting omits private paths/labels and raw exceptions. Explicit reference serialisation is private data. Source URLs are inert metadata; no HTTP client, account, telemetry, auto-update, remote tool, persistent registry or database is added.

## Practical use

```csharp
var catalogue = await new JsonModelCatalogueLoader().LoadAsync(manifestPath,
    TimeSpan.FromSeconds(5), cancellationToken);
var references = new LocalModelReferences();
var imported = await references.ImportAsync(new LocalGgufImportRequest(
    selectedFile, selectedRoot, TimeSpan.FromSeconds(30)), cancellationToken);
// Check outcomes before accessing Value; this returns an identity, not a loaded native model.
var modelIdentity = imported.Value!.ToInferenceIdentity();
var removed = references.RemoveReference(imported.Value.ReferenceId); // file remains untouched
```

For the provisioned starter, use `ReferenceManagedAsync(catalogue.Value.Artifacts[0], artifactRoot, timeout, token)`. No implicit acquisition occurs if that path is missing. Imported filenames never establish architecture, parameter count or quantisation. A matching digest identifies bytes but does not establish origin authenticity or make untrusted native model processing safe.

## Focused verification

```powershell
dotnet restore LocalLLMLab.slnx --configfile tests/LocalLLMLab.ModelChecks/NuGet.Config
dotnet build LocalLLMLab.slnx --no-restore -m:1
dotnet run --project tests/LocalLLMLab.ModelChecks --no-build --no-restore -- .
dotnet run --project tests/LocalLLMLab.ModelChecks --no-build --no-restore -- . --starter
dotnet run --project tests/LocalLLMLab.InferenceChecks --no-build --no-restore
```

Build passed with **zero warnings/errors** using cleared package/audit restore sources. The final model runner passed **356 synthetic assertions**. The focused starter smoke additionally passed **6 assertions** during the initial integration run; hashing/identity behaviour was unchanged by the later collection-limit checks. The **118 existing contract/dependency assertions** passed. No native inference, acquisition, hardware discovery, broad model research or unrelated Phase 1/2 suites were repeated.

Synthetic checks cover catalogue relationships/schema, duplicate identities/JSON fields, inconsistent sources/revisions/sizes/digests/paths, missing/unknown optional metadata, provenance, invalid basic headers/versions/extensions/split forms, unsupported paths, root containment, expected size/digest mismatches, incremental hash cancellation, timer-range validation, private-safe formatting, in-memory reference bounds, inference identity translation, ownership, changed bytes/signature, missing files and removal without deletion. Small files and mutated catalogue fixtures are created only beneath ignored workspace `temp/models-*` storage; they are basic-header fixtures, not claimed usable inference models.

The ordinary-user smoke used the existing starter at its manifest destination, rehashed **491,400,032 bytes**, matched the published identity above and observed **GGUF version 3**. Its catalogue association and inference identity translation agreed. Forgetting the managed reference left the original file present, and exclusive reopening confirmed the temporary read pin had been released. The source starter was neither copied nor altered. No native process, listener, inference session or credential was created.

No material blocker remains at Phase 4B. Full GGUF inspection, additional catalogue entries, resource estimation, recommendations, provisioning/acquisition, durable model management, UI/onboarding and GPU inference remain deferred. Existing independently disconnected release acceptance and native/filesystem trust limitations remain unchanged.
