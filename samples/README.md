# Samples

These three independent .NET 10 console applications show complete domain flows
through the public NestedSet API. Each owns its normal DbSets, entities,
`IEntityTypeConfiguration<T>` mappings, context and migrations. Doka with
MariaDB is the default; MySQL and persistent SQLite files are optional.
All projects appear directly under `samples` in Rider.

The scenarios use independently designed synthetic models, generated identities
and fixed demonstration data. SignalLab describes a fictional acquisition lab;
its channel and connection rules are application examples, not NestedSet domain
contracts. Shared tests and benchmarks execute those same sample components.

The sample projects reference the NestedSet `.MySql` and `.Sqlite` adapters.
Their shared endpoint setup selects the corresponding adapter inside the
native provider callback. Entity mappings and domain flows use the same common
hierarchy API; [the upgrade guide](../docs/guides/upgrading.md)
explains the package and registration boundary.

## Prerequisites

- The .NET 10 SDK pinned in [`global.json`](../global.json).
- Docker for the MariaDB and MySQL routes. Without further configuration, a
  sample starts its own server container from the image that
  [`docker/compose.yml`](../docker/compose.yml) pins and removes it when the
  run ends; the SQLite route needs no server.

Run all commands from the repository root. To keep server results for
inspection, start a server of `docker/compose.yml` and point the sample at it
through `NESTEDSET_SAMPLE_CONNECTION_STRING`:

```sh
docker compose -f docker/compose.yml up -d --wait mariadb123
export NESTEDSET_SAMPLE_CONNECTION_STRING='Server=127.0.0.1;Port=37123;User ID=root;Password=nestedset-local-root;'
dotnet run --project samples/FileSystem -c Release -- --scenario queries
dotnet run --project samples/FileSystem -c Release -- --inspect --details
```

Expected: `Container doka-nestedset-mariadb123-1 Healthy`, then
`Selected FileSystem scenarios passed. Results remain stored; use --inspect to view them.`,
then the stored trees with their identities, bounds, depth and position.

The sample creates its own database on that server. For MySQL, start
`mysql84`, use port `37084` and pass `--provider mysql`.

## Example catalog

| Sample | Shows | Needs | Run |
| --- | --- | --- | --- |
| [FileSystem](FileSystem/README.md) | Independent trees without a Scope, alphabetical siblings, queries, moves, delete semantics, bulk import and maintenance | Docker for MariaDB or MySQL, nothing for SQLite | `dotnet run --project samples/FileSystem -c Release` |
| [SignalLab](SignalLab/README.md) | Instrument trees with an application-selected Scope, connection availability, typed tags, Any/Nearest owners and event aggregation over pulse/sweep/burst acquisition formats | Docker for MariaDB or MySQL, nothing for SQLite | `dotnet run --project samples/SignalLab -c Release` |
| [UserGroups](UserGroups/README.md) | Tenant isolation through `TenantId`, privileges, shadow-coordinate user lines, role/metadata-based group supervision and bounded chains | Docker for MariaDB or MySQL, nothing for SQLite | `dotnet run --project samples/UserGroups -c Release` |

FileSystem and SignalLab use the optional `NestedSetDbContext` convenience base.
UserGroups keeps an ordinary `DbContext` and integrates NestedSet into its
existing asynchronous save customization. All expose normal DbSets and use
`context.NestedSet<TEntity>()`; no additional hierarchy property is required.

```sh
dotnet run --project samples/FileSystem -c Release -- --help
dotnet run --project samples/SignalLab -c Release -- --scenario aggregate
dotnet run --project samples/UserGroups -c Release -- --scenario inheritance
dotnet run --project samples/UserGroups -c Release -- --scenario supervisors
dotnet run --project samples/SignalLab -c Release -- --scenario report
```

Expected: the usage text for `--help`, and for each scenario its output
followed by the line that the selected scenarios passed; each run exits with
code 0.

Without `--scenario`, a project executes all its flows in the documented order.
Each flow starts with its own deterministic dataset and a fresh context, so it
does not depend on the result of another flow. Ctrl+C cancels awaited database
work and exits with code 130. A failed expectation or invalid invocation exits
with a nonzero code and a specific message.

| Option | Meaning |
| --- | --- |
| `--provider mariadb\|mysql\|sqlite` | Select the route; default is mariadb |
| `--scenario NAME\|all` | Select an independent flow; default is all |
| `--inspect` | Read stored results without migrations, seeding or updates |
| `--reset` | Recreate only this project's fixed sample database before running |
| `--details` | Include node/tree identities, bounds, depth and position |
| `--help` | Show options without resolving or accessing the database |

Inspection cannot be combined with a scenario selection or reset. Duplicate
options, unknown names and missing values are rejected before database access.

Each project has a fixed database:

| Project | Server database | SQLite filename |
| --- | --- | --- |
| FileSystem | nestedset_sample_filesystem | nestedset_sample_filesystem.sqlite |
| SignalLab | nestedset_sample_signal_lab | nestedset_sample_signal_lab.sqlite |
| UserGroups | nestedset_sample_usergroups | nestedset_sample_usergroups.sqlite |

On an existing server and in SQLite, results remain stored after successful
runs and unexpected failures. Add the server databases to Rider using the
connections in the [Docker guide](../docker/README.md); stopping the Compose
services preserves their named volumes.

A previously initialized sample refuses a normal rerun, including a run whose
scenario removed every node: the tree registry can still contain retired
identities. Inspect the result or explicitly reset that sample:

```sh
dotnet run --project samples/FileSystem -c Release -- --inspect
dotnet run --project samples/FileSystem -c Release -- --scenario rename --reset
```

