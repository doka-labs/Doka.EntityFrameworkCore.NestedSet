# Architecture

## System context

```mermaid
flowchart LR
  accTitle: System context
  accDescr: The shipped packages and the registry packages each takes directly.
  pkg_Doka_EntityFrameworkCore_NestedSet["Doka.EntityFrameworkCore.NestedSet"]
  pkg_Doka_EntityFrameworkCore_NestedSet_MySql["Doka.EntityFrameworkCore.NestedSet.MySql"]
  pkg_Doka_EntityFrameworkCore_NestedSet_Postgres["Doka.EntityFrameworkCore.NestedSet.Postgres"]
  pkg_Doka_EntityFrameworkCore_NestedSet_SqlServer["Doka.EntityFrameworkCore.NestedSet.SqlServer"]
  pkg_Doka_EntityFrameworkCore_NestedSet_Sqlite["Doka.EntityFrameworkCore.NestedSet.Sqlite"]
  pkg_Doka_NestedSet["Doka.NestedSet"]
  reg_Doka_EntityFrameworkCore_MySql(["Doka.EntityFrameworkCore.MySql"])
  reg_Microsoft_EntityFrameworkCore(["Microsoft.EntityFrameworkCore"])
  reg_Microsoft_EntityFrameworkCore_Relational(["Microsoft.EntityFrameworkCore.Relational"])
  reg_Microsoft_EntityFrameworkCore_SqlServer(["Microsoft.EntityFrameworkCore.SqlServer"])
  reg_Microsoft_EntityFrameworkCore_Sqlite(["Microsoft.EntityFrameworkCore.Sqlite"])
  reg_Npgsql_EntityFrameworkCore_PostgreSQL(["Npgsql.EntityFrameworkCore.PostgreSQL"])
  reg_System_Security_Cryptography_Pkcs(["System.Security.Cryptography.Pkcs"])
  pkg_Doka_EntityFrameworkCore_NestedSet --> reg_Microsoft_EntityFrameworkCore
  pkg_Doka_EntityFrameworkCore_NestedSet --> reg_Microsoft_EntityFrameworkCore_Relational
  pkg_Doka_EntityFrameworkCore_NestedSet_MySql --> reg_Doka_EntityFrameworkCore_MySql
  pkg_Doka_EntityFrameworkCore_NestedSet_Postgres --> reg_Npgsql_EntityFrameworkCore_PostgreSQL
  pkg_Doka_EntityFrameworkCore_NestedSet_SqlServer --> reg_Microsoft_EntityFrameworkCore_SqlServer
  pkg_Doka_EntityFrameworkCore_NestedSet_SqlServer --> reg_System_Security_Cryptography_Pkcs
  pkg_Doka_EntityFrameworkCore_NestedSet_Sqlite --> reg_Microsoft_EntityFrameworkCore_Sqlite
```

The packages are libraries inside the process of an application. EF Core owns
the model, change tracking, query translation, migrations and the connection;
the selected EF Core provider owns the wire protocol and the SQL dialect; the
database owns isolation, locking and collation. NestedSet owns the hierarchy:
the structural roles of an entity, the typed tree registry, the queries that
stay inside one tree, the mutations that keep bounds, depth and position
consistent, and validation and rebuild.

## Shipped packages

| Package | Responsibility |
| --- | --- |
| `Doka.NestedSet` | The database-independent contracts: the node interfaces, `NestedSetBounds` and the in-memory ancestor and descendant predicates. |
| `Doka.EntityFrameworkCore.NestedSet` | The common EF Core engine: fluent mapping and model conventions, the typed tree registry, the context-bound facade with its queries, query composition, mutations, ordering, coordinated saves, bulk import, validation and rebuild, transactions and locks, typed failures and diagnostics. |
| `Doka.EntityFrameworkCore.NestedSet.MySql` | The MySQL and MariaDB adapter on `Doka.EntityFrameworkCore.MySql`: native SQL, model and index conventions, registry transport and query integration. |
| `Doka.EntityFrameworkCore.NestedSet.Postgres` | The PostgreSQL adapter on `Npgsql.EntityFrameworkCore.PostgreSQL`, with the same responsibilities. |
| `Doka.EntityFrameworkCore.NestedSet.Sqlite` | The SQLite adapter on `Microsoft.EntityFrameworkCore.Sqlite`, with the same responsibilities. |
| `Doka.EntityFrameworkCore.NestedSet.SqlServer` | The SQL Server adapter on `Microsoft.EntityFrameworkCore.SqlServer`, with the same responsibilities and the plan hints of composed queries. |

