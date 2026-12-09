# Decisions

| ID | Title | Status | Date | Supersedes | Superseded by | Amends | Amended by | Depends on |
| --- | --- | --- | --- | --- | --- | --- | --- | --- |
| [D-001](D-001-madr-profile-and-decision-governance.md) | Record material decisions with the full Doka MADR profile | implemented | 2026-12-08 | - | - | - | D-023, D-024 | - |
| [D-002](D-002-package-boundaries.md) | Keep a small core separate from EF persistence | superseded | 2026-12-08 | - | D-020 | - | - | - |
| [D-003](D-003-scoped-forests-and-adjacency.md) | Identify each tree with a stable TreeId and optional Scope | implemented | 2026-12-08 | - | - | - | - | - |
| [D-004](D-004-atomic-mutations-and-locks.md) | Serialize writers through typed per-tree registry locks | implemented | 2026-12-08 | - | - | - | - | - |
| [D-005](D-005-database-ordering-and-savechanges.md) | Integrate configured ordering with asynchronous saves | implemented | 2026-12-08 | - | - | - | D-012 | - |
| [D-006](D-006-validation-and-adjacency-repair.md) | Validate iteratively and repair derived structure from adjacency | implemented | 2026-12-08 | - | - | - | - | - |
| [D-007](D-007-atomic-bulk-import.md) | Import a complete branch through EF with bounded structural batches | implemented | 2026-12-08 | - | - | - | - | - |
| [D-008](D-008-provider-neutral-indexes-and-migrations.md) | Keep supporting indexes independent of optional migration adapters | implemented | 2026-12-08 | - | - | - | - | - |
| [D-009](D-009-bounded-diagnostics-and-application-ownership.md) | Expose bounded diagnostics while applications own access and context lifetime | implemented | 2026-12-08 | - | - | - | - | - |
| [D-010](D-010-delete-mapped-table-fragments.md) | Delete every mapped table fragment in bounded batches | implemented | 2026-12-08 | - | - | - | - | - |
| [D-011](D-011-feature-oriented-source-layout.md) | Group hierarchy behavior by feature | implemented | 2026-11-19 | - | - | - | D-012 | - |
| [D-012](D-012-typed-tree-runtime.md) | Carry typed tree identities through feature execution | implemented | 2026-12-09 | - | - | D-005, D-011 | - | - |
| [D-013](D-013-provider-owned-integration-test-projects.md) | Give each database provider its own integration test project | implemented | 2026-12-09 | - | - | - | D-023, D-024, D-025, D-026 | - |
| [D-014](D-014-shared-database-images-and-developer-compose.md) | Share database image pins with optional developer Compose | superseded | 2026-12-09 | - | D-024 | - | - | - |
| [D-015](D-015-benchmarkdotnet-development-measurements.md) | Use BenchmarkDotNet for optional development measurements | implemented | 2026-12-09 | - | - | - | - | - |
| [D-016](D-016-release-candidate-evidence-and-publication.md) | Qualify immutable candidates before operator-controlled publication | implemented | 2026-12-09 | - | - | - | D-021, D-022, D-024 | - |
| [D-017](D-017-madr-profile-and-decision-validation.md) | Validate decision records independently of release qualification | superseded | 2026-12-09 | - | D-024 | - | D-023 | - |
| [D-018](D-018-generic-hierarchy-query-composition.md) | Compose generic hierarchy queries through ordinary EF expressions | implemented | 2026-12-08 | - | - | - | - | - |
| [D-019](D-019-optional-ancestor-index-and-source-binding.md) | Opt into generated ancestor indexes and statement-local source binding | implemented | 2026-12-09 | - | - | - | D-020 | - |
| [D-020](D-020-provider-owned-runtime-packages.md) | Own native integration in four provider packages | implemented | 2026-12-09 | D-002 | - | D-019 | - | - |
| [D-021](D-021-release-lines-and-monotonic-publication.md) | Separate release-line qualification from current publication authority | implemented | 2026-12-09 | - | - | D-016 | D-022, D-024 | - |
| [D-022](D-022-shared-ci-and-release-qualification.md) | Qualify releases through the shared CI workflow | implemented | 2026-12-09 | - | - | D-016, D-021 | D-023, D-024 | - |
| [D-023](D-023-reproducible-engineering-contracts.md) | Keep engineering contracts reproducible at their owning boundaries | implemented | 2026-12-09 | - | - | D-001, D-013, D-017, D-022 | D-024, D-025 | - |
| [D-024](D-024-shared-workflows-replace-repository-tooling.md) | Run verification and releases through the shared workflows | implemented | 2026-12-09 | D-014, D-017 | - | D-001, D-013, D-016, D-021, D-022, D-023 | - | - |
| [D-025](D-025-microsoft-testing-platform-and-coverlet-mtp.md) | Test on the Microsoft Testing Platform with coverlet.MTP | implemented | 2026-12-09 | - | - | D-013, D-023 | - | - |
| [D-026](D-026-parallel-provider-fixtures.md) | Share provider test databases without serializing their test classes | implemented | 2026-12-09 | - | - | D-013 | - | - |

## Relationships

```mermaid
flowchart LR
    D_012["D-012"] -->|amends| D_005["D-005"]
    D_012["D-012"] -->|amends| D_011["D-011"]
    D_020["D-020"] -->|amends| D_019["D-019"]
    D_020["D-020"] -->|supersedes| D_002["D-002"]
    D_021["D-021"] -->|amends| D_016["D-016"]
    D_022["D-022"] -->|amends| D_016["D-016"]
    D_022["D-022"] -->|amends| D_021["D-021"]
    D_023["D-023"] -->|amends| D_001["D-001"]
    D_023["D-023"] -->|amends| D_013["D-013"]
    D_023["D-023"] -->|amends| D_017["D-017"]
    D_023["D-023"] -->|amends| D_022["D-022"]
    D_024["D-024"] -->|amends| D_001["D-001"]
    D_024["D-024"] -->|amends| D_013["D-013"]
    D_024["D-024"] -->|amends| D_016["D-016"]
    D_024["D-024"] -->|amends| D_021["D-021"]
    D_024["D-024"] -->|amends| D_022["D-022"]
    D_024["D-024"] -->|amends| D_023["D-023"]
    D_024["D-024"] -->|supersedes| D_014["D-014"]
    D_024["D-024"] -->|supersedes| D_017["D-017"]
    D_025["D-025"] -->|amends| D_013["D-013"]
    D_025["D-025"] -->|amends| D_023["D-023"]
    D_026["D-026"] -->|amends| D_013["D-013"]
```