Expected: the stored trees, then the output of `rename` on a recreated
database; both runs exit with code 0.

Reset neither targets the general database `nestedset` of the Compose services nor the other
two sample databases. Configuration and the actual EF connection are checked
before deletion. A server connection override may omit `Database` or name the
exact database for this project; a different name is rejected.

```mermaid
flowchart TD
    accTitle: Sample invocation
    accDescr: An invocation validates its options, prints usage for help, reads existing results for inspect, recreates only its own database for an explicit reset, explains inspect and reset when the database is already initialized, and otherwise applies the migrations, builds deterministic data, runs the selected flow and keeps the results.
    Invocation["Validate options"] --> Help{"Help?"}
    Help -->|Yes| Usage["Print usage; no database access"]
    Help -->|No| Inspect{"Inspect?"}
    Inspect -->|Yes| Read["Read existing results only"]
    Inspect -->|No| Reset{"Explicit reset?"}
    Reset -->|Yes| Owned["Verify and recreate this sample database"]
    Reset -->|No| Existing{"Already initialized?"}
    Existing -->|Yes| Explain["Explain inspect/reset; preserve results"]
    Existing -->|No| Migrate["Apply provider-specific migrations"]
    Owned --> Migrate
    Migrate --> Scenario["Build deterministic data through public APIs"]
    Scenario --> Run["Run selected flow and verify its outcome"]
    Run --> Keep["Keep results for Rider"]
```

SQLite needs no server and uses the same public hierarchy operations:

```sh
dotnet run --project samples/FileSystem -c Release -- --provider sqlite --scenario queries
dotnet run --project samples/FileSystem -c Release -- --provider sqlite --inspect --details
```

Expected: the same output as on the server route, with the SQLite file under
`artifacts/samples/`.

When started from the repository root, files live under `artifacts/samples/`.
`NESTEDSET_SAMPLE_SQLITE_DIRECTORY` can select another directory, but each
sample still owns its fixed filename. Inspection opens SQLite in read-only mode
and rejects missing files rather than creating an empty database.

`NESTEDSET_SAMPLE_CONNECTION_STRING` selects an existing server instead of a
sample-owned container. For example, omit `Database` when using the same endpoint for all three projects.
Select the engine explicitly with `--provider`; the matching Doka server version
is configured without a design-time connection. Design-time tooling such as
`dotnet ef` uses the `mariadb123` or `mysql84` service of `docker/compose.yml`
with its root account. Endpoint descriptions do not
print credentials. See the `NESTEDSET_DEV_*` overrides of the
[Docker guide](../docker/README.md) for other ports or accounts.

No sample executes `docker compose down --volumes`. That command deletes all
databases in the Compose volumes and is a separate explicit action.

Each project keeps its own entities, EF configuration, context and scenarios;
`Scenarios/` contains the actual domain operations. `Program.cs` only handles
selection, context lifetime and output. Shared sources provide small common
command, endpoint, database and console helpers, linked as in the Doka examples.
They do not implement a scenario framework or hide hierarchy calls.

Each project includes separate `Migrations/MySql/` and `Migrations/Sqlite/`
chains and construct-only design-time factories. Its migrations include
the structural columns, self-FK, derived indexes and tree registry. UserGroups
retains its original initial migration per provider and adds one cohesive
supervisor-query migration. SignalLab owns a separate database and a two-stage
synthetic chain per provider: the initial instrument tree, followed by the
acquisition catalog, tags and heterogeneous event inputs. Tests can upgrade
between those two stages while preserving instrument payload. Its migrations
do not upgrade another sample's database or transfer data from an application.
Normal rerun/reset ownership still applies.
The selected local sample applies its migration before populating a fresh database;
schema and scenario data are separate steps.

The Doka models and migrations explicitly use `utf8mb4_bin`, preserving the
same comparison rules after `--reset`. SQLite
uses its native binary text comparison. These rules keep the sample's ASCII
names and permission codes predictable; an application's language-specific
alphabetical ordering requires its own database/column collation policy.

Do not mix `EnsureCreated` into these migration chains.

The two concrete context types share their domain configuration. This follows
EF's [multiple-provider migrations](https://learn.microsoft.com/en-us/ef/core/managing-schemas/migrations/providers)
guidance without adding a separate migrations project per provider. Review the
generated SQL with the appropriate context, for example:

```sh
dotnet ef migrations script --project samples/FileSystem --context FileSystemContext
dotnet ef migrations script --project samples/FileSystem --context FileSystemSqliteContext
```

Expected: the SQL of every migration of the selected context, including the
structural columns, the self-reference, the derived indexes and the tree
registry.

Hierarchy rows are inserted through public single-node or bulk operations.
The library derives their coordinates; the samples do not hard-code bounds in
`HasData`. SafeMigrations is optional and is not needed to start any sample.

Further reading:

- [.NET sample guidance](https://github.com/dotnet/samples) favors executable,
  explained console projects where a UI is unnecessary.
- [EF create/drop guidance](https://learn.microsoft.com/en-us/ef/core/managing-schemas/ensure-created)
  separates transient schema creation from migration-managed databases.
- [EF design-time factories](https://learn.microsoft.com/en-us/ef/core/cli/dbcontext-creation)
  explain construction for migration tooling.
- [EF collations](https://learn.microsoft.com/en-us/ef/core/miscellaneous/collations-and-case-sensitivity)
  explain the database comparison policy and its effect on ordering and indexes.
- [Transactions and locking](../docs/transactions-and-locking.md) defines the
  hierarchy transaction contract.
- [Operations](../docs/guides/queries-and-mutations.md) documents query, mutation and maintenance
  semantics beyond the demonstrations.