## Runtime composition

An application calls `UseNestedSets()` of its adapter inside the callback of
its EF Core provider, for example `mysql => mysql.UseNestedSets()`. The call
adds an immutable options extension that selects the adapter; EF Core creates
the shared conventions, the typed tree registry, the save guard, the
relational persistence boundary, the diagnostics and the native services of
the adapter in its internal service provider, with the lifetime of the
context's services. Registration is idempotent and validates once, before a
context writes, that the loaded EF Core assembly has the members the engine
depends on.

`HasNestedSet(...)` in an `IEntityTypeConfiguration<TEntity>` maps the
structural roles. The finalized model carries the derived indexes, the typed
registry entity of each hierarchy and the cached metadata of the roles; no
mapping is resolved per request.

`context.NestedSet<TEntity>()` creates a facade bound to that context.
`ForScope(...)` binds a Scope and `InTree(...)` a TreeId; the facades hold no
connection, no transaction and no tracked entities of their own, and they live
as long as the application keeps them. Queries are deferred EF Core queries.
A mutation runs inside a transaction it owns or inside a savepoint of the
caller's transaction, and releases everything it acquired before it returns.

The adapters use internal members of the common package, which therefore
exposes them through `InternalsVisibleTo`; this is why every adapter depends
on exactly its version.

## Query flow

```mermaid
sequenceDiagram
    accTitle: Query flow
    accDescr: How an anchor-based query stays inside one tree and runs as one ordinary EF Core query.
    participant App as Application
    participant Facade as NestedSet facade
    participant Ef as EF Core
    participant Database
    App->>Facade: AncestorsOf(nodeKey) and LINQ operators
    Facade-->>App: deferred IQueryable bound to Scope and TreeId
    App->>Ef: terminal operation with a cancellation token
    Ef->>Database: one SQL statement
    Database-->>Ef: rows
    Ef-->>App: results, not tracked by default
```

1. The facade builds an expression that resolves the TreeId and the bounds of
   the anchor and filters every result by Scope, TreeId and bounds in the same
   statement.
2. The application adds filters, projections and its terminal operation;
   query filters of the application stay active.
3. EF Core translates and executes the query; the adapter contributes its
   native translations.

## Mutation flow

```mermaid
sequenceDiagram
    accTitle: Mutation flow
    accDescr: How a structural mutation locks its tree and changes the hierarchy inside one transaction or savepoint.
    participant App as Application
    participant Executor as Mutation executor
    participant Registry as Tree registry
    participant Database
    App->>Executor: MoveToAsync(nodeKey, parentKey, token)
    Executor->>Database: begin a transaction or a savepoint
    Executor->>Registry: lock the registry rows of the affected trees
    Executor->>Database: set-based range, adjacency and payload writes
    Executor->>Database: commit or release the savepoint
    Executor-->>App: refreshed tracked entities
```

1. The executor validates the transaction state and the retry boundary of the
   caller and starts a transaction or a savepoint.
2. It locks the registry rows of every affected tree in database order.
3. It reads the current structure under the lock and writes the range shifts,
   the adjacency, the depth and the positions with set-based statements.
4. It commits its own transaction or releases the savepoint, refreshes
   tracked entities and restores them on failure.

## Coordinated save flow

```mermaid
sequenceDiagram
    accTitle: Coordinated save flow
    accDescr: How a coordinated SaveChanges applies tracked Parent and ordering changes together with the payload.
    participant App as Application
    participant Save as Coordinated save
    participant Ef as EF Core
    participant Database
    App->>Save: SaveChangesAsync(token)
    Save->>Save: capture hierarchy candidates and tracker state
    Save->>Database: lock the affected trees
    Save->>Ef: save the payload
    Save->>Database: apply moves and reorder siblings
    Save-->>App: saved, or restored tracker state on failure
```

1. `SaveNestedSetChangesAsync` or `NestedSetDbContext` finds tracked Parent
   and ordering changes; without them the save is an ordinary EF Core save.
2. It captures the tracker state, locks the affected trees and saves the
   payload through EF Core inside the same transaction.
3. It applies the Parent moves and the sibling reordering and refreshes the
   structural values.
4. On failure it rolls back and restores the captured tracker state. Without
   the coordinated save, the save guard rejects Parent and ordering changes
   before SQL.

## Maintenance flow

```mermaid
sequenceDiagram
    accTitle: Maintenance flow
    accDescr: How validation and rebuild inspect one tree and repair derived values from the adjacency.
    participant App as Application
    participant Tree as Tree facade
    participant Database
    App->>Tree: ValidateAsync(level, token)
    Tree->>Database: read the structural projection
    Tree-->>App: validation report
    App->>Tree: RebuildAsync(token)
    Tree->>Database: lock the tree and write bounded repair batches
```

