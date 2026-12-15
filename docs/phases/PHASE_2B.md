# Phase 2B: pinned llama-server capability and security feasibility

## Scope and outcome

Owner-authorised Phase 2B.2 validation against checkpoint `c972fc4`, following [SECURITY.md](../../SECURITY.md) and [ADR-012](../adr/ADR-012.md). [ROADMAP.md](../../ROADMAP.md) owns status. This is partial measured feasibility evidence, not production integration or Phase 2C/2D acceptance.

**Blocker:** with session authentication configured, required readiness route `GET /health` returned `200 {"status":"ok"}` with missing, incorrect and valid credentials. Built-in API-key authentication does not protect that route in the tested configuration. Actual executable help advertises API keys/key files but no per-route authentication override. This does not prove every conceivable configuration impossible; it does mean the tested configuration fails the current protected-required-route baseline. No public-health exception, alternate runtime, proxy or relaxed requirement is approved here.

Stopped the affected validation at that gate. No successful generation, streaming or second-session rotation was attempted. Do not advance on the assumption that a harmless-looking health response is an approved authentication exception. An approved resolution of the route-protection gap is needed before resuming; do not silently weaken requirements or bind externally.

## Environment, artifacts and identity

The owner's home laptop, distinct from the Phase 1 machine: previously inventoried Windows 11 Home x64 build 26300, Intel Core 5 210H, 8 cores/12 logical processors and 31.61 GiB RAM. This run used 64-bit Windows PowerShell 5.1 and an ordinary, non-administrator user. It required sandbox escape approval to execute the authorised commands, not Windows elevation or execution-policy changes.

Reused repository-relative artifacts from [the unchanged manifest](../../config/artifacts.json): llama.cpp b12858 and Qwen2.5 0.5B Instruct Q4_K_M. Prior provisioning passed size/SHA-256 checks; no download, upgrade or dependency installation occurred. Before execution, all **51 packaged EXE/DLL files** were compared with entries in the previously verified archive and matched. Server SHA-256: `aee31eb6860c9a12a98b72f35a579001581db513c94db13f8b1e29cb91b12801`.

Bounded `--version` and `--help` invocations completed and produced output. Version: `1.1.0-dev (build 12858, commit bf062c601)`, built with Clang 22.1.8 for Windows x86_64. The first help/version wrapper did not retain usable exit-code values; native compatibility is additionally supported by the subsequent owned server reaching readiness, not an invented exit code.

Loaded packaged modules included `llama-server-impl.dll`, `llama-common.dll`, `llama.dll`, `ggml.dll`, `ggml-base.dll`, `ggml-cpu-alderlake.dll`, `ggml-rpc.dll` and `libomp.dll`, all under the pinned runtime directory. OS dependencies included `ucrtbase.dll`, `VCRUNTIME140.dll`, `VCRUNTIME140_1.dll` and `MSVCP140.dll` under Windows System32; local evidence retains their versions and SHA-256 identities. A loaded RPC DLL is not evidence of an RPC connection. Compatibility on a clean machine without these existing dependencies remains unverified.

## Launch and evidence provenance

The recorded session ran 2026-12-15 from `02:38:39.7949235Z` to `02:38:41.5615463Z`. Owned PID `26464`, dedicated port `63909`. The sole observed listener was `127.0.0.1:63909`, owned by that exact process; no IPv6/non-loopback listener was observed for it. Port selection used a temporary loopback reservation released before launch, so allocation is not a race-free production reservation strategy.

Actual help was inspected before constructing these arguments. The following is a sanitised argument record, not a ready-to-run reproduction command (credential creation, timeouts and cleanup are also required):

```text
llama-server.exe
  --model <repository>/models/qwen2.5-0.5b-instruct-q4_k_m.gguf
  --host 127.0.0.1 --port 63909 --api-key-file <ephemeral-current-user-key-file>
  --offline --device none --gpu-layers 0
  --ctx-size 1024 --threads 2 --threads-batch 2 --predict 16 --parallel 1
  --batch-size 128 --ubatch-size 128 --timeout 15
  --no-webui --no-warmup --fit off --no-context-shift
```

Reused repository manifest/path validation and native argument quoting helpers. The child had an explicit executable and working directory, no shell execution or visible window, and redirected output. Inherited llama/model/tool-related environment settings were removed from the child environment; temporary/cache/application paths were directed beneath the repository's ignored storage. The parent environment was not changed. No remote model identifier, model URL, router configuration, tool/MCP configuration or RPC destination was supplied.

A cryptographically random 32-byte session credential was written only to an ephemeral file restricted to the current user before its secret content was written. The child received the file path via `--api-key-file`; the raw key was absent from its configured arguments and environment. The path remains potentially observable in process arguments; the current user can read the file/process, and privileged or same-user malware is outside the claimed boundary. No live process-memory secrecy guarantee is established. The log scanner did not flag the key; persisted logs were also subject to redaction before writing. No credential is included in this document or committed evidence.

Bounds: 45-second startup deadline; 5-second HTTP connection/read timeouts; 15-second server read/write timeout; 5-second owned-process exit wait and 3-second log-drain wait. A server read/write timeout is not proof of a hard generation-time limit. Requests were sequential. No performance benchmark was performed.

The initial attempt reached readiness but its summary writer hit a PowerShell strict-mode empty-array error after process/key cleanup. Its logs were preserved. After correcting only that temporary probe, one repeat collected usable evidence in a separate directory; the first port `58938` had no listener before the repeat. This was not an inference rerun: neither attempt reached the generation gate.

