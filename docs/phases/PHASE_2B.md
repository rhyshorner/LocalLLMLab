# Phase 2B: pinned llama-server capability and security feasibility

## Scope and outcome

**Current outcome: Phase 2B feasibility validation is complete and ready for owner review**, under the owner's refined behavioural readiness policy. See the [current capability matrix](#capability-matrix) and [final validation](#final-validation-under-the-behavioural-readiness-policy). Production controls and Phase 2C/2D acceptance are not implemented or passed. The earlier blocked checkpoints below remain historical evidence: their URL-specific restrictions and incomplete capabilities describe the policy and observations at those checkpoints, not the current outcome.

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

## Initial capability matrix (historical)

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

## Resumed validation after the conditional health decision

Resumed against `738514a` under the owner-approved [conditional public readiness exception](../../SECURITY.md#conditional-public-readiness-exception), with rationale and potential educational case study in [ADR-012](../adr/ADR-012.md#owner-approved-conditional-readiness-exception). Conditions are maintained only in SECURITY.md; no additional authentication exception was inferred or educational content implemented.

Reused existing native identity, help, model-load and protected-route evidence without rehashing/reprovisioning artifacts or repeating the original route matrix. Both new sessions used the previously validated launch configuration, fresh random credentials in current-user-restricted temporary files, explicit 127.0.0.1, CPU-only execution, one 1024-token slot, two CPU threads and startup `--predict 16`. Child environment/working paths, exact process ownership and cleanup followed the existing temporary harness. No raw credential appeared in configured child arguments/environment or was flagged by diagnostic scanning; persisted logs were redacted before writing. This remains protection against accidental disclosure, not secrecy from the current user or administrators.

### Health acceptance observations

The first focused session ran `2026-12-15T03:12:01.1821383Z`–`03:12:04.1742669Z`, PID `26376`, port `51220`. The only observed listener for the owned process was IPv4 loopback. Health alone was not used as server identity: the exact owned listener and successful authenticated GET /slots were also checked.

| Condition | Measured result and limit |
|---|---|
| Minimal ready response | Unauthenticated GET /health returned exactly `{"status":"ok"}`; no prompt/output, credential, model path or sensitive configuration |
| No requested inference/admin effect | GET /health with `n_predict=1&action=save` query parameters returned the same minimal body; authenticated slot state remained identical and idle before/after. No actual generation/admin request was issued by health |
| Startup behaviour | The first resumed session sampled 200 only; the second captured two unauthenticated 503 responses with only generic `Loading model`, `unavailable_error` and code 503, then readiness 200. No sensitive fields were present; not an exhaustive state/input check |
| Failure behaviour | Not exercised before the subsequent non-exempt-route blocker stopped validation; no failure-state response is invented |
| Scope of acceptance | Ready-state observations support the approved conditions, but full startup/failure acceptance and the all-other-relevant-routes condition remain incomplete |

This is a narrow representative check, not proof that every possible input/state is side-effect free. Local service discovery and readiness disclosure remain documented residual risks. The approved GET /health exception does not authorise unauthenticated model metadata or another health alias.

### Remaining route coverage and new blocker

| Route/method | Missing key | Incorrect key | Valid key | Outcome |
|---|---|---|---|---|
| GET /v1/models | 401 | 401 | 200 | Protected metadata; authenticated response includes model path, which was absent from health responses |
| GET /metrics | 401 | 401 | 501 | Disabled metrics endpoint rejects unauthenticated requests before reporting unsupported operation |
| POST /props, empty object | 401 | 401 | 501 | Global-property mutation remained disabled; no administrative change performed |
| GET /models | 401 | 401 | Not repeated | Protected alias observed in the next session |
| GET /v1/health | **200** | Not sent | Not sent | New non-exempt authentication gap; stopped immediately after the missing-key result |

The second session performed only the remaining alias gate; it did not repeat prior successful authentication matrices. New startup samples preceded it, and exact listener ownership was re-established for the new process. Raw response details and cleanup are retained under `results/phase2b-validation/resume-capabilities/probe-evidence.json`; the first resumed session is under `health-exception-session/`. Both are ignored local evidence. The temporary adapted harnesses remain beneath ignored `temp/`.

The missing-key `/v1/health` response was `{"status":"ok"}`. Although minimal like the approved route, that similarity is not authorisation to extend the exception. The actual help previously inspected advertises no per-route authentication override. The tested configuration therefore remains infeasible under the exact current exception scope; this is not a claim that all conceivable approved future configurations are impossible. No runtime replacement, gateway, added exception or production control was introduced.

### Outstanding capabilities and generation limits

The new gate stopped before authenticated generation, streaming, nonempty token round-trip, candidate probabilities, inference timing, context-overflow/output-limit tests, previous-session credential rejection or missing-artifact/fallback tests. No new working-capability claim follows from the unexecuted probe branches. Earlier measured tokenisation, empty-input detokenisation, template application, context/slot configuration and native compatibility evidence remain valid.

The prior `/props` discrepancy remains unresolved: `--predict 16` was supplied, but metadata reported `n_predict=-1` and `max_tokens=-1`. Per-request `n_predict`/`max_tokens` bounds have not been measured. Configured startup values, request-level output limits and enforceable memory/CPU/time/concurrency controls must remain distinct; the HTTP timeout and one-slot setting do not establish a hard output or resource ceiling. No default-unbounded generation request was sent to investigate this at the expense of the authentication gate.

Credential rotation requires two actual sessions with different retained credentials and rejection of the previous credential on a protected route. These two resumed launches used fresh credentials but did not perform that rejection test; freshness alone is not rotation acceptance. Missing-artifact behaviour, health failure-state disclosure and absence of implicit acquisition remain unverified. Local artifacts and `--offline` still do not establish OS-enforced isolation; Phase 8 independent disconnected acceptance remains untouched.

### Resumed cleanup and review boundary

Both resumed servers were forcibly terminated through their exact owned Process instances within the bounded exit wait, their temporary key files were removed, and no listener remained on either session port. No unrelated process was terminated. The second session ran `2026-12-15T03:13:45.6925719Z`–`03:13:47.8689979Z`, PID `8052`, sole listener `127.0.0.1:65344` owned by that PID. These identities/timestamps and cleanup are taken from its saved report; raw keys are never included. Graceful shutdown, crash/orphan/descendant containment and production lifecycle controls remain unimplemented Phase 2C/2D work.

Phase 2B remains blocked/incomplete. Stop for owner review of the additional unauthenticated alias; the conditional decision does not satisfy all its own acceptance conditions merely by being documented. No further capabilities were executed after that blocker, and no commit, push, firewall/policy change, dependency/runtime change, Phase 1 regression rerun or disconnected acceptance test occurred.

## Final validation under the behavioural readiness policy

The owner refined the public readiness exception to individually assessed, read-only health endpoints, including GET /health and GET /v1/health, under the conditions maintained only in [SECURITY.md](../../SECURITY.md#conditional-public-readiness-exception). [ADR-012](../adr/ADR-012.md#owner-approved-conditional-readiness-exception) records the rationale and potential future educational case study. Equivalent names alone never establish safe behaviour. This explicit refinement resolves the earlier URL-scope blockers; it does not exempt model inspection, metrics, configuration, inference or administration.

The final work reused all successful prior artifact, native compatibility, help, template and route-protection evidence. No artifacts were provisioned or rehashed and no Phase 1 suites were rerun. The existing launch configuration and exact owned-process cleanup were reused, with fresh current-user-restricted key files, sanitised child environments and working/cache paths beneath ignored repository storage. HTTP clients disabled proxy/redirect use and applied a 15-second whole-request timeout; startup remained bounded to 45 seconds and shutdown to a 5-second exit wait. No raw credential was persisted or flagged by the log scanner. A secret was retained only in the supervising PowerShell process between the first two final sessions to test actual rotation, then cleared.

### Individually assessed readiness routes

| Endpoint | Startup / ready evidence | Failure and authority assessment |
|---|---|---|
| GET /health | Prior and final startup samples returned generic 503 `Loading model` JSON, then 200 with only `{"status":"ok"}`. Neither response contained sensitive fields | Prior query-parameter probes left the sole slot idle and unchanged; POST returned 404 in final validation. With an explicitly missing model, the server exited and no HTTP response was available |
| GET /v1/health | Prior and final ready samples returned only `{"status":"ok"}`. The dedicated alias-startup sampling reached ready; a separate alias loading-state HTTP response was not captured | GET with `n_predict=1&action=save` returned the same minimal body and left slot state unchanged; POST returned 404. The same missing-model failure left the alias unavailable, without an HTTP response or disclosed fields |

Both routes are accepted for the tested pinned configuration under the behavioural policy: no measured sensitive disclosure or operational authority, explicit owned IPv4 loopback listener, and independently authenticated inspection for identity. Startup evidence for the alias is limited to observed readiness rather than an invented 503. The missing-model process failed before a persistent health service existed, so failure acceptance here is process exit/endpoint unavailability, not a claimed sanitised HTTP failure body. Representative input/state checks are not exhaustive proof against parser bugs or future runtime changes. Reassess when relevant boundaries change.

Local service discovery and readiness disclosure are accepted residual risks. Neither a 200 response nor a health URL alone authenticates the server; exact owned-process/listener checks and an authenticated operation remain required.

### Remaining authentication and credential rotation

Earlier positive and negative authentication results were reused rather than repeated. Remaining GET /lora-adapters and POST /slots/0?action=save rejected both missing and incorrect keys with 401. Authenticated GET /lora-adapters returned an empty list. Slot persistence remained disabled; no authenticated save, model mutation, global-property mutation, tool/MCP action or external resource request was performed. Prior evidence already covers native/OpenAI completion rejection, inspection/template/token routes, model aliases, slots, metrics and global-property mutation. Disabled admin/metrics endpoints were not represented as working features.

In a new session with a new key, authenticated GET /props with the **actual preceding session's key** returned 401, while the new key returned 200. This is measured rotation rejection, distinct from a fabricated random wrong key. Evidence contains only credential labels and response statuses, never raw values. The current user can still inspect its process/key files and administrators remain outside the promised boundary. The assessed route inventory is scoped to the configured text-inference workbench and relevant inspection/admin operations, not a comprehensive audit of every upstream route or optional feature.

## Capability matrix

Current combined evidence from all checkpoints, with optional features distinguished from security obligations:

| Capability | Measured result / practical limit |
|---|---|
| Native version and identities | b12858 / `bf062c601` runs on the home laptop; prior 51 packaged EXE/DLL identity matches and loaded dependency snapshot reused |
| Protected loopback service | Exact owned 127.0.0.1 listeners; API-key file authenticates tested sensitive routes; missing/wrong/previous-session credentials rejected. Assessed health/readiness endpoints are the sole behavioural exception |
| Authenticated native generation | Two tiny requests returned HTTP 200 and exactly 8 / 20 generated tokens with `stop_type=limit`; non-sensitive counting prompt, seed 42, temperature 0, explicit positive n_predict |
| Streaming chat | OpenAI-compatible request with max_tokens=8 returned text/event-stream, 11 JSON SSE events plus `[DONE]`, final usage 8 completion / 32 prompt tokens and finish_reason=length |
| Tokenisation / detokenisation | `Hello local lab.` encoded as `[9707,2205,10072,13]` and decoded exactly back to the original text |
| Chat templates | Prior authenticated /props template metadata and /apply-template rendering reused; final chat request exercised model-templated generation |
| Candidate probabilities | n_probs=3 returned per-generated-token completion_probabilities with token IDs, bytes, logprob and three top_logprobs entries. The runtime reports post_sampling_probs=false; these are engine observations, not a complete vocabulary distribution or private reasoning |
| Prompt/generation timings | Engine timing objects returned prompt_n/prompt_ms and predicted_n/predicted_ms; representative 8-token run: 12 prompt tokens / 70.311 ms, 8 generated tokens / 125.181 ms. The 20-token run reported 70.048 ms prompt and 321.957 ms generation. These tiny measurements establish availability, not benchmark claims |
| Context bound | A 1030-token-ID prompt against context 1024 was rejected with 400 exceed_context_size_error reporting both sizes; no context-shift fallback was enabled |
| Request output bounds | Native n_predict=8 and 20 stopped at exactly those lengths; streaming max_tokens=8 stopped with length. Two overlapping native requests also respected explicit bounds of 16 and 4 |
| Single-slot scheduling | Two overlapping requests shared slot ID 0; /slots sampled one processing slot, and logs show its first task released before the second task launched. This is bounded representative queueing evidence, not a flood or memory-cap test |
| Missing artifact | Explicit nonexistent local model path plus --offline failed opening the GGUF, exited code 1 and left both health URLs unavailable. No successful fallback model, replacement artifact or download attempt was logged |
| Optional/disabled features | Metrics and global-property mutation returned authenticated 501 while disabled; slot persistence, embeddings, multimodal inference, tools/MCP, router features and exhaustive route aliases were not validated or required for this text-inference configuration |

Streaming was read with a bounded buffered HTTP client: SSE framing/chunks/final usage were verified, but token-arrival latency, UI incremental rendering and cancellation semantics remain later integration work. Candidate logs/probabilities carry the runtime's own semantics and settings; do not label them as measured hidden activations or complete model reasoning. Timing counters use engine-defined boundaries; no throughput guarantee or cross-machine extrapolation follows.

### Generation defaults, request limits and resource controls

The original observation remains true: startup used `--predict 16`, but /props advertised `n_predict=-1` and `max_tokens=-1`. The final authenticated 20-token request actually produced 20 tokens and returned effective settings of n_predict=20/max_tokens=20. Therefore startup `--predict 16` is **not an enforced global 16-token ceiling** in this configuration. A request omitting limits was deliberately not used to explore potentially unbounded output, so the exact omission/default behaviour is not established by an unsafe long run.

Explicit positive request-level limits provide the measured feasible bound: 8, 20, 16 and 4 native tokens, plus the chat max_tokens=8 case, all stopped at their respective limits. Later application integration must validate and supply a finite positive output limit on every generation request and avoid reliance on startup/default metadata as a ceiling. Authenticated clients can choose larger limits unless the application constrains them. This is a cooperative runtime request bound, not a separately enforced security cap against a malicious authorised client or compromised native process.

One slot serialises the representative overlapping generations; it does not bound queued client count or total memory/disk use. Timeouts, output limits, context admission, application concurrency policy and any justified OS-enforced caps are distinct controls. Production admission/backpressure, cancellation, safe shutdown and hard resource enforcement remain Phase 2C/2D or integration responsibilities. Feasibility does not require falsely claiming these are already implemented.

### Missing artifact, health failure and external communication limits

The missing-model invocation used the same settings with only the model path changed to a deliberately nonexistent sibling. Native logs report failure to open that explicit path and exit due to model-loading error; exit code 1 was observed. Both health requests returned no HTTP response, and the process/port were gone afterward. No failure-body model path was exposed over HTTP; local native diagnostics do include the non-sensitive model path, which is not a promise that raw diagnostics are safe for publication.

No unexpected model, partial download or fallback artifact remained. No remote model identifier/URL, HF acquisition option, RPC destination, media input or tool/MCP setting was supplied. Local-file and native-offline configuration plus this prompt local failure support the assessed no-implicit-acquisition workflow; they do not establish a universal native egress guarantee. No packet/DNS capture, OS network restriction or independent disconnection was performed. Native HTTP/model acquisition options and future remote-reference inputs must remain outside the application's allowed configuration unless separately authorised. Phase 8 disconnected acceptance is still mandatory and unverified.

### Final execution record and cleanup

| Purpose | UTC interval on 2026-12-15 | Owned PID / port | Recorded outcome |
|---|---|---|---|
| Outstanding inspection, generation, streaming and context checks | 03:31:29.3090258–03:31:32.2618125 | 17440 / 59576 | 21 HTTP observations; no blocker |
| Actual previous-key rejection | 03:31:32.3265899–03:31:34.0403349 | 25772 / 59598 | 3 observations; old key rejected, new key accepted |
| Missing-model failure and both health paths | 03:31:34.0974132–03:31:39.0120661 | 18008 / 59602 | Exit 1; two unavailable HTTP observations; no fallback |
| Remaining alias-startup sample and overlapping single-slot scheduling | 03:33:08.8815120–03:33:11.7580219 | 18304 / 59645 | 4 observations; one processing slot and sequential slot task logs |

Each live run's sole observed listener belonged to its exact owned process on 127.0.0.1. Ready servers were forcibly terminated through that Process instance and exited within the 5-second wait; the missing-model process exited itself. All temporary credential files were removed, no listener remained on any run's port, and no unrelated process was adopted or terminated. No credential was flagged in persisted diagnostics. Forced termination is still not graceful-shutdown or orphan-containment acceptance.

New ignored local evidence: `results/phase2b-validation/final-capabilities/`, `final-rotation/`, `final-missing/` and `queue-capabilities/`, each with probe-evidence.json and sanitised stdout/stderr. Temporary helpers remain under ignored temp/. Original evidence is retained without overwriting it. The extra final session addressed only the still-unmeasured alias-startup sampling and concurrent slot scheduling, rather than rerunning successful matrices. No provisioning, dependencies, policies, firewall settings, runtime versions or production code changed.

### Feasibility exit and remaining boundaries

Phase 2B's feasibility exit is satisfied: the pinned native server runs with owned IPv4 loopback and session authentication, assessed readiness-only public routes meet the refined policy, sensitive-route and prior-key rejection work for the configured surface, bounded requests generate/stream, supported education observations are identified, local missing-artifact failure is visible, and temporary execution cleanup is demonstrated. No unresolved security feasibility blocker remains for proceeding to a separately authorised next phase.

The evidence remains specific to this laptop/build/configuration. Clean-machine dependency compatibility, general egress enforcement, exhaustive route/input coverage, exact no-limit omission behaviour, hard resource caps, robust port reservation, production credential handling, cancellation, graceful/crash cleanup and permanent process containment are not established. These limits stay explicit rather than being silently selected or reclassified as passed tests. Phase 2C/2D are not started by completing this validation; owner review is the stopping point.