1. Validation reads the structural roles of one tree and checks every
   invariant iteratively; the report holds counts per code and a bounded
   number of keys.
2. A rebuild plan derives bounds and depth from Parent and Position and
   reports whether the adjacency is repairable.
3. A rebuild locks the tree and writes the derived values in bounded batches
   inside one transaction.

## Cross-cutting boundaries

### Security and privacy

Scope and TreeId bind every query and mutation, values stay parameters and
telemetry carries no identifiers; see
[Security design](security/security-design.md).

### Diagnostics

Failures carry a stable `NestedSetErrorCode`, and operations emit bounded
activities and metrics; see [Diagnostics and observability](diagnostics.md).

### Trimming and deployment

`Doka.EntityFrameworkCore.NestedSet` and its adapters support neither
`PublishTrimmed` nor `PublishAot`; see [Limitations](limitations.md).

## Verification architecture

The shared database cases live in a library without a provider; each provider
test project runs them against its own database next to the cases of that
provider only. The core, unit and benchmark tests need no database server,
the sample tests run each sample against a MariaDB server they start in
Docker, and a package consumer test project builds applications against the
packed packages.

### Source responsibilities

#### Doka.NestedSet

```mermaid
flowchart LR
  accTitle: Areas of Doka.NestedSet
  accDescr: The areas of Doka.NestedSet and which area depends on which.
  area__root_["(root)"]
```

| Area | Uses |
| --- | --- |
| `(root)` | - |

| Area | Decisions |
| --- | --- |
| `(root)` | [D-002](decisions/D-002-package-boundaries.md) |

#### Doka.EntityFrameworkCore.NestedSet

```mermaid
flowchart LR
  accTitle: Areas of Doka.EntityFrameworkCore.NestedSet
  accDescr: The areas of Doka.EntityFrameworkCore.NestedSet and which area depends on which.
  area__root_["(root)"]
  area_Configuration["Configuration"]
  area_Diagnostics["Diagnostics"]
  area_Errors["Errors"]
  area_Execution["Execution"]
  area_Features["Features"]
  area_Infrastructure["Infrastructure"]
  area_Mapping["Mapping"]
  area_Properties["Properties"]
  area_Providers["Providers"]
  area_Shared["Shared"]
  area_Storage["Storage"]
  area__root_ --> area_Features
  area__root_ --> area_Mapping
  area__root_ --> area_Shared
  area_Configuration --> area_Infrastructure
  area_Configuration --> area_Mapping
  area_Configuration --> area_Providers
  area_Diagnostics --> area_Errors
  area_Diagnostics --> area_Features
  area_Diagnostics --> area_Providers
  area_Execution --> area_Diagnostics
  area_Execution --> area_Errors
  area_Execution --> area_Features
  area_Execution --> area_Infrastructure
  area_Execution --> area_Mapping
  area_Execution --> area_Providers
  area_Execution --> area_Storage
  area_Features --> area__root_
  area_Features --> area_Configuration
  area_Features --> area_Diagnostics
  area_Features --> area_Errors
  area_Features --> area_Execution
  area_Features --> area_Infrastructure
  area_Features --> area_Mapping
  area_Features --> area_Providers
  area_Features --> area_Shared
  area_Features --> area_Storage
  area_Infrastructure --> area_Configuration
  area_Infrastructure --> area_Execution
  area_Infrastructure --> area_Features
  area_Infrastructure --> area_Mapping
  area_Infrastructure --> area_Providers
  area_Mapping --> area_Configuration
  area_Mapping --> area_Infrastructure
  area_Mapping --> area_Providers
  area_Mapping --> area_Storage
  area_Providers --> area_Execution
  area_Providers --> area_Mapping
  area_Providers --> area_Storage
  area_Shared --> area_Errors
  area_Shared --> area_Storage
  area_Storage --> area_Diagnostics
  area_Storage --> area_Errors
  area_Storage --> area_Execution
  area_Storage --> area_Mapping
  area_Storage --> area_Providers
```

