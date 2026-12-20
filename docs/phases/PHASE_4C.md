# Phase 4C: GGUF structural and metadata inspection

Implemented and verified on 2026-12-20 following owner acceptance of Phase 4B. [ROADMAP.md](../../ROADMAP.md) owns status and [ARCHITECTURE.md](../ARCHITECTURE.md) owns application boundaries. Scope remains Windows x64, CPU first. No model download or native inference was performed.

## Implementation and use

Application exposes `IGgufInspector` with immutable metadata, model observations, tensor descriptors, layout and derived aggregate contracts. Infrastructure `GgufInspector` implements little-endian GGUF versions 2/3 using managed .NET and no additional packages. A tensor descriptor describes where stored values reside; it does not decode their numerical weights.

```csharp
// reference is an already obtained Phase 4B LocalModelReference.
var outcome = await new GgufInspector().InspectAsync(reference.Identity,
    TimeSpan.FromSeconds(30), cancellationToken);
if (outcome.Succeeded)
{
    var inspection = outcome.Value!; // private artifact/metadata data
    var declaredContext = inspection.Model.ContextCapacity;
    var storedBytes = inspection.Aggregates.TensorStorageBytes; // nullable
}
```

The service reuses existing local path validation and incremental SHA-256 hashing, verifies the supplied identity once, rewinds, and parses under the same read-only handle with write/delete-denying sharing. A stale Phase 4B reference fails with `IntegrityMismatch`; no replacement identity is silently substituted. There is no requirement to re-import or rehash a reference immediately before calling this service. The at-use verification is intentional because references release their pins before returning. The returned identity describes the inspected bytes, not a reservation against future mutation.

All scalar metadata types and non-nested arrays are supported. Keys and scalar declarations are preserved; arrays expose their element type, original length and first eight values. Remaining elements are validated incrementally with seeking for fixed-width values and bounded UTF-8 decoding for strings. The parser never reads tensor weights for structural interpretation; identity verification does stream every file byte through the hash. Templates are inert strings. Unknown metadata keys remain available. Unknown metadata type codes and nested arrays stop parsing with `UnsupportedArtifact`, since continuing would require guessing their layout.

Typed transformer extraction covers `qwen2` and `llama` using the declared architecture's namespace. It exposes context, embeddings, blocks, attention/key-value heads, explicitly declared key/value dimensions, feed-forward length and vocabulary size, together with general and tokeniser declarations. Missing or unsupported scalar shapes yield null; raw metadata distinguishes absence from unsupported shape. Other architectures retain their name and raw metadata without fabricated transformer interpretation. Token-array length is separate from an explicitly declared architecture vocabulary size. No characteristics are inferred from filenames.

Metadata/model observations are file-declared, layout is application-observed, and aggregate calculations are derived. Identity verification does not upgrade declarations into publisher verification. The curated catalogue is unchanged. Explicit result serialisation includes private paths/content; ordinary result, model, tensor and metadata-value formatting suppresses that content.

## Bounds and structural validation

Fixed bounds are **1 TiB file size**, **4,096 metadata entries**, **32,768 tensors**, **1,024 UTF-8 bytes per key**, **64 bytes per tensor name**, **1 MiB per metadata string**, **1,000,000 array elements**, and **1–4 positive tensor dimensions**. Alignment defaults to 32 and must be a power of two, at least 8 and at most 1 MiB. Duplicate keys/names and embedded NULs in keys/names fail.

The structural region has a **64 MiB byte budget**, retained strings have a **16 MiB UTF-8 byte budget**, and parsing allows at most **4,000,000 internal read/work steps**. These are independent limits; the first reached fails with `InspectionLimit`. Counts/previews and retained-byte limits bound output objects as well as temporary buffers. UTF-16 string memory can exceed its UTF-8 byte count; the 16 MiB limit is not a claim of a 16 MiB total managed heap cap. Temporary string reads are at most 1 MiB; skipped array strings use a 4 KiB byte buffer and bounded character buffer. Hashing uses the existing incremental BCL mechanism, not a full-file allocation.

Caller cancellation and a validated positive, timer-compatible deadline cover hashing and parsing. Checks occur throughout parsing, including skipped strings. Synchronous metadata/open/read calls cannot be forcibly preempted; this is cooperative bounded inspection, not OS-enforced I/O or memory isolation. Existing ancestor replacement and trusted-directory assumptions remain unchanged.

Checked arithmetic covers dimensions, products, storage totals, absolute offsets and alignment. Known quantised rows must contain whole blocks in their first dimension. Tensor starts must be aligned and within the data region; known storage ranges must fit the file and not overlap subsequent tensor starts. Unknown types retain their numeric code, dimensions and offset but expose null type name/storage bytes. Their full extents cannot be validated, so `HasCompleteTensorStorageRanges` is false and whole-model storage totals are unavailable. Known subtotals remain available in the type distribution. The reader does not invent unknown block sizes.

Supported storage calculations are F32/F16/BF16, I8/I16/I32/I64/F64, Q4_0/Q4_1, Q5_0/Q5_1, Q8_0 and Q2_K/Q3_K/Q4_K/Q5_K/Q6_K. Other codes, including unsupported known upstream types, follow the unknown-size policy. Stored element totals count values represented by the tensor directory, **not unique trainable parameters**. Declared file type is not evidence that all tensors use that type.

## Actual pinned starter observations

One focused inspection used the existing manifest destination and matched its **491,400,032-byte** size and SHA-256 **`74a4da8c9fdbcd15bd1f6d01d621410d31c6fc00986f5eb687824e7b93d7a9db`**. The service performed one full-file hash for this operation. The earlier Phase 4B identity remains a separate historical verification.

