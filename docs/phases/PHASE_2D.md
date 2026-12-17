# Phase 2D: endpoint security and connectivity foundation

## Outcome and scope

Implemented and verified against `6bee28a`, following owner acceptance of Phase 2C. Phase 2D and the approved overall Phase 2 foundation exit are complete and ready for owner review; [ROADMAP.md](../../ROADMAP.md) owns status. This delivers protected owned-process startup/communication and application-managed request controls, not the full inference adapter or a network sandbox. Phase 2B capability and Phase 2C containment evidence were reused without rerunning their suites or provisioning artifacts.

## Implemented boundaries

Application contains [local endpoint contracts](../../src/LocalLLMLab.Application/Connectivity/LocalEndpointContracts.cs) and [ConnectivityPolicy](../../src/LocalLLMLab.Application/Connectivity/ConnectivityPolicy.cs). Infrastructure contains [WindowsLoopbackLauncher](../../src/LocalLLMLab.Infrastructure/Connectivity/WindowsLoopbackLauncher.cs), [WindowsTcpOwnership](../../src/LocalLLMLab.Infrastructure/Connectivity/WindowsTcpOwnership.cs), [EphemeralCredential](../../src/LocalLLMLab.Infrastructure/Connectivity/EphemeralCredential.cs) and [ApprovedExternalTransfer](../../src/LocalLLMLab.Infrastructure/Connectivity/ApprovedExternalTransfer.cs). No new production project, package, service, gateway, UI or persistence layer was introduced.

### Owned endpoint startup and identity

The endpoint launcher composes the accepted production IProcessLauncher, supplies `--host 127.0.0.1`, a selected dedicated port and `--api-key-file`, and rejects conflicting security arguments/environment overrides. Callers still supply trusted executable identity, model arguments and a complete controlled environment; the future typed adapter remains responsible for the full runtime argument/model/tool policy. The current smoke uses the accepted local-only native configuration.

Port selection uses a temporary exclusive IPv4 bind, released before native startup. It is an availability hint, **not an atomic reservation**. Existing occupied ports fail before launch; a release-to-bind race is detected through actual listener ownership. No foreign listener is contacted, adopted or terminated merely because its port matches.

Windows TCP snapshots include IPv4 and IPv6 owner-PID tables. Only the live native process instance held by Phase 2C may own the dedicated listener; wildcard, IPv6 or unexpected additional owned listeners are rejected. A new read-only native-handle liveness check prevents trusting a stale PID/lagging asynchronous exit observation. The process creation/shutdown mechanism itself is unchanged.

Every new HTTP connection uses an explicit IPv4 socket to 127.0.0.1. Before any HTTP bytes or bearer credential are sent, the callback verifies the **server-side established TCP row**, including local/remote ports and addresses, belongs to that same live owned process. Checking the connected tuple addresses the listener-check-to-connect race: a later listener rebinding does not transfer the established socket to a new server. This is scoped Windows process/connection identity, not cryptographic protection against a compromised OS, deliberate socket transfer or sophisticated same-user malware.

The native table layouts were checked against Microsoft's [GetExtendedTcpTable](https://learn.microsoft.com/en-us/windows/win32/api/iphlpapi/nf-iphlpapi-getextendedtcptable), [IPv4 owner row](https://learn.microsoft.com/en-us/windows/win32/api/tcpmib/ns-tcpmib-mib_tcprow_owner_pid) and [IPv6 owner row](https://learn.microsoft.com/en-us/windows/win32/api/tcpmib/ns-tcpmib-mib_tcp6row_owner_pid) references; local execution verifies the implemented path. Snapshot size/retries are bounded and inconsistent/unavailable tables fail closed. Required deployment permissions and changed Windows environments still need their own validation.

### Credential and local HTTP lifetime