| Area | Uses |
| --- | --- |
| `(root)` | `Features`, `Mapping`, `Shared` |
| `Configuration` | `Infrastructure`, `Mapping`, `Providers` |
| `Diagnostics` | `Errors`, `Features`, `Providers` |
| `Errors` | - |
| `Execution` | `Diagnostics`, `Errors`, `Features`, `Infrastructure`, `Mapping`, `Providers`, `Storage` |
| `Features` | `(root)`, `Configuration`, `Diagnostics`, `Errors`, `Execution`, `Infrastructure`, `Mapping`, `Providers`, `Shared`, `Storage` |
| `Infrastructure` | `Configuration`, `Execution`, `Features`, `Mapping`, `Providers` |
| `Mapping` | `Configuration`, `Infrastructure`, `Providers`, `Storage` |
| `Properties` | - |
| `Providers` | `Execution`, `Mapping`, `Storage` |
| `Shared` | `Errors`, `Storage` |
| `Storage` | `Diagnostics`, `Errors`, `Execution`, `Mapping`, `Providers` |

| Area | Decisions |
| --- | --- |
| `(root)` | [D-002](decisions/D-002-package-boundaries.md), [D-003](decisions/D-003-scoped-forests-and-adjacency.md), [D-009](decisions/D-009-bounded-diagnostics-and-application-ownership.md), [D-011](decisions/D-011-feature-oriented-source-layout.md), [D-012](decisions/D-012-typed-tree-runtime.md), [D-020](decisions/D-020-provider-owned-runtime-packages.md) |
| `Configuration` | [D-008](decisions/D-008-provider-neutral-indexes-and-migrations.md), [D-012](decisions/D-012-typed-tree-runtime.md), [D-019](decisions/D-019-optional-ancestor-index-and-source-binding.md) |
| `Diagnostics` | [D-009](decisions/D-009-bounded-diagnostics-and-application-ownership.md), [D-019](decisions/D-019-optional-ancestor-index-and-source-binding.md) |
| `Errors` | - |
| `Execution` | [D-004](decisions/D-004-atomic-mutations-and-locks.md), [D-005](decisions/D-005-database-ordering-and-savechanges.md), [D-007](decisions/D-007-atomic-bulk-import.md), [D-012](decisions/D-012-typed-tree-runtime.md) |
| `Features` | [D-003](decisions/D-003-scoped-forests-and-adjacency.md), [D-004](decisions/D-004-atomic-mutations-and-locks.md), [D-005](decisions/D-005-database-ordering-and-savechanges.md), [D-006](decisions/D-006-validation-and-adjacency-repair.md), [D-007](decisions/D-007-atomic-bulk-import.md), [D-010](decisions/D-010-delete-mapped-table-fragments.md), [D-011](decisions/D-011-feature-oriented-source-layout.md), [D-012](decisions/D-012-typed-tree-runtime.md), [D-018](decisions/D-018-generic-hierarchy-query-composition.md), [D-019](decisions/D-019-optional-ancestor-index-and-source-binding.md) |
| `Infrastructure` | [D-003](decisions/D-003-scoped-forests-and-adjacency.md), [D-004](decisions/D-004-atomic-mutations-and-locks.md), [D-020](decisions/D-020-provider-owned-runtime-packages.md) |
| `Mapping` | [D-005](decisions/D-005-database-ordering-and-savechanges.md), [D-012](decisions/D-012-typed-tree-runtime.md), [D-018](decisions/D-018-generic-hierarchy-query-composition.md), [D-020](decisions/D-020-provider-owned-runtime-packages.md) |
| `Properties` | - |
| `Providers` | [D-012](decisions/D-012-typed-tree-runtime.md), [D-019](decisions/D-019-optional-ancestor-index-and-source-binding.md), [D-020](decisions/D-020-provider-owned-runtime-packages.md) |
| `Shared` | - |
| `Storage` | [D-006](decisions/D-006-validation-and-adjacency-repair.md), [D-011](decisions/D-011-feature-oriented-source-layout.md), [D-012](decisions/D-012-typed-tree-runtime.md) |

`Features` holds one area per operation family, `Execution` the transaction,
lock, capture and recovery machinery they share, and `Storage` the typed
queries and writes of the hierarchy tables.

#### Doka.EntityFrameworkCore.NestedSet.MySql

```mermaid
flowchart LR
  accTitle: Areas of Doka.EntityFrameworkCore.NestedSet.MySql
  accDescr: The areas of Doka.EntityFrameworkCore.NestedSet.MySql and which area depends on which.
  area__root_["(root)"]
  area_Configuration["Configuration"]
  area_Extensions["Extensions"]
  area_Properties["Properties"]
  area_Queries["Queries"]
  area_Registry["Registry"]
  area__root_ --> area_Configuration
  area_Extensions --> area__root_
  area_Extensions --> area_Configuration
```