Ignored local evidence, not committed artifacts: `results/phase2b-validation/` contains help/version output, `native-identities.json`, `system-dependencies.json`, first-attempt logs and `protected-session/probe-evidence.json` with the 22 recorded endpoint responses, listener/module snapshot, sanitised arguments and cleanup result. The temporary probe is `temp/phase2b-probe.ps1`. Local raw evidence may contain machine paths and is not a portable publication artifact; the measured results needed for review are summarised here.

## Authentication and route observations

The table concerns only the exact routes/methods and bodies tested. Each status was observed over local HTTP, without redirects/proxy use. Invalid completion bodies were deliberately used for authentication checks; no authorised completion was sent.

| Route / request | Missing key | Incorrect key | Valid session key | Interpretation |
|---|---|---|---|---|
| GET /props | 401 | 401 | 200 | Protected model/settings/template inspection |
| POST /tokenize, content `Hello`, no special tokens | 401 | 401 | 200 | Actual token ID `[9707]` |
| POST /detokenize, empty token list | 401 | 401 | 200 | Content was empty string; nonempty decode/round-trip not tested |
| POST /apply-template, one user message `Hello` | 401 | 401 | 200 | Actual formatted Qwen system/user/assistant prompt returned |
| POST /completion, empty object | 401 | 401 | Not sent | Rejected before generation; success semantics untested |
| POST /v1/chat/completions, empty object | 401 | 401 | Not sent | Rejected before generation; success semantics untested |
| GET /slots | 401 | 401 | 200 | One idle slot, ID 0, context 1024 |
| GET /health | **200** | **200** | 200 | Public readiness status despite API key; blocking required-route gap |

No later route probes were performed after detecting the health gap. `/v1/models`, disabled `/metrics`, administrative POST `/props`, slot-save actions, router/model-management endpoints and other aliases/routes remain unassessed. Neither successful authentication on a few routes nor a disabled-by-default help entry proves protection of all routes. No administrative mutation was enabled or requested. Previous-session credential rejection was not tested because a second protected session was not justified after the blocker; an arbitrary wrong key is not previous-session rotation evidence.

## Capability matrix

| Capability | Evidence level and result |
|---|---|
| Native launch/version/dependencies | Measured: version/help output, successful model load, loaded-module snapshot and archive-entry identity matches on this laptop |
| Explicit IPv4 loopback | Measured: only owned 127.0.0.1 listener in the sampled session; no remote-host access test |
| Session authentication | Measured: API-key file works on tested inspection routes; missing/wrong keys rejected there; public health route blocks the strict protected configuration |
| Local model and CPU selection | Measured: explicit existing GGUF loaded with `--device none --gpu-layers 0`; CPU alderlake backend loaded; no alternate model supplied |
| Context/threads/concurrency | Measured logs: 2 CPU threads, one slot, 1024-token slot context; /props and /slots confirm context/slot. Queueing or simultaneous-request enforcement was not stress-tested |
| Output limits | Help supports `--predict`; launched with 16, but /props reports default `n_predict=-1` and `max_tokens=-1`. No generation was sent, so neither a 16-token default nor a hard output cap is established. Must resolve/test before relying on it |
| Tokenisation | Measured actual `Hello` -> `[9707]`; broader boundaries/encoding cases untested |
| Detokenisation | Measured empty input -> empty content only; nonempty decoding remains unverified |
| Chat templates | Measured /props returns model template and /apply-template returns rendered Qwen role delimiters and prompt; no generated multi-turn response |
| Authenticated inference | Blocked before successful generation |
| Streaming, candidate probabilities and inference timings | Not validated after gate stop; /props lists `stream`, `n_probs`, `timings_per_token` and sampling settings, which are metadata rather than working capability evidence |
| Administrative route authentication | Incomplete: mutation was disabled and no administrative operations were run; remaining coverage blocked |
| Missing artifact / implicit fallback | Not exercised after gate stop; cannot claim demonstrated local failure/no acquisition behaviour |
| Credential rotation / hard resource caps | Unverified; no second session, hard memory/CPU/disk enforcement or production supervision implemented |

## Local-only execution and limits

Local model loading and native `--offline` are observed configuration choices, not OS-enforced network isolation. Help describes offline mode as cache-only/no network, but no negative missing-artifact run, DNS/egress capture, redirect/acquisition test, remote reference or helper-traffic validation was performed. The loaded-module/listener snapshot does not establish absence of outbound traffic. No claim of telemetry absence or general offline enforcement follows from this run. The independently disconnected Phase 8 acceptance remains mandatory and unverified.

The output-limit discrepancy is a separate unresolved feasibility issue even if the health-route blocker is resolved. Application/request bounds must not be replaced by an assumption about a server startup default. Existing Phase 1 acceptance and its 292 owner-passed assertions remain unchanged and do not validate these server behaviours.

## Cleanup and stopping boundary

The recorded server was terminated through the exact owned `System.Diagnostics.Process` instance and exited within the 5-second wait; recorded exit code was `-1`. No unrelated process was adopted or terminated. This was deliberate forced termination, not a demonstrated graceful-shutdown protocol. The credential file was removed, no `phase2b-*.key` files remain, and no listener remained on the owned session port. Crash/orphan/descendant containment and production safe shutdown remain Phase 2C/2D responsibilities, not passed by this temporary harness.

No production code, containment mechanism, firewall change, execution-policy change, dependency installation, Phase 1 regression rerun or Phase 8 disconnected test occurred. Phase 2B stops blocked and incomplete for owner review. Resolve the required-route authentication gap through an explicitly approved decision before resuming generation/capability tests; retain the remaining open questions in the [decision register](../REQUIREMENTS.md#open-decisions-and-validation-register).
