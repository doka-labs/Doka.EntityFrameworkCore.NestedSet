# Limitations

## Inventory by responsibility

### NestedSet

| Limitation | Effect | Details |
| --- | --- | --- |
| Trees only | A node has at most one parent; graphs with several parents or cycles cannot be stored | [Hierarchy model](hierarchy-model.md) |
| No trimming or NativeAOT | `Doka.EntityFrameworkCore.NestedSet` and its adapters are not qualified for `PublishTrimmed` or `PublishAot`; compiled models cover normal .NET execution only | [Trimming and deployment](architecture.md#trimming-and-deployment) |
| Facade for structural changes | `DbSet.Add` and `Remove` of a hierarchy node, and Parent or ordering changes outside a coordinated save, are rejected before SQL | [Queries and mutations](guides/queries-and-mutations.md) |
| Asynchronous structural work | Synchronous saves accept payload changes and reject hierarchy work that needs coordination | [SaveChanges integration](configuration.md#savechanges-integration) |
| Manual change detection | With `AutoDetectChangesEnabled = false`, unmarked hierarchy edits are rejected and unmarked payload is not discovered | [Manual change detection](configuration.md#manual-change-detection) |
| Writes serialize per tree | Writers of one TreeId wait for each other; a permanently hot, very large tree is a serialized write partition | [Transactions and locking](transactions-and-locking.md) |
| Write amplification | An insert or move can shift the coordinates of a suffix of the tree | [Performance and capacity](performance.md#cost-model) |
| Deleted TreeIds stay reserved | A TreeId of a deleted tree is reused only after `PurgeTreeIdAsync` | [Queries and mutations](guides/queries-and-mutations.md#delete-nodes-and-trees) |
| Registry name changes migrate | Naming an existing registry with `HasTreeRegistryTable` needs a reviewed data-preserving migration | [Migrations and indexes](guides/migrations.md#explicit-registry-table-name) |
| Optimized ancestor readers on MySQL and MariaDB only | `HasAncestorIndex()` adds schema on every provider; its indexed readers run only through the MySQL adapter | [Current query capabilities](configuration.md#current-query-capabilities) |
| Identity length units | Binary values count bytes, known Doka and Npgsql character mappings count Unicode scalar values, all other mappings count UTF-16 code units; malformed surrogate pairs are rejected and no normalization happens | [Required structural roles](configuration.md#required-structural-roles) |
| No universal size limits | No maximum tree size, latency or throughput is promised; bulk and rebuild document their batches and memory | [Performance and capacity](performance.md#capacity-targets) |

### EF Core and the providers

| Limitation | Effect | Details |
| --- | --- | --- |
| Pomelo is not supported | MySQL and MariaDB work through `Doka.EntityFrameworkCore.MySql` only | [Support and qualification](support-and-qualification.md#platform-matrix) |
| One adapter per context | A context selects exactly one NestedSet adapter in its provider callback; adapters are not selected globally | [Upgrade between versions](guides/upgrading.md#move-registration-into-the-provider-callback) |
| SQLite writes one at a time | SQLite serializes all writers of a database; independent TreeIds give no independent write lanes | [Provider lock behavior](transactions-and-locking.md#provider-lock-behavior) |
| SQL Server savepoints need MARS off | EF Core creates no savepoint when Multiple Active Result Sets is enabled, so a caller transaction with MARS is rejected | [Transaction ownership](transactions-and-locking.md#transaction-ownership) |
| SQL Server `XACT_ABORT ON` | A caller transaction with `SET XACT_ABORT ON` is rejected before a hierarchy write | [Transaction ownership](transactions-and-locking.md#transaction-ownership) |
| SQL Server on x64 only | Microsoft supports SQL Server containers on x64; the tests count only there | [Support and qualification](support-and-qualification.md#platform-matrix) |
| MariaDB 10.11 join order | The optimizer before MariaDB 11.0 can join a merged application source once per source row; results stay correct, but the work bound of the UserGroups supervisor profile is not asserted on that line | [Provider plan boundaries](performance.md#provider-plan-boundaries) |
| Retrying execution strategies | A retrying strategy must own the complete caller transaction inside its delegate; a transaction outside it is rejected | [Retrying execution strategies](transactions-and-locking.md#retrying-execution-strategies) |
| Complex properties of owned types | EF Core 11 cannot query complex properties of owned types, which EF Core 10 could; NestedSet 11.x rejects a hierarchy whose owned types declare one. Support returns with EF Core 12 | [dotnet/efcore#33170](https://github.com/dotnet/efcore/issues/33170), [upgrade to 11.0.0](guides/upgrading.md#upgrade-from-1041-to-1100) |
| Split and TPT deletes | Hierarchies mapped to several tables delete in bounded key batches instead of one statement | [Performance and capacity](performance.md#cost-model) |

### The application

| Limitation | Effect | Details |
| --- | --- | --- |
| Authorization | NestedSet does not decide which caller may use a Scope, TreeId or operation | [Security design](security/security-design.md#unauthorized-hierarchy-changes) |
| Other writers | Raw SQL, triggers, scripts and other ORMs that write the hierarchy columns bypass the lock and can corrupt a tree | [Deployment and recovery](runbooks/deployment-and-recovery.md#structural-corruption) |
| Unknown commit outcome | A connection failure during commit can leave the result unknown; the application reconciles it from a new context | [Deployment and recovery](runbooks/deployment-and-recovery.md#unknown-commit-outcome) |
| Domain rules | Roles, privileges, aggregation and other business rules on a hierarchy belong to the application, as the samples show | [Samples](../samples/README.md) |
| Resource limits | The application limits request sizes, sets timeouts and authorizes maintenance operations | [Denial of service](security/security-design.md#denial-of-service) |

## Maintenance contract

A limitation is added in the pull request that introduces or discovers it,
changed when its effect changes, and removed in the pull request that lifts
it, together with the changelog entry. A limitation of a dependency is listed
only while it affects the documented NestedSet behavior.

## Primary sources

- [EF Core: Transactions and savepoints](https://learn.microsoft.com/ef/core/saving/transactions)
- [EF Core: Connection resiliency](https://learn.microsoft.com/ef/core/miscellaneous/connection-resiliency)
- [EF Core: NativeAOT and precompiled queries](https://learn.microsoft.com/ef/core/performance/nativeaot-and-precompiled-queries)
- [.NET: Prepare libraries for trimming](https://learn.microsoft.com/dotnet/core/deploying/trimming/prepare-libraries-for-trimming)
- [SQLite: Isolation](https://www.sqlite.org/isolation.html)
- [SQL Server: SET XACT_ABORT](https://learn.microsoft.com/sql/t-sql/statements/set-xact-abort-transact-sql)