| Area | Uses |
| --- | --- |
| `(root)` | `Configuration` |
| `Configuration` | - |
| `Extensions` | `(root)`, `Configuration` |
| `Properties` | - |
| `Queries` | - |
| `Registry` | - |

| Area | Decisions |
| --- | --- |
| `(root)` | [D-020](decisions/D-020-provider-owned-runtime-packages.md) |
| `Configuration` | - |
| `Extensions` | - |
| `Properties` | - |
| `Queries` | [D-012](decisions/D-012-typed-tree-runtime.md), [D-018](decisions/D-018-generic-hierarchy-query-composition.md), [D-019](decisions/D-019-optional-ancestor-index-and-source-binding.md), [D-020](decisions/D-020-provider-owned-runtime-packages.md) |
| `Registry` | - |

#### Doka.EntityFrameworkCore.NestedSet.Postgres

```mermaid
flowchart LR
  accTitle: Areas of Doka.EntityFrameworkCore.NestedSet.Postgres
  accDescr: The areas of Doka.EntityFrameworkCore.NestedSet.Postgres and which area depends on which.
  area__root_["(root)"]
  area_Configuration["Configuration"]
  area_Extensions["Extensions"]
  area_Properties["Properties"]
  area_Queries["Queries"]
  area_Registry["Registry"]
  area__root_ --> area_Configuration
  area_Configuration --> area__root_
  area_Extensions --> area__root_
  area_Extensions --> area_Configuration
```

| Area | Uses |
| --- | --- |
| `(root)` | `Configuration` |
| `Configuration` | `(root)` |
| `Extensions` | `(root)`, `Configuration` |
| `Properties` | - |
| `Queries` | - |
| `Registry` | - |

| Area | Decisions |
| --- | --- |
| `(root)` | [D-020](decisions/D-020-provider-owned-runtime-packages.md) |
| `Configuration` | [D-008](decisions/D-008-provider-neutral-indexes-and-migrations.md) |
| `Extensions` | - |
| `Properties` | - |
| `Queries` | - |
| `Registry` | - |

#### Doka.EntityFrameworkCore.NestedSet.Sqlite

```mermaid
flowchart LR
  accTitle: Areas of Doka.EntityFrameworkCore.NestedSet.Sqlite
  accDescr: The areas of Doka.EntityFrameworkCore.NestedSet.Sqlite and which area depends on which.
  area__root_["(root)"]
  area_Extensions["Extensions"]
  area_Properties["Properties"]
  area_Queries["Queries"]
  area_Registry["Registry"]
  area__root_ --> area_Queries
  area_Extensions --> area__root_
  area_Extensions --> area_Queries
```

| Area | Uses |
| --- | --- |
| `(root)` | `Queries` |
| `Extensions` | `(root)`, `Queries` |
| `Properties` | - |
| `Queries` | - |
| `Registry` | - |

| Area | Decisions |
| --- | --- |
| `(root)` | [D-020](decisions/D-020-provider-owned-runtime-packages.md) |
| `Extensions` | - |
| `Properties` | - |
| `Queries` | - |
| `Registry` | - |

#### Doka.EntityFrameworkCore.NestedSet.SqlServer

```mermaid
flowchart LR
  accTitle: Areas of Doka.EntityFrameworkCore.NestedSet.SqlServer
  accDescr: The areas of Doka.EntityFrameworkCore.NestedSet.SqlServer and which area depends on which.
  area__root_["(root)"]
  area_Configuration["Configuration"]
  area_Extensions["Extensions"]
  area_Properties["Properties"]
  area_Queries["Queries"]
  area_Registry["Registry"]
  area__root_ --> area_Configuration
  area_Extensions --> area__root_
  area_Extensions --> area_Configuration
```

| Area | Uses |
| --- | --- |
| `(root)` | `Configuration` |
| `Configuration` | - |
| `Extensions` | `(root)`, `Configuration` |
| `Properties` | - |
| `Queries` | - |
| `Registry` | - |

| Area | Decisions |
| --- | --- |
| `(root)` | [D-020](decisions/D-020-provider-owned-runtime-packages.md) |
| `Configuration` | - |
| `Extensions` | - |
| `Properties` | - |
| `Queries` | - |
| `Registry` | - |

### Test responsibilities and fixture ownership

