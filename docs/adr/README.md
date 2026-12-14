# Architecture decision records

Acceptance means design approval, not implementation, compatibility or security verification. [Phase 0](../phases/PHASE_0.md) preserves original research; [Phase 1](../phases/PHASE_1.md) preserves the pinned CLI configuration and owner evidence. Current requirements and open decisions live in [REQUIREMENTS.md](../REQUIREMENTS.md); phase status lives only in [ROADMAP.md](../../ROADMAP.md).

- [ADR-001: Local-first and offline-capable architecture](ADR-001.md)
- [ADR-002: Education and transparency as primary requirements](ADR-002.md)
- [ADR-003: CPU-first hardware compatibility](ADR-003.md)
- [ADR-004: Reuse established open-source inference engines](ADR-004.md) — alternative-engine direction narrowed by ADR-012
- [ADR-005: GGUF as the initial model format](ADR-005.md)
- [ADR-006: .NET 10 for custom application components](ADR-006.md)
- [ADR-007: Explicit and verifiable isolation boundaries](ADR-007.md) — application policy clarified; no mandatory OS sandbox
- [ADR-008: Reproducible experimental methodology](ADR-008.md)
- [ADR-009: Explicit model provenance and licensing](ADR-009.md)
- [ADR-010: Progressive implementation without premature abstraction](ADR-010.md)
- [ADR-011: Windows-first delivery through stable v1.0](ADR-011.md)
- [ADR-012: Hybrid inference in a layered modular monolith](ADR-012.md)

## Owner-approved realignment, 2026-12-15

All ten product decisions are approved; this table locates their authoritative details rather than duplicating them.

| Approved decision | Authoritative specification and decision context |
|---|---|
| 1. Comprehensive LLM education | [Curriculum, depths and evidence](../LEARNING_PATH.md); ADR-002 |
| 2. Unified workbench and guided journeys | [F11/F12](../REQUIREMENTS.md#f12-unified-workbench-and-journeys); ADR-002 |
| 3. Substantial eight-laboratory workbench | [Laboratory specifications](../LEARNING_PATH.md#eight-laboratories-for-v10); ADR-002/010 |
| 4. Hybrid inference | ADR-012; [architecture](../ARCHITECTURE.md#inference-integration) |
| 5. Curated-first open model ecosystem | [F13/F14](../REQUIREMENTS.md#f14-curated-model-catalogue); ADR-003/005/009 |
| 6. Pragmatic layered modular monolith | ADR-012; [application boundaries](../ARCHITECTURE.md#application-boundaries) |
| 7. Privacy-first defence in depth | [SECURITY.md](../../SECURITY.md); ADR-001/007 |
| 8. Accessible multi-format distribution | [F10](../REQUIREMENTS.md#f10-windows-distribution-and-lifecycle); ADR-011 |
| 9. Education-first incremental roadmap | [ROADMAP.md](../../ROADMAP.md); ADR-010 |
| 10. Complete educational workbench acceptance | [v1.0 acceptance](../REQUIREMENTS.md#mandatory-v10-acceptance) |

The old ASP.NET gateway proposal, separate configuration modes and mandatory Phase 6 local retrieval are explicitly superseded by typed desktop integration, interchangeable journeys and educational laboratories. Original phase text and prior ADR text remain as historical records; appended notes identify the current direction. This does not reopen accepted Phase 0/1 work or authorise later implementation.
