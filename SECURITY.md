# Security and offline execution

Phase 0 has verified no execution controls or security guarantees. Local inference alone does not guarantee security or privacy. The following are future requirements.

## Provisioning versus execution

Provisioning explicitly acquires runtime binaries, model weights and dependencies, with internet access as necessary. Record sources, versions, hashes and licences. Execution must use local artifacts without hidden downloads, cloud fallback, telemetry or silent updates introduced by this project. Missing resources should fail clearly. Account for helpers and update mechanisms as well as the inference process.

## Boundaries

| Boundary | Meaning and limitation |
|---|---|
| Local inference | Computation is local; says nothing about egress or retention |
| Loopback-only service | Listens on host-local interfaces; local users/processes may reach it; does not restrict egress |
| Process isolation | OS identity/permission separation; an ordinary separate process is not a file/network sandbox |
| Container isolation | Configuration-dependent restrictions; shared mounts, published ports and egress remain relevant |
| VM isolation | Guest/host boundary; virtual networking, shared folders and administration still matter |
| Network isolation | Explicit communication restrictions across a defined boundary, including IPv4/IPv6 and indirect paths |
| Fully air-gapped environment | No network path across the boundary; physical transfers and operational controls remain necessary |

## Initial threat model

Assets: prompts, outputs, documents, weights, manifests, credentials and host resources. Trust boundaries: acquired artifacts entering the host, clients calling inference, engine file/network access and later document ingestion. A compromised host/administrator exceeds application-only protection.

| Threat | Planned mitigation/evidence |
|---|---|
| Unintended communication, updates or cloud fallback | Explicit local configuration, egress controls and observed network tests in Phase 2 |
| Untrusted/malformed models | Traceable sources, trusted digests where available, maintained parser/runtime and least privilege; hashes alone do not establish safety |
| Dependency or binary compromise | Pin provenance, review available signatures/attestations and retain acquisition records |
| Unauthorised inference access/exhaustion | Explicit loopback binding, exposure review, permissions and later gateway limits as justified |
| Sensitive prompts/logs | Minimal logging, user-controlled retention, file permissions and deletion guidance |
| Document exposure/prompt injection | Selected folders, restricted ingestion, attribution and untrusted-text handling in Phase 6 |

## Future verification

Phase 2 must define the boundary and permitted communications, then record OS, engine/model identity, rules, process tree and commands. Check listener addresses and attempted access from another host. Exercise inference with egress denied; inspect connection/DNS evidence for the process and helpers. Cover IPv4/IPv6, restarts, missing resources and accidental remote references. Include a controlled negative test showing that observation/control detects or blocks a known connection attempt.

Independent network-disconnected inference is deferred by owner approval to a mandatory Phase 8 final Windows x64 release acceptance smoke test, not recorded as passed. Successful local GGUF execution with `--offline` supports a reasonable working assumption of offline inference, not independent verification or proof of isolation. Phase 2 still designs/implements appropriate isolation controls and validates their behaviour. A disconnected smoke test is not sustained isolation proof; a capture with no observed packets is not alone proof of enforcement. Container/VM labels are not evidence of isolation. Record limitations and recheck after boundary/build changes. No firewall, container or VM controls are implemented in Phase 0.

## Reporting

Do not put secrets, private documents or sensitive exploit details in public issues. Use private GitHub vulnerability reporting if offered by the repository. No private channel or feature has been verified; otherwise request a private channel from the maintainer with a non-sensitive message. No response SLA or supported release series is established yet.