```mermaid
flowchart LR
  accTitle: Verification
  accDescr: The packages that verify shipped packages, and the shipped packages their code depends on.
  pkg_Doka_EntityFrameworkCore_NestedSet["Doka.EntityFrameworkCore.NestedSet"]
  pkg_Doka_EntityFrameworkCore_NestedSet_Benchmarks["Doka.EntityFrameworkCore.NestedSet.Benchmarks"]
  pkg_Doka_EntityFrameworkCore_NestedSet_Benchmarks_Tests["Doka.EntityFrameworkCore.NestedSet.Benchmarks.Tests"]
  pkg_Doka_EntityFrameworkCore_NestedSet_MySql["Doka.EntityFrameworkCore.NestedSet.MySql"]
  pkg_Doka_EntityFrameworkCore_NestedSet_MySql_PackageConsumer["Doka.EntityFrameworkCore.NestedSet.MySql.PackageConsumer"]
  pkg_Doka_EntityFrameworkCore_NestedSet_MySql_Tests["Doka.EntityFrameworkCore.NestedSet.MySql.Tests"]
  pkg_Doka_EntityFrameworkCore_NestedSet_PackageConsumer["Doka.EntityFrameworkCore.NestedSet.PackageConsumer"]
  pkg_Doka_EntityFrameworkCore_NestedSet_PackageConsumer_Tests["Doka.EntityFrameworkCore.NestedSet.PackageConsumer.Tests"]
  pkg_Doka_EntityFrameworkCore_NestedSet_PostgreSql_Tests["Doka.EntityFrameworkCore.NestedSet.PostgreSql.Tests"]
  pkg_Doka_EntityFrameworkCore_NestedSet_Postgres["Doka.EntityFrameworkCore.NestedSet.Postgres"]
  pkg_Doka_EntityFrameworkCore_NestedSet_Postgres_PackageConsumer["Doka.EntityFrameworkCore.NestedSet.Postgres.PackageConsumer"]
  pkg_Doka_EntityFrameworkCore_NestedSet_Samples_Tests["Doka.EntityFrameworkCore.NestedSet.Samples.Tests"]
  pkg_Doka_EntityFrameworkCore_NestedSet_Specification["Doka.EntityFrameworkCore.NestedSet.Specification"]
  pkg_Doka_EntityFrameworkCore_NestedSet_SqlServer["Doka.EntityFrameworkCore.NestedSet.SqlServer"]
  pkg_Doka_EntityFrameworkCore_NestedSet_SqlServer_PackageConsumer["Doka.EntityFrameworkCore.NestedSet.SqlServer.PackageConsumer"]
  pkg_Doka_EntityFrameworkCore_NestedSet_SqlServer_Tests["Doka.EntityFrameworkCore.NestedSet.SqlServer.Tests"]
  pkg_Doka_EntityFrameworkCore_NestedSet_Sqlite["Doka.EntityFrameworkCore.NestedSet.Sqlite"]
  pkg_Doka_EntityFrameworkCore_NestedSet_Sqlite_PackageConsumer["Doka.EntityFrameworkCore.NestedSet.Sqlite.PackageConsumer"]
  pkg_Doka_EntityFrameworkCore_NestedSet_Sqlite_Tests["Doka.EntityFrameworkCore.NestedSet.Sqlite.Tests"]
  pkg_Doka_EntityFrameworkCore_NestedSet_Unit_Tests["Doka.EntityFrameworkCore.NestedSet.Unit.Tests"]
  pkg_Doka_NestedSet["Doka.NestedSet"]
  pkg_Doka_NestedSet_PackageConsumer["Doka.NestedSet.PackageConsumer"]
  pkg_Doka_NestedSet_Tests["Doka.NestedSet.Tests"]
  pkg_FileSystem["FileSystem"]
  pkg_SignalLab["SignalLab"]
  pkg_UserGroups["UserGroups"]
  pkg_Doka_EntityFrameworkCore_NestedSet_Benchmarks --> pkg_Doka_EntityFrameworkCore_NestedSet
  pkg_Doka_EntityFrameworkCore_NestedSet_Benchmarks --> pkg_Doka_EntityFrameworkCore_NestedSet_MySql
  pkg_Doka_EntityFrameworkCore_NestedSet_Benchmarks --> pkg_Doka_EntityFrameworkCore_NestedSet_Postgres
  pkg_Doka_EntityFrameworkCore_NestedSet_Benchmarks --> pkg_Doka_EntityFrameworkCore_NestedSet_SqlServer
  pkg_Doka_EntityFrameworkCore_NestedSet_Benchmarks --> pkg_Doka_EntityFrameworkCore_NestedSet_Sqlite
  pkg_Doka_EntityFrameworkCore_NestedSet_Benchmarks --> pkg_Doka_NestedSet
  pkg_Doka_EntityFrameworkCore_NestedSet_Benchmarks_Tests --> pkg_Doka_EntityFrameworkCore_NestedSet
  pkg_Doka_EntityFrameworkCore_NestedSet_Benchmarks_Tests --> pkg_Doka_EntityFrameworkCore_NestedSet_MySql
  pkg_Doka_EntityFrameworkCore_NestedSet_Benchmarks_Tests --> pkg_Doka_EntityFrameworkCore_NestedSet_Sqlite
  pkg_Doka_EntityFrameworkCore_NestedSet_MySql_PackageConsumer --> pkg_Doka_EntityFrameworkCore_NestedSet_MySql
  pkg_Doka_EntityFrameworkCore_NestedSet_MySql_Tests --> pkg_Doka_EntityFrameworkCore_NestedSet
  pkg_Doka_EntityFrameworkCore_NestedSet_MySql_Tests --> pkg_Doka_EntityFrameworkCore_NestedSet_MySql
  pkg_Doka_EntityFrameworkCore_NestedSet_PackageConsumer --> pkg_Doka_EntityFrameworkCore_NestedSet
  pkg_Doka_EntityFrameworkCore_NestedSet_PackageConsumer --> pkg_Doka_NestedSet
  pkg_Doka_EntityFrameworkCore_NestedSet_PostgreSql_Tests --> pkg_Doka_EntityFrameworkCore_NestedSet
  pkg_Doka_EntityFrameworkCore_NestedSet_PostgreSql_Tests --> pkg_Doka_EntityFrameworkCore_NestedSet_Postgres
  pkg_Doka_EntityFrameworkCore_NestedSet_PostgreSql_Tests --> pkg_Doka_NestedSet
  pkg_Doka_EntityFrameworkCore_NestedSet_Postgres_PackageConsumer --> pkg_Doka_EntityFrameworkCore_NestedSet_Postgres
  pkg_Doka_EntityFrameworkCore_NestedSet_Specification --> pkg_Doka_EntityFrameworkCore_NestedSet
  pkg_Doka_EntityFrameworkCore_NestedSet_Specification --> pkg_Doka_EntityFrameworkCore_NestedSet_MySql
  pkg_Doka_EntityFrameworkCore_NestedSet_Specification --> pkg_Doka_EntityFrameworkCore_NestedSet_Postgres
  pkg_Doka_EntityFrameworkCore_NestedSet_Specification --> pkg_Doka_EntityFrameworkCore_NestedSet_SqlServer
  pkg_Doka_EntityFrameworkCore_NestedSet_Specification --> pkg_Doka_EntityFrameworkCore_NestedSet_Sqlite
  pkg_Doka_EntityFrameworkCore_NestedSet_Specification --> pkg_Doka_NestedSet
  pkg_Doka_EntityFrameworkCore_NestedSet_SqlServer_PackageConsumer --> pkg_Doka_EntityFrameworkCore_NestedSet_SqlServer
  pkg_Doka_EntityFrameworkCore_NestedSet_SqlServer_Tests --> pkg_Doka_EntityFrameworkCore_NestedSet
  pkg_Doka_EntityFrameworkCore_NestedSet_SqlServer_Tests --> pkg_Doka_EntityFrameworkCore_NestedSet_SqlServer
  pkg_Doka_EntityFrameworkCore_NestedSet_SqlServer_Tests --> pkg_Doka_NestedSet
  pkg_Doka_EntityFrameworkCore_NestedSet_Sqlite_PackageConsumer --> pkg_Doka_EntityFrameworkCore_NestedSet
  pkg_Doka_EntityFrameworkCore_NestedSet_Sqlite_PackageConsumer --> pkg_Doka_EntityFrameworkCore_NestedSet_Sqlite
  pkg_Doka_EntityFrameworkCore_NestedSet_Sqlite_Tests --> pkg_Doka_EntityFrameworkCore_NestedSet
  pkg_Doka_EntityFrameworkCore_NestedSet_Sqlite_Tests --> pkg_Doka_EntityFrameworkCore_NestedSet_Sqlite
  pkg_Doka_EntityFrameworkCore_NestedSet_Sqlite_Tests --> pkg_Doka_NestedSet
  pkg_Doka_EntityFrameworkCore_NestedSet_Unit_Tests --> pkg_Doka_EntityFrameworkCore_NestedSet
  pkg_Doka_EntityFrameworkCore_NestedSet_Unit_Tests --> pkg_Doka_EntityFrameworkCore_NestedSet_MySql
  pkg_Doka_EntityFrameworkCore_NestedSet_Unit_Tests --> pkg_Doka_EntityFrameworkCore_NestedSet_Postgres
  pkg_Doka_EntityFrameworkCore_NestedSet_Unit_Tests --> pkg_Doka_EntityFrameworkCore_NestedSet_SqlServer
  pkg_Doka_EntityFrameworkCore_NestedSet_Unit_Tests --> pkg_Doka_EntityFrameworkCore_NestedSet_Sqlite
  pkg_Doka_EntityFrameworkCore_NestedSet_Unit_Tests --> pkg_Doka_NestedSet
  pkg_Doka_NestedSet_PackageConsumer --> pkg_Doka_NestedSet
  pkg_Doka_NestedSet_Tests --> pkg_Doka_NestedSet
  pkg_FileSystem --> pkg_Doka_EntityFrameworkCore_NestedSet
  pkg_FileSystem --> pkg_Doka_NestedSet
  pkg_SignalLab --> pkg_Doka_EntityFrameworkCore_NestedSet
  pkg_UserGroups --> pkg_Doka_EntityFrameworkCore_NestedSet
```