| Observation | Actual value |
|---|---|
| GGUF version / metadata entries / tensors | 3 / 26 / 291 |
| Declared name / architecture | `qwen2.5-0.5b-instruct` / `qwen2` |
| Declared context capacity | 32,768 tokens; not a configured runtime context guarantee |
| Embedding dimensions / transformer blocks | 896 / 24 |
| Attention heads / key-value heads | 14 / 2 |
| Explicit key length / value length | Both absent; no inferred value reported |
| Feed-forward dimensions | 4,864 |
| Tokeniser model / pre-tokeniser | `gpt2` / `qwen2` |
| Token array length / explicit vocabulary size | 151,936 / absent |
| BOS / EOS / padding token IDs | 151643 / 151645 / 151643 |
| Add beginning-of-sequence token | false |
| Declared file type / quantisation version | 15 (`MOSTLY_Q4_K_M`) / 2 |
| Other retained architecture inputs | RoPE frequency base 1,000,000; RMS normalisation epsilon 0.000001 |
| Stored tensor elements | 630,167,424; unique trainable parameter count not established |
| Tensor storage bytes | 485,452,288 |
| Header / metadata / tensor directory | 24 / 5,931,165 / 16,552 bytes |
| Alignment / directory padding / data start | 32 / 3 / 5,947,744 bytes |
| Data region | 485,452,288 bytes; all tensor storage types supported |

RoPE (rotary positional embeddings) and RMS (root mean square) normalisation inputs remain raw file declarations for later interpretation, not new resource estimates.

| Actual tensor storage type | Tensor count | Storage bytes |
|---|---:|---:|
| F32 | 121 | 286,208 |
| Q5_0 | 133 | 266,742,784 |
| Q8_0 | 13 | 146,105,344 |
| Q4_K | 12 | 29,417,472 |
| Q6_K | 12 | 42,900,480 |

The mixed distribution is an observed result, despite the artifact's Q4_K_M label. All known ranges passed alignment, boundary and overlap checks; total stored bytes equal the observed data region. No catalogue fields were overwritten.

Layout and scalar/type codes were checked against the [authoritative GGUF specification](https://github.com/ggml-org/ggml/blob/master/docs/gguf.md). Block dimensions and byte formulas were checked against the assessed llama.cpp revision **`bf062c60187c94a50aa292ed79fda3e1f0e03ab1`**, specifically [ggml-common.h](https://github.com/ggml-org/llama.cpp/blob/bf062c60187c94a50aa292ed79fda3e1f0e03ab1/ggml/src/ggml-common.h), [ggml.c](https://github.com/ggml-org/llama.cpp/blob/bf062c60187c94a50aa292ed79fda3e1f0e03ab1/ggml/src/ggml.c) and [gguf.cpp](https://github.com/ggml-org/llama.cpp/blob/bf062c60187c94a50aa292ed79fda3e1f0e03ab1/ggml/src/gguf.cpp). For example, Q4_K and Q6_K represent 256 elements in 144 and 210 bytes, respectively; F32 uses four bytes per element. Starter version, size and digest agree with retained Phase 4B evidence. The reader deliberately enforces the specification's minimum alignment as well as the pinned reader's power-of-two requirement.

## Focused verification and cleanup

```powershell
dotnet restore tests/LocalLLMLab.GgufChecks --configfile tests/LocalLLMLab.ModelChecks/NuGet.Config
dotnet build LocalLLMLab.slnx --no-restore -m:1
dotnet run --project tests/LocalLLMLab.GgufChecks --no-build --no-restore -- .
# Explicit optional starter inspection (performed once during this phase):
dotnet run --project tests/LocalLLMLab.GgufChecks --no-build --no-restore -- . --starter
dotnet run --project tests/LocalLLMLab.InferenceChecks --no-build --no-restore
```

Final solution build passed with **zero warnings/errors**. The final synthetic runner passed **486 assertions**; the single earlier starter inspection passed **4 additional assertions**, alongside the then-current synthetic checks. Later synthetic additions exercised budgets and UTF-8 chunk boundaries; they did not change the starter's parsed calculations. The **118 existing inference contract/dependency assertions** also passed, without native launch.

Synthetic coverage includes versions 2/3, all scalar/array element types, bounded previews, architecture namespaces, missing/unsupported shapes, mixed/unknown tensor types, every supported storage formula, alignment, overlaps, invalid dimensions, truncated data, invalid UTF-8 including skipped array tails, excessive counts/lengths, retained memory/work/byte limits, checked overflow, stale references, cancellation before and during hashing, deadline rejection, write denial while pinned, read-only bytes, private-safe summaries and exclusive reopening after success/failure. The 100,000-token fixture allocated approximately **7.5 MB** of managed memory including test I/O, below its 32 MiB test ceiling; this is scoped allocation evidence, not a host-wide memory guarantee.

Fixtures are created only under ignored workspace `temp/gguf-checks-*` and deleted in `finally`. Exclusive reopening demonstrated handle release for the starter and synthetic success/failure/cancellation paths. Temporary retrieved source files were removed. No native process, listener, inference session or credential was created. Model bytes were neither copied nor changed. No commit or push was performed.

No material blocker remains. Structural inspection establishes neither authenticity, safety, runtime compatibility nor complete semantic validity. Big-endian files, nested arrays, complete upstream tensor-type/architecture coverage, dequantisation, parameter deduplication, memory estimates, suitability recommendations, acquisition, persistent storage management, desktop/laboratory UI and GPU work remain outside Phase 4C. Phase 4D and later work require separate authorisation; existing native trust and independent disconnected release-acceptance limitations remain intact.
