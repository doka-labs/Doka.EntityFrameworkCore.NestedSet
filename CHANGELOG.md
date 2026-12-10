# Changelog

All notable changes to this project are documented in this file. The format follows [Keep a Changelog](https://keepachangelog.com/en/1.1.0/), and versions follow the rules in [Versioning](VERSIONING.md).

## [Unreleased]

## [11.0.0] - 2026-12-10

Version 11.0.0 targets .NET 11 and EF Core 11 across all six packages. The 10.x
line for .NET 10 and EF Core 10 continues on `maintenance/10.x`. Review the
[upgrade notes](docs/guides/upgrading.md#upgrade-from-1041-to-1100).

### Changed

- All six packages target `net11.0`.
- `Doka.EntityFrameworkCore.NestedSet` requires `Microsoft.EntityFrameworkCore`
  and `Microsoft.EntityFrameworkCore.Relational` `[11.0.1,12.0.0)`.
- `Doka.EntityFrameworkCore.NestedSet.MySql` requires
  `Doka.EntityFrameworkCore.MySql` `[11.0.1,11.1.0)`.
- `Doka.EntityFrameworkCore.NestedSet.Postgres` requires
  `Npgsql.EntityFrameworkCore.PostgreSQL` `[11.0.0,12.0.0)`.
- `Doka.EntityFrameworkCore.NestedSet.Sqlite` and
  `Doka.EntityFrameworkCore.NestedSet.SqlServer` require their EF Core provider
  `[11.0.1,12.0.0)`; the SQL Server adapter requires
  `System.Security.Cryptography.Pkcs` from 11.0.1.
- The persistence guard wraps the database service of the provider instead of
  replacing it, so Npgsql 11 still reports serialization failures and
  deadlocks of a save as `DbUpdateConcurrencyException`.
- A hierarchy whose owned types declare a complex property is rejected when
  the model is built, because EF Core 11 cannot query such a property, which
  EF Core 10 could ([dotnet/efcore#33170](https://github.com/dotnet/efcore/issues/33170)).
- `Doka.EntityFrameworkCore.SafeMigrations` 11.0.0 and its four adapters are
  the versions the optional SafeMigrations integration is tested against.
- The tests select SQL Server compatibility level 150 against SQL Server 2019
  and PostgreSQL version 15 against PostgreSQL 15, because EF Core 11 and
  Npgsql 11 assume SQL Server 2022 and PostgreSQL 16.

## [10.4.1] - 2026-12-08

### Added

- MariaDB 12.3 is a new supported database line, tested against MariaDB
  12.3.4.
- MySQL 9.7, MariaDB 10.11 and 11.4, PostgreSQL 15, 16, 18 and 19, and SQL
  Server 2019 and 2025 are new supported database lines, tested against
  MySQL 9.7.4, MariaDB 10.11.20 and 11.4.14, PostgreSQL 15.20, 16.16, 18.7
  and 19.0, and SQL Server 2019 CU32 GDR14 and 2025 CU11 GDR1.

### Changed

- `Doka.EntityFrameworkCore.NestedSet` requires `Microsoft.EntityFrameworkCore`
  and `Microsoft.EntityFrameworkCore.Relational` `[10.0.16,11.0.0)` instead of
  `[10.0.12,11.0.0)`; update a direct EF Core reference of the application into
  that range, see the
  [upgrade notes](docs/guides/upgrading.md#upgrade-from-1040-to-1041).
- `Doka.EntityFrameworkCore.NestedSet.MySql` requires
  `Doka.EntityFrameworkCore.MySql` `[10.7.1,10.8.0)` instead of
  `[10.7.0,10.8.0)`.
- `Doka.EntityFrameworkCore.NestedSet.Postgres` requires
  `Npgsql.EntityFrameworkCore.PostgreSQL` `[10.0.4,11.0.0)` instead of
  `[10.0.3,11.0.0)`.
- `Doka.EntityFrameworkCore.NestedSet.Sqlite` and
  `Doka.EntityFrameworkCore.NestedSet.SqlServer` require their EF Core provider
  `[10.0.16,11.0.0)` instead of `[10.0.13,11.0.0)`.
- `Doka.EntityFrameworkCore.NestedSet.SqlServer` requires
  `System.Security.Cryptography.Pkcs` from 10.0.16 instead of 9.0.21.
- `Doka.EntityFrameworkCore.SafeMigrations` 10.7.4 and its four adapters are
  the versions the optional SafeMigrations integration is tested against.
- The existing supported database lines are tested against MySQL 8.4.13,
  MariaDB 11.8.10, PostgreSQL 17.12 and SQL Server 2022 CU28 GDR1.
- Each package shows its own README and icon on nuget.org, with its features,
  its compatibility, installation, a first hierarchy and examples, and its
  project link leads to the documentation site and its release notes to the
  GitHub release of the version.

## [10.4.0] - 2026-11-21

### Changed

- `Doka.EntityFrameworkCore.NestedSet.MySql` requires Doka `[10.7.0,10.8.0)`
  without adding a direct shipping driver dependency, while .NET 10, EF Core 10
  and the supported database LTS lines stay unchanged, see the
  [compatible upgrade](docs/guides/upgrading.md#upgrade-from-1030-to-1040).
- The optional SafeMigrations integration is qualified with SafeMigrations Core
  and all four adapters at 10.7.3.
- The packages are qualified with MySqlConnector 3.0.0 and EF Core 10.0.15.
- The stable API baselines record the C# 14 extension-block views of the
  operations while retaining the existing static-method contracts and
  operations.

### Fixed

- Query diagnostics preserve the original query error when diagnostic output
  fails, and owned cleanup is protected from cancellation.

## [10.3.0] - 2026-11-06

### Changed

- `Doka.EntityFrameworkCore.NestedSet.MySql` requires Doka `[10.6.4,10.7.0)`,
  while the EF Core and database LTS lines stay unchanged; update all selected
  adapters and the common EF package together.
- The published dependency graph uses SafeMigrations Core and all four
  adapters at 10.7.0.
- `CancellationToken` arguments are required on owned asynchronous operations
  and helpers, which is source-breaking for calls that omitted them; see the
  [upgrade guide](docs/guides/upgrading.md#upgrade-from-1020-to-1030).

### Fixed

- `release-provenance.intoto.jsonl` is the name of the portable signed
  build-provenance release asset, aligned with Doka and SafeMigrations so
  release consumers can discover it, while published releases retain their
  original assets and tagged verification guide.

## [10.2.0] - 2026-11-03

### Added

- `HasTreeRegistryTable(string)` names one hierarchy's typed tree registry
  instead of the generated `DokaNestedSetTrees_<hash>`.
- `HasTreeRegistryTable(string)` names are validated by the providers for
  length and collisions during model finalization.
- `HasTreeRegistryTable(string)` on an existing registry migrates as a
  data-preserving table rename, and existing mappings without the option need
  no migration, see the
  [upgrade guide](docs/guides/upgrading.md#upgrade-from-1010-to-1020).

### Fixed

- Saved insertion relationships are completed with one traversal of the
  identity source, including single-use producers.
- Saved insertion relationships reuse the save guard's exact insertion sets and
  retain only relationship candidates, without a batch buffer on the
  no-relationship path.
- Saved insertion relationships no longer build a duplicate metadata snapshot
  or filtered source/target identity arrays, without changing rollback or error
  precedence.
- Disabled automatic change detection is preserved for ordinary saves,
  coordinated Parent/order changes, and single/bulk/forest facade insertion.
- Explicitly recorded hierarchy changes still coordinate atomically, while
  unrecorded hierarchy edits reject instead of triggering context-wide
  detection.
- Read-only guards retain structural, ordering, navigation, locking, and
  rollback protection without discovering unrelated unmarked snapshot-tracked
  payload.
- Client-side cascading deletion of tracked hierarchy nodes through an ordinary
  principal is rejected before payload SQL, because hierarchy deletion must use
  the facade.
- Saves stay usable after a detached child is removed from a loaded collection.
- Replacement principal instances whose relevant FK values remain unchanged are
  permitted.
- Native reference lookups observe EF tracking without adding entries.
- Matching Parent references and inverse collections are accepted for
  explicitly marked Parent moves, including manual detection.
- Navigation effects are compared with the planned destination, and pending CLR
  graphs and installed relationship snapshots are restored independently after
  failure.
- Prepared external-owner collections stay usable after successful facade
  insertion.
- Manual-detection imports may prepare the complete validated subtree or forest
  collection across batches, while only the active batch may persist and
  foreign or prematurely Added inputs remain rejected.
- Import waves no longer rebuild complete prepared-owner reference sets.
- Import waves reuse tracked-removal scratch and group saved-member collection
  scans per owner within the bounded wave, preserving live callback and FK
  validation.
- Ordinary FK writes are baselined from independent pre-SQL values only after
  provider success, so unmarked payload and command/completion callback edits
  cannot authorize an unsaved relationship.
- Callback-selected relationships are restored after coordinated rollback, and
  actual persisted-FK semantics stay consistent across ordinary and coordinated
  saves.
- Marked Parent moves to tracked targets are accepted when the old parent is
  detached, retaining rejection of unplanned callback changes.
- Coordinated rollback undoes only library-installed native collection
  additions.
- Mixed raw and public FK writes in one callback no longer restore a
  post-callback owner graph as pre-save state, preserving original
  memberships, installed dependent maps, original FK values and explicit
  modification flags.
- Initially unchanged FK relationships are preserved when callbacks move native
  identities and raw-reset their scalars.
- Supplemental recovery keeps original native presence/absence and selected
  list occurrences without erasing unrelated pending CLR edits.
- Verified receipts are retired for idempotent recovery, and unexpected-Parent
  cleanup stays active for supplemental captures.
- Exact native buckets are preserved across required-FK conceptual nulls and
  already divergent raw current values, including first-use native index
  initialization.
- Originally Unchanged table-sharing peers are restored after EF promotes them
  to Modified without property flags.
- Failed OwnsOne and ordinary table-split saves retain their original exception
  and exact pending state, including identical retry.
- Supplemental native collection membership is restored independently from an
  unmarked CLR reorder, even after undoing a saved-member receipt.
- Collection-order reflection is restricted to collection navigations.
- Complete FK capture and recovery resource controls extend to 20,000 members.
- Raw complex references, collection instances and element states are preserved
  when recovering promoted table-sharing peers, including nullable complex-only
  elements and provider-created native entries for raw additions.
- Managed insert rollback also captures the unchanged same-row peers of
  callback writes before EF promotes them.
- EF's native JSON cardinality semantics are kept with manual detection, and no
  context-wide detection or relaxed hierarchy guard is introduced.
- Captured complex containers are restored before ordinal/scalar recovery when a
  save callback removes, clears, nulls, replaces or reorders them.
- Caller instances and independent native current/original slots are preserved,
  including accepted lifecycle changes, pending additions/deletions and repeated
  failure.
- Manual detection and structural guards stay intact, and the topology journal
  is allocated only for entities with complex properties.
- Scalar intent is preserved on native children hidden by raw-null/shortened
  parents, and temporary original/live containers are undone before those
  absent paths are restored.
- Composed nested callback changes and pending Added children are recovered
  without retaining temporary native lane lengths or holes.
- Captured identities, original errors and later detection/retry are preserved,
  and only post-capture cache occurrences are retired when their CLR ancestor
  has disappeared.
- A failed save that restores a pending Deleted complex element below which a
  callback changed the collection no longer causes a process-terminating stack
  overflow.
- Native entries are retired and reinstalled through separate live and captured
  access graphs, including pending Added children of a removed owner and
  whole-entity state transitions.
- Deleted entities whose complex collection elements contain struct references
  are captured.
- Mutable primitive values inside nullable struct references are restored, and
  struct containers are replayed without consulting their caller-defined
  `Equals`.
- Staging field-mapped collections no longer calls caller collection code.
- Recovery covers Deleted elements retained by a resurrected entity, scalars of
  raw CLR elements EF never registered, read-only views with changed backing
  lists, collections replaced behind copying setters and pending writes after a
  callback cleared the change tracker.
- Unnecessary writes to unchanged read-only/immutable collections and copying
  property setters are avoided.
- Struct primitive collections are restored through their EF comparer
  snapshots, including nested and hidden original elements, without replaying
  stale boxes over restored scalar values.
- Proven aligned complex lanes no longer use transient identity maps, and empty
  nested metadata skips recursion, preserving the general divergent-lane
  protocol and unchanged complete capture/recovery allocation ceilings.

## [10.1.0] - 2026-10-29

### Added

- `Doka.EntityFrameworkCore.NestedSet.MySql`, `.Postgres`, `.Sqlite`, and
  `.SqlServer` are shipping adapter packages over one common EF hierarchy
  engine, each owning its native SQL, model/index conventions, registry
  transport, and query integration through direct provider dependencies.
- Independently qualified framework release lines are supported, with
  `main`/10 active and the registered maintenance/preview lines inactive, see
  [release lines](docs/operations/release-lines.md).
- The stable GitHub release marked Latest is promoted monotonically.
- Multiple subtrees, strict ancestors and ancestors-or-self compose through the
  existing scoped, unscoped and exact-tree bindings, preserving source
  occurrences, mapped distances, application filters and mixed-direction
  composition.
- Complete visible paths, any visible ancestor or the nearest candidate can be
  filtered before its value/path checks, without preliminary entity loads or
  fallback to a farther matching owner.
- `HasAncestorIndex()` opts into a generated nonleaf property and additive
  ancestor index, see the
  [capability and workload table](docs/configuration.md#optional-ancestor-index).
- `Doka.EntityFrameworkCore.NestedSet.MySql` uses eligible directly bound public
  Doka source-binding and ordered-join APIs for the ancestor index.
- Schema-only ancestor-index reads on adapters without an optimized reader are
  reported through filterable EF diagnostics, once per actual context.
- The independently synthetic SignalLab and UserGroups samples add connection
  availability, typed tags, event aggregation, global/membership roles,
  ambiguity evidence and bounded supervisor chains, and complete report/chain
  reads share one snapshot.

### Changed

- `UseNestedSets()` is registered inside the native provider callback of the
  installed NestedSet adapter, a breaking change, while model mappings and
  public hierarchy operations stay common; see the
  [upgrade guide](docs/guides/upgrading.md).
- Each NestedSet adapter is bound to the exact common EF package version it was
  built with, so update NestedSet adapters together because their private
  integration contract is not a promise of compatibility with another kernel
  patch.
- `Doka.EntityFrameworkCore.NestedSet.MySql` uses directly typed Doka 10.6.2
  APIs and exact method identities instead of optional reflected Doka feature
  discovery and its options/assembly lookup caches.
- `Doka.EntityFrameworkCore.NestedSet.SqlServer` declares its PKCS security
  floor as `9.0.21` without an arbitrary upper bound, allowing applications to
  use newer compatible framework packages, and the common libraries retain no
  SQL Client dependency.
- `Doka.EntityFrameworkCore.NestedSet.SqlServer` tags public composition
  queries and plans only those commands with
  `OPTION (OPTIMIZE FOR UNKNOWN, MAXDOP 1)` through an adapter-owned command
  interceptor, where neither hint fixes a physical plan and ordinary hierarchy
  reads, mutations and other adapters are unchanged; see
  [SQL Server composition plans](docs/performance.md#sql-server-composition-plans).
- Request-free supervisor projections are reused while per-request
  authorization and deferred source values are preserved.
- The packages are qualified against published Doka 10.6.3, SafeMigrations
  10.6.1 and EF Core 10.0.14, while shipping EF compatibility ranges and
  database LTS lines stay unchanged, see the
  [qualification boundary](docs/support-and-qualification.md#evidence-boundaries).
- The supported engine lines are tested against MySQL 8.4.13 and SQL Server
  2022 CU27-GDR1.
- The SignalLab sample uses a self-contained fictional acquisition model and
  normalizes distinct pulse, sweep and burst event formats through explicit
  projections, retaining independent event identity, path/owner semantics and
  streaming results.

### Removed

- `DbContextOptionsBuilder.UseNestedSets()` is removed, a breaking change;
  install the selected NestedSet adapter and call `UseNestedSets()` inside its
  native provider callback, see the [upgrade guide](docs/guides/upgrading.md).

### Fixed

- `Doka.EntityFrameworkCore.NestedSet.SqlServer` fences row-independent
  long-path failures behind an `OFFSET 0` boundary and tests each path through a
  scalar `TOP(1)` lookup.
- Unresolved supervisor markers are separated from complete unique-person
  evidence.
- The UserGroups sample fences its supervisor witnesses behind `OFFSET 0` on SQL
  Server and, for single-group rules, groups each origin's marker with its
  witness occurrences instead of joining origins to witnesses.
- `Doka.EntityFrameworkCore.NestedSet.SqlServer` projects the nearest decision
  once in equivalent descending coordinate order.
- `Doka.EntityFrameworkCore.NestedSet.SqlServer` drives strict ancestors from
  visible nonleaf owners into one fenced `Left` range each, and fences
  independent fact selections by node key before inclusive ancestor ranges.
- `Doka.EntityFrameworkCore.NestedSet.SqlServer` preserves owned
  auto-includes, collection DTO identifiers and equal-bound owner occurrences
  without a global owner window.
- `Doka.EntityFrameworkCore.NestedSet.Postgres` selects the nearest-owner
  decision once while preserving `Depth` ordering, rejection without fallback
  and complete-path validation.
- `Doka.EntityFrameworkCore.NestedSet.Postgres` guards broad payload joins with
  actual native work to prevent quadratic rescans.
- Portable complete-path proofs are preserved through exact visible parent
  existence per child.
- Eligible strict ancestor owners are bounded by a shared selected source and
  the existing structural index, without requiring generated ancestor schema.
- Matched identities are completed before payload hydration on known MySQL for
  repeated direction changes, while MariaDB retains source-only binding.
- The complete walk bag is preserved through the required public provider APIs.
- Portable strategies are preserved for ineligible sources, model filters,
  exact identities, containment, and mapped endpoint checks.
- Supervisor source selection stays selective through necessary membership
  witnesses, then rejoins the original authorized users and groups before
  candidate decisions, preserving membership validity, visibility, source
  status, and occurrence evidence.
- Supplementary characters are counted correctly for known Doka/Npgsql
  character mappings after conversion.
- Malformed surrogate sequences are rejected before registry commands,
  preserving binary byte limits and conservative custom mappings.
- Assigned property-bag keys are recognized using their raw EF sentinel.
- Failed single and bulk insertions restore absent dictionary keys separately
  from present null/default values while retaining unrelated application
  payload.
- Overflow-safe nonleaf classification is preserved at `Int64.MaxValue`,
  including representable malformed split intervals, without changing mutation
  arithmetic.

## [10.0.0] - 2026-10-09

First stable contract for `Doka.NestedSet` and
`Doka.EntityFrameworkCore.NestedSet`, targeting .NET 10 and EF Core 10.
It includes the hierarchy, query, mutation, ordering, bulk-import, maintenance,
and diagnostics APIs introduced in `10.0.0-rc.1`, with the corrections below.
Both packages share the same stable version and reviewed API contract.

### Added

- The optional SafeMigrations 10.4.9 integration supports SQL Server for `dbo`
  and explicit schemas, with generated tooling registration, index apply/replay
  and drift rejection, and CHECK creation, trust, and data-proof boundaries,
  while ordinary EF migrations and shipping dependencies remain unchanged.
- The optional SafeMigrations integration on SQL Server verifies generated
  Int32-to-Int64 upgrades and valid populated integer CHECKs, rejects invalid
  rows with complete upgrade rollback, and preserves Int64 schemas on refused
  narrowing even when rows fit Int32.

### Changed

- `Doka.NestedSet` and `Doka.EntityFrameworkCore.NestedSet` use `10.0.0` as the
  shared package version without a prerelease suffix, with the reviewed public
  API contract established in both shipped baselines.
- The optional SafeMigrations integration is qualified with adapters 10.4.9
  instead of 10.4.5, verifying PostgreSQL's canonical Parent and TreeId
  null-filter indexes through creation, preflight, replay, catalog comparison,
  and drift rejection without changing the ordinary migration path.

### Fixed

- Mixed TPH/TPT parent and ordering changes are coordinated through the
  configured hierarchy owner, including sibling derived types and tracked
  descendants.
- Principal database collation is preserved for converted string-backed
  NodeKeys when resolving Parent links in queries and structural operations.
- Absent nullable Parents are projected without materializing a converted
  default value key from SQL NULL, including custom value-type keys at tree
  roots.
- SQLite repair and bulk-finalization batches stay on unique-key lookups without
  requiring manually collected optimizer statistics, while retaining exact Scope
  and TreeId membership checks.
- Untouched PostgreSQL indexes are specialized with TreeId and nullable-Parent
  predicates so FK principal checks cannot scan generated scope-leading tree
  paths during large atomic imports.
- PostgreSQL index specialization preserves application-owned metadata, and
  scaffolded index rebuilds need review as described in the migration guide.
- Generated concurrency tokens declared only on derived types are refreshed for
  coordinated saves, structural mutations, and base-facade single/bulk inputs.
- Bulk final refresh no longer retains detached EF entries, and native rollback
  coordinates are stored without per-coordinate boxes.
- Never-staged generated input values are preserved after early bulk failure,
  and callback changes to assigned import keys are rejected before they replace
  rollback identity snapshots.
- Assigned and generated single-insert key changes are rejected before callbacks
  can hide them through EF acceptance.
- Failed insertion graphs are restored and release their exact native
  reference, identity, and dependent-map memberships without clearing unrelated
  application tracking.
- Single-insert detachment completes before commit or caller savepoint release,
  restoring generated root and owned payload values, owned keys, and ownership
  foreign keys after failure while preserving ordinary payload and business
  foreign-key edits.
- `UseNestedSets()` validates insertion's EF reflection contract once at
  registration, reporting incompatible framework members before a context
  performs writes.
- Unchanged scalar insertion identity snapshots and foreign-key vectors are
  reused through typed comparisons, retaining mutable-key snapshots and every
  callback-boundary verification.
- Typed insertion comparisons extend to identity matching and detach
  preparation, preserving installed relationship snapshots and comparer null
  semantics.
- Dependent-bucket storage is allocated only when used, and exact framework
  signatures are validated at registration without compiling unused probe
  operations.
- Tracked structural/token refresh is shared through the exact EF entry identity
  without redundant key arrays or unused update adapters.
- A single imported tree no longer builds duplicate forest-wide identity
  indexes.
- Cross-tree reference/key rejection stays before database work, and its
  validation indexes are released before entering the asynchronous mutation
  boundary.

## [10.0.0-rc.1] - 2026-10-01

First release candidate of `Doka.NestedSet` and
`Doka.EntityFrameworkCore.NestedSet` for .NET 10 and EF Core 10. This prerelease
precedes the initial stable `10.0.0`; no stable compatibility baseline has been
published yet.

### Added

- `Doka.NestedSet` is an EF-independent package with
  `INestedSetNode<TNodeKey, TTreeId>`, its scoped counterpart, validated bounds,
  and in-memory ancestor/descendant predicates.
- `Doka.EntityFrameworkCore.NestedSet` provides fluent mapping for NodeKey,
  stable TreeId, optional Scope, Parent, bounds, depth, and dense sibling
  position on existing entities.
- Hierarchies have one root per TreeId, independent coordinates across trees,
  complete-tree lookup from any node, and composable tree, subtree, child,
  descendant, ancestor, and parent queries.
- Hierarchies support transactional root/child/before/after insertion, subtree
  movement, single-node deletion with child promotion, and subtree deletion.
- Sibling ordering supports declarative ascending/descending compound order,
  stable key tie breaking, strict placement, optional manual overrides, and
  automatic async `SaveChanges` reordering when an order field or parent
  changes.
- Atomic forest and subtree import supports assigned or generated keys,
  complete-input validation, rollback restoration, and one reserved interval.
- Hierarchy failures are typed, with detailed validation issues,
  adjacency-based rebuild, activity/metric instrumentation, a context-bound
  hierarchy facade, and custom context save integration.
- `ConcurrentTreeIdentity` distinguishes a concurrent pre-lock anchor tree
  change, while truly absent anchors stay `NodeNotFound`.
- A typed per-tree registry provides independent server-side tree locks and
  lifecycle state, while SQLite retains its database-writer boundary.
- Ordinary EF migrations and physical indexes are supported for Doka
  MySQL/MariaDB, PostgreSQL, SQLite, and SQL Server.
- The optional SafeMigrations 10.4.5 integration is tested for MySQL/MariaDB,
  PostgreSQL, and SQLite without making SafeMigrations a runtime prerequisite.
- Runnable hierarchy, aggregation, and tenant user-group samples include role
  and privilege relationships owned by the application.
- Each package ships XML documentation and a validated per-package SPDX 2.2
  SBOM.
- Releases carry signed provenance and signed SBOM attestations, published
  packages pass repository-signature verification with public package/symbol
  readback, and the GitHub release is immutable.
- MySQL 8.4, MariaDB 11.8, PostgreSQL 17, and SQL Server 2025 are the tested
  database lines.
- Task-oriented product, configuration, ordering, migration, transaction,
  diagnostics, performance, deployment, security, and release documentation is
  available.
- Security documentation includes a threat model, an assurance case, and an
  OpenSSF evidence mapping.
- OpenSSF Best Practices project 15143 has complete Passing evidence, including
  secure-development guidance and measured branch coverage, and its badge
  remains a self-assessment, not a certification.

### Changed

- `NestedSet<TEntity>` is required for hierarchy insertion and deletion,
  because direct `DbSet<TEntity>.Add` and `Remove` do not coordinate bounds,
  registry state, or tree locks and are rejected by the save guard.
- `UseNestedSets()` must be called on the context options to install the model
  conventions, provider capabilities, save guard, and persistence boundary,
  because mapping alone is not sufficient.
- `UseNestedSets()` rejects a provider-specific `IDatabase` service.
- Registry table names derive from physical hierarchy identifiers instead of
  the CLR entity name, so existing development databases using the earlier
  naming rule need a data-preserving registry table rename; see
  [migration guidance](docs/guides/migrations.md).
- SQL Server caller transactions with `XACT_ABORT ON` fail before a hierarchy
  write with `InvalidTransaction`; use `SET XACT_ABORT OFF` when the library
  must preserve earlier caller work through a savepoint.
- Hierarchy writes use set-based scoped range updates, bounded structural
  projections, cached model metadata, iterative traversal, changed-interval
  refresh, and bounded rebuild batches.
- Scoped and ordered queries preserve native provider key and collation
  equality, including compiled-model metadata.
- Save planning keeps converted Scope and TreeId identities separate, insertion
  rejects callback changes to stored Scope, TreeId, and Parent values, and
  refresh verifies imported NodeKeys by provider value.
- Coordinated saves recheck changed node tree identities under their locks and
  reuse their transaction for Parent moves without nested lock acquisition.
- Ordered saves refresh tracked structure by the complete Scope and NodeKey
  identity, including converted keys and tracked scope aliases; resolve changed
  ordered identities in bounded key batches so large saves stay below provider
  parameter limits; and apply the locked-tree filter once per tracked capture
  rowset.
- Individual hierarchy inserts avoid redundant change detection and unrelated
  entity-entry allocations while retaining callback guards.
- Managed insert plans are validated once at EF's relational persistence step
  after every save callback, without per-command interception; ordinary audit
  and outbox writes are allowed in the same save; and their accepted tracker
  state is restored when a later insertion step rolls back.
- Parent and structural changes on derived TPH and TPT entity types are guarded
  through their base hierarchy mapping.
- Wide multi-tree lock ordering uses a single JSON rowset parameter, and full
  validation retains bounded samples with complete typed issue counts.

[Unreleased]: https://github.com/doka-labs/Doka.EntityFrameworkCore.NestedSet/compare/v11.0.0...HEAD
[11.0.0]: https://github.com/doka-labs/Doka.EntityFrameworkCore.NestedSet/compare/v10.4.1...v11.0.0
[10.4.1]: https://github.com/doka-labs/Doka.EntityFrameworkCore.NestedSet/compare/v10.4.0...v10.4.1
[10.4.0]: https://github.com/doka-labs/Doka.EntityFrameworkCore.NestedSet/compare/v10.3.0...v10.4.0
[10.3.0]: https://github.com/doka-labs/Doka.EntityFrameworkCore.NestedSet/compare/v10.2.0...v10.3.0
[10.2.0]: https://github.com/doka-labs/Doka.EntityFrameworkCore.NestedSet/compare/v10.1.0...v10.2.0
[10.1.0]: https://github.com/doka-labs/Doka.EntityFrameworkCore.NestedSet/compare/v10.0.0...v10.1.0
[10.0.0]: https://github.com/doka-labs/Doka.EntityFrameworkCore.NestedSet/compare/v10.0.0-rc.1...v10.0.0
[10.0.0-rc.1]: https://github.com/doka-labs/Doka.EntityFrameworkCore.NestedSet/releases/tag/v10.0.0-rc.1