Each provider test project owns one container fixture per database engine for
the whole assembly; the fixture starts the server on first use, gives every
test class its own database and removes the container at the end. The MySQL
project owns separate MySQL and MariaDB fixtures and selects the engine by
its target. The SQLite tests create their own database files or in-memory
databases. `Doka.EntityFrameworkCore.NestedSet.Specification` owns no
fixture: its shared cases receive the fixture of the provider project that
runs them. The package consumer tests own an isolated feed, a packages folder
and the consumer projects they build.

## Architectural invariants

1. `Doka.NestedSet` does not use `Doka.EntityFrameworkCore.NestedSet`.
2. `Doka.EntityFrameworkCore.NestedSet` does not use `Doka.EntityFrameworkCore.NestedSet.MySql`.
3. `Doka.EntityFrameworkCore.NestedSet` does not use `Doka.EntityFrameworkCore.NestedSet.Postgres`.
4. `Doka.EntityFrameworkCore.NestedSet` does not use `Doka.EntityFrameworkCore.NestedSet.Sqlite`.
5. `Doka.EntityFrameworkCore.NestedSet` does not use `Doka.EntityFrameworkCore.NestedSet.SqlServer`.
6. `Doka.EntityFrameworkCore.NestedSet.MySql` does not use `Doka.EntityFrameworkCore.NestedSet.Postgres`.
7. `Doka.EntityFrameworkCore.NestedSet.MySql` does not use `Doka.EntityFrameworkCore.NestedSet.Sqlite`.
8. `Doka.EntityFrameworkCore.NestedSet.MySql` does not use `Doka.EntityFrameworkCore.NestedSet.SqlServer`.
9. `Doka.EntityFrameworkCore.NestedSet.Postgres` does not use `Doka.EntityFrameworkCore.NestedSet.MySql`.
10. `Doka.EntityFrameworkCore.NestedSet.Postgres` does not use `Doka.EntityFrameworkCore.NestedSet.Sqlite`.
11. `Doka.EntityFrameworkCore.NestedSet.Postgres` does not use `Doka.EntityFrameworkCore.NestedSet.SqlServer`.
12. `Doka.EntityFrameworkCore.NestedSet.Sqlite` does not use `Doka.EntityFrameworkCore.NestedSet.MySql`.
13. `Doka.EntityFrameworkCore.NestedSet.Sqlite` does not use `Doka.EntityFrameworkCore.NestedSet.Postgres`.
14. `Doka.EntityFrameworkCore.NestedSet.Sqlite` does not use `Doka.EntityFrameworkCore.NestedSet.SqlServer`.
15. `Doka.EntityFrameworkCore.NestedSet.SqlServer` does not use `Doka.EntityFrameworkCore.NestedSet.MySql`.
16. `Doka.EntityFrameworkCore.NestedSet.SqlServer` does not use `Doka.EntityFrameworkCore.NestedSet.Postgres`.
17. `Doka.EntityFrameworkCore.NestedSet.SqlServer` does not use `Doka.EntityFrameworkCore.NestedSet.Sqlite`.
18. Every structural write runs under the registry lock of its tree, inside a
    transaction or savepoint that also covers its payload and refresh steps.
19. Every query and mutation is bound to a complete Scope and TreeId; bounds
    alone never identify a node.
20. Validation and rebuild derive bounds and depth only from Parent and
    Position.

## Related documentation

- [Decisions](decisions/README.md)
- [Hierarchy model](hierarchy-model.md)
- [Transactions and locking](transactions-and-locking.md)
- [Configuration](configuration.md)
- [Support and qualification](support-and-qualification.md)