Each launch generates a cryptographically random 32-byte key. Its new GUID-named file is created with a protected current-user-only descriptor before secret bytes are written, using the documented [ACL-aware creation API](https://learn.microsoft.com/en-us/dotnet/api/system.io.filesystemaclextensions.create?view=net-10.0). Owner/rules/inheritance are checked. A read-only file stream then denies write/delete while permitting native readers. Filesystems unable to establish the required ACL fail closed. The key value is absent from process arguments/environment; its file path is necessarily visible in the runtime arguments.

The session owns the HTTP client, native process/job and credential file. Startup failure/cancellation disposes them; normal/concurrent disposal cancels and drains active requests, disposes the owned process through Phase 2C and removes the key. Request cancellation/timeout never authorises dropping process ownership. Cleanup failures are sanitised and reported; no recursive artifact deletion or name/port-based termination occurs.

Deterministic cleanup does not establish forensic erasure or crash-proof deletion of the credential file. If the application itself is forcibly terminated, job closure kills the native tree, but a current-user-restricted stale key file can remain for deliberate later cleanup. Fresh session keys and runtime termination make it unusable for the next session. Same-user/admin file or memory inspection remains outside the privacy guarantee.

Local requests accept only constrained relative paths and GET/POST, always targeting the fixed HTTP loopback origin. Absolute/network paths, backslashes, percent-encoded ambiguity and fragments are rejected. Proxy/cookie use and redirects are disabled; unexpected destinations are rejected independently inside the connection callback. HTTP/1.1 and connection closure ensure each newly connected socket receives ownership verification. Response size and a whole-request cancellation deadline bound buffered reads; defaults are 1 MiB and 5 seconds, with a configurable 30-second startup bound. These client safety settings are distinct from inference budgets or OS resource controls.

Readiness uses only the two previously assessed health paths with strict minimal-ready/loading JSON checks, then an authenticated GET /props. Health alone never establishes identity. A response leaking additional health fields fails startup. Main native/OpenAI generation paths have a defensive positive-limit check (native n_predict / OpenAI max_tokens); omissions, unlimited/conflicting values and unvalidated max_completion_tokens overrides are rejected. This is not complete inference orchestration: future adapters must validate every generation route and apply model/context/queue limits, rather than treating raw HTTP access or startup --predict as a global ceiling.

Diagnostics contain fixed stages/status classifications, not URLs, private JSON, bearer values, response bodies or inner exception text. LocalRequest, LocalReply and approval formatting do not print private content. A reflected credential in a response is rejected before returning its body. Response content remains private application data even when successfully returned.

### Application-managed external connectivity

Controlled mode is the default: it permits no external transfer without an explicit approval object issued for one exact HTTPS destination and ArtifactAcquisition or ManualUpdateCheck purpose. The API represents an explicit owner action; it cannot infer human consent. Approvals are policy-instance/epoch scoped, unpersisted, and never automatically obtained by the transport. Userinfo/fragment URLs and unrecognised purposes are rejected.

ApprovedExternalTransfer provides only a bounded HTTPS GET-to-caller-stream operation, with no local session credential, cookies, automatic proxy, redirect following, model decisions or scheduled updates. A changed redirect destination requires a new explicit approval; the transport reports the redirect without visiting it. Time/byte limits are explicit. Partial output remains caller-owned and must be staged/verified or discarded by the eventual provisioning workflow; policy cancellation is not transactional rollback or integrity verification.

Switching offline rotates the approval epoch, blocks new requests and cancels applicable active transfers, including response-body copying. Returning online does not resume transfers or reactivate old approvals. Local files, educational content and protected loopback sessions remain usable. The policy and transport are implemented; future .NET provisioning/update/desktop use cases must integrate them. Existing standalone PowerShell provisioning still requires explicit owner invocation and is not secretly governed by an in-memory .NET setting. Other application code can bypass the policy if it constructs unrelated clients; this architecture boundary is not OS-enforced isolation.

## Focused verification

Package-free [EndpointChecks](../../tests/LocalLLMLab.EndpointChecks/Program.cs) uses [bounded TCP fixtures](../../tests/LocalLLMLab.EndpointChecks/Fixture.cs), real production job ownership and synthetic external HTTP handlers. Offline restore used installed SDK references only. Final .NET 10 build passed with **0 warnings and 0 errors**, running as an ordinary user. No dependency, runtime, firewall or execution-policy change occurred.

| Boundary | Automated measured result |
|---|---|
| Protected startup/identity | Production lifecycle + endpoint composition reached readiness; each newly connected socket passed actual listener and established-tuple owner verification |
| Credential ACL/lifetime | Current-user ownership and protected access rules verified; files removed after normal, failed, cancelled and concurrent cleanup |
| Authentication | Missing/incorrect keys rejected by the synthetic protected server; a new actual session rejected its predecessor's key and accepted the new key |
| Occupied port | Existing unrelated listener rejected before any process launch or connection |
| Port-binding race | A deliberately introduced unrelated listener after reservation release remained listening and received no health/authentication connection; only the newly owned process was stopped |
| Redirect/destination/proxy | Absolute/network/encoded destinations and local redirects rejected; an unrelated capture listener received neither proxy nor redirected requests despite process-local proxy environment variables |
| Privacy and bounds | A response echoing the actual key produced sanitised failure; unsafe/unlimited native requests rejected; bounded synthetic request accepted; request timeout/cancellation and concurrent disposal passed |
| Startup failures | Exiting, never-ready and excessive-health-disclosure fixtures rejected with owned process/key cleanup; startup cancellation also cleaned up |
| Application offline | Unauthorised transfer never reached transport; offline blocked new requests, cancelled an in-flight body after one byte, and did not resume/reactivate stale approval on returning online |
| External approval | Foreign-policy approvals rejected; freshly approved transfer succeeded; redirect and timeout controls passed without internet traffic or local credential headers |

Early diagnostics exposed a synthetic HTTP fixture bug: it closed the connection with unread POST data, causing resets. The fixture was corrected to consume its bounded body; these were not runtime security failures or passed checks. Their sanitised failure records remain alongside the final successful evidence. Previously successful Phase 1/2B/2C suites were not repeated.

## Pinned-runtime integration and connectivity observation

One smoke reused the verified b12858 executable and starter GGUF, accepted CPU/local-file flags, one slot, 1024 context and two threads. The endpoint component added explicit binding/key configuration, and the production Phase 2C component established containment. The owned server reached minimal readiness and authenticated /props while the application connectivity policy was offline. No capability suite, generation benchmark or independent disconnection was performed.

Observed PID `23644`, port `50127`: one owned IPv4 loopback listener and **zero non-loopback non-listening TCP rows at the sampled instant**. This is not packet/DNS/UDP monitoring, a lifetime egress guarantee or enforced native offline isolation. Existing Phase 2B missing-model/offline findings are reused; native remote-model/tool/media options remain subject to the future adapter's allowlist and explicit connectivity authorisation.

Session disposal terminated the exact owned job via the accepted bounded fallback, removed its credential file and left no listener on its port. The synthetic binding-race listener was preserved until the fixture's explicit normal teardown. No unrelated server/process was terminated.

## Evidence, reproduction and remaining boundaries

Ignored `results/phase2d-validation/` retains sanitised timestamped pass/failure records; task staging is removed after retaining records and checking no session key remains. The test runner's bin/obj outputs and verified artifacts remain ignored. Source and tests are reviewable; no secrets, private prompts, model/runtime binaries or generated evidence are tracked.

With the installed supported .NET 10 SDK and already provisioned pinned artifacts, use the same telemetry-disabled/local-cache shell setup documented in Phase 2C, then:

```powershell
dotnet restore tests/LocalLLMLab.EndpointChecks/LocalLLMLab.EndpointChecks.csproj --configfile tests/LocalLLMLab.EndpointChecks/NuGet.Config -p:NuGetAudit=false
dotnet build tests/LocalLLMLab.EndpointChecks/LocalLLMLab.EndpointChecks.csproj --no-restore
& .\tests\LocalLLMLab.EndpointChecks\bin\Debug\net10.0-windows\LocalLLMLab.EndpointChecks.exe $PWD.Path
```

The current foundation exit is satisfied: safe owned launch, protected local communication with exact process/connection identity and bounded termination are demonstrated; connectivity approvals/offline cancellation work in their implemented scope. No material blocker remains. Stop for owner review of Phase 2D and overall Phase 2 completion.

Remaining work: full inference/streaming orchestration, actual .NET provisioning/update/desktop integration, expanded-route/configuration reassessment, loaded-model budgets/admission, restricted raw-I/O capture and a verified graceful-runtime protocol. Native outbound isolation, compromised-host protection, all-platform compatibility and forensic deletion are not guarantees. Phase 8 independently disconnected acceptance remains mandatory and unverified.
