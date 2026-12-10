# Support and qualification

## Product baseline

| Package | Target framework | Direct dependencies |
| --- | --- | --- |
| `Doka.NestedSet` | `net11.0` | none |
| `Doka.EntityFrameworkCore.NestedSet` | `net11.0` | `Doka.NestedSet` of the same version, `Microsoft.EntityFrameworkCore` and `Microsoft.EntityFrameworkCore.Relational` `[11.0.1, 12.0.0)` |
| `Doka.EntityFrameworkCore.NestedSet.MySql` | `net11.0` | exactly `Doka.EntityFrameworkCore.NestedSet` of the same version, `Doka.EntityFrameworkCore.MySql` `[11.0.1, 11.1.0)` |
| `Doka.EntityFrameworkCore.NestedSet.Postgres` | `net11.0` | exactly `Doka.EntityFrameworkCore.NestedSet` of the same version, `Npgsql.EntityFrameworkCore.PostgreSQL` `[11.0.0, 12.0.0)` |
| `Doka.EntityFrameworkCore.NestedSet.Sqlite` | `net11.0` | exactly `Doka.EntityFrameworkCore.NestedSet` of the same version, `Microsoft.EntityFrameworkCore.Sqlite` `[11.0.1, 12.0.0)` |
| `Doka.EntityFrameworkCore.NestedSet.SqlServer` | `net11.0` | exactly `Doka.EntityFrameworkCore.NestedSet` of the same version, `Microsoft.EntityFrameworkCore.SqlServer` `[11.0.1, 12.0.0)`, `System.Security.Cryptography.Pkcs` `11.0.1` |

The versions are set in `Directory.Packages.props`; the project references
and their exact version in `src/Directory.Build.targets`. A version without a
range is a minimum. `Doka.EntityFrameworkCore.MySql` 11.0 also bounds EF Core
Relational below 11.1.0, so the effective EF Core range of the MySQL adapter
is `[11.0.1, 11.1.0)`. The table describes line 11 on `main`; line 10 keeps
its own on `maintenance/10.x`. The SQLite adapter takes the default native bundle
of `Microsoft.EntityFrameworkCore.Sqlite`.

## Framework release lines

| Line | Branch | Framework | Versions | Status |
| --- | --- | --- | --- | --- |
| 11 | `main` | .NET 11, EF Core 11 | `11.x` | active |
| 10 | `maintenance/10.x` | .NET 10, EF Core 10 | `10.x` | active |

`.github/release-policy.json` on `main` is the source of the lines.

## Platform matrix

| Component | Supported | Tested in CI |
| --- | --- | --- |
| MySQL | 8.4 LTS and 9.7, with `Doka.EntityFrameworkCore.MySql` | 8.4.13, 9.7.4 |
| MariaDB | 10.11 LTS, 11.4 LTS, 11.8 LTS and 12.3 LTS, with `Doka.EntityFrameworkCore.MySql` | 10.11.20, 11.4.14, 11.8.10, 12.3.4 |
| PostgreSQL | 15, 16, 17, 18 and 19 | 15.20, 16.16, 17.12, 18.7, 19.0 |
| SQLite | the native bundle of `Microsoft.EntityFrameworkCore.Sqlite` | the default bundle of `Microsoft.EntityFrameworkCore.Sqlite` 11.0.1, in memory and with file databases |
| SQL Server | 2019, 2022 and 2025 | the images `2019-CU32-GDR14-ubuntu-20.04`, `2022-CU28-GDR1-ubuntu-22.04` and `2025-CU11-GDR1-ubuntu-24.04` at the digests of `docker/compose.yml` |
| EF Core | 11.0.x from 11.0.1 | 11.0.1 |
| Optional SafeMigrations integration | `Doka.EntityFrameworkCore.SafeMigrations` 11.x adapters for the four databases | 11.0.0 |
| Operating system of the tests | not restricted by the packages | Ubuntu 26.04 on x64 runners |

EF Core 11 assumes SQL Server compatibility level 160 (SQL Server 2022) and
Npgsql 11 assumes PostgreSQL 16. The tests select level 150 against SQL Server
2019 and version 15 against PostgreSQL 15, as an application on those lines
must; see the
[upgrade notes](guides/upgrading.md#upgrade-from-1041-to-1100).

Support belongs to the release line of a database; the tests run against the
exact image that `docker/compose.yml` pins, each line as its own job.
[Limitations](limitations.md) lists what the packages do not support.
Pomelo is not a supported provider: MySQL and MariaDB are supported through
`Doka.EntityFrameworkCore.MySql` only. Ordinary EF Core migrations are the
supported migration path for every database; SafeMigrations is optional, and
no shipped package depends on it.

Microsoft supports SQL Server in Linux containers on x64 only, so the SQL
Server tests count only from an x64 host. Azure SQL Database, Azure SQL
Managed Instance and Azure Synapse are not tested and not part of the matrix.
A managed MySQL, MariaDB or PostgreSQL service is not covered by its version
string either; no test runs against one.

Sources, retrieved 2026-12-08:

- [MySQL release model and LTS policy](https://dev.mysql.com/doc/refman/8.4/en/mysql-releases.html)
- [MariaDB Server release history](https://mariadb.org/mariadb/all-releases/)
- [PostgreSQL versioning policy](https://www.postgresql.org/support/versioning/)
- [SQL Server Linux container images](https://learn.microsoft.com/en-us/sql/linux/install-upgrade/quickstart-install-docker?view=sql-server-ver17)
- [GitHub-hosted runners](https://docs.github.com/en/actions/reference/runners/github-hosted-runners)

Sources of the provider defaults, retrieved 2026-12-10:

- [EF Core 11.0.1 SQL Server default compatibility level](https://github.com/dotnet/efcore/blob/v11.0.1/src/EFCore.SqlServer/Infrastructure/Internal/SqlServerOptionsExtension.cs)
- [Npgsql EF Core 11.0.0 default PostgreSQL version](https://github.com/npgsql/efcore.pg/blob/v11.0.0/src/EFCore.PG/Infrastructure/Internal/NpgsqlOptionsExtension.cs)

## Maintenance

| Line | Receives | Until |
| --- | --- | --- |
| 11 | features, correctness fixes, security fixes and compatible dependency updates | 2028-11-14, the end of support of .NET 11 |
| 10 | correctness fixes, security fixes and compatible dependency updates | 2028-11-14, the end of support of .NET 10 |

The date follows the
[.NET support policy](https://dotnet.microsoft.com/en-us/platform/support/policy/dotnet-core).
A fix is released in the next version of the line; earlier versions of the
line are not changed. Support is given without a response time.

## Test ownership

| Area | Test project | Runs in |
| --- | --- | --- |
| Bounds, node predicates and complete identity without EF Core | `tests/Doka.NestedSet.Tests` | `tests-unit.yml`, job `Core` |
| Mapping, model conventions, expression construction, planning, guards, capture and recovery without a database server | `tests/Doka.EntityFrameworkCore.NestedSet.Unit.Tests` | `tests-unit.yml`, job `EF Core` |
| Benchmark launcher, workloads, fixtures and diagnostics, without measurements | `tests/Doka.EntityFrameworkCore.NestedSet.Benchmarks.Tests` | `tests-unit.yml`, job `Benchmarks` |
| Every sample, called in the same process against the MariaDB server it starts in Docker | `tests/Doka.EntityFrameworkCore.NestedSet.Samples.Tests` | `tests-unit.yml`, job `Samples` |
| Packed packages in applications that consume them | `tests/Doka.EntityFrameworkCore.NestedSet.PackageConsumer.Tests` | `tests-unit.yml`, job `Package consumers` |
| SQLite adapter, its migrations and SafeMigrations cases | `tests/Doka.EntityFrameworkCore.NestedSet.Sqlite.Tests` | `tests-sqlite.yml` |
| MySQL and MariaDB adapter, its migrations and SafeMigrations cases | `tests/Doka.EntityFrameworkCore.NestedSet.MySql.Tests` | `tests-mysql.yml`, one job per MySQL and MariaDB line and one job per line for the capacity and scale cases |
| PostgreSQL adapter, its migrations and SafeMigrations cases | `tests/Doka.EntityFrameworkCore.NestedSet.PostgreSql.Tests` | `tests-postgres.yml` |
| SQL Server adapter, its migrations and SafeMigrations cases | `tests/Doka.EntityFrameworkCore.NestedSet.SqlServer.Tests` | `tests-sqlserver.yml` |

`tests/Doka.EntityFrameworkCore.NestedSet.Specification` is a library, not a
test application: it holds the shared database cases, which each provider
project runs against its own database.

## Required behavioral coverage

The tests must cover, on every database:

- repeated bounds in different Scopes and trees without query or mutation
  leakage, and `TreeContaining` from any node;
- composable upward and downward queries with payload filters, and query
  composition over several anchors;
- every insert, move, delete, bulk, validate, rebuild and purge path;
- generated and assigned keys and the native key types of the provider;
- strict and manual ordering, including the reordering of a coordinated
  `SaveChanges`;
- caller-owned transactions, savepoints, rollback, cancellation and unknown
  commit outcomes;
- serialization of writers of one tree and independent locks of different
  trees;
- active, deleted, damaged, purged and deliberately reused TreeIds;
- ordinary migrations and the optional SafeMigrations integration with their
  physical indexes;
- query plans of the structural indexes and command and row counts of
  mutations;
- diagnostics without application data;
- the packed packages in consuming applications.

[`.github/coverage-policy.json`](../.github/coverage-policy.json) sets these
thresholds for the merged reports of all test jobs of a run; `coverage / Gate`
checks them:

| Assembly | Lines | Branches |
| --- | --- | --- |
| `Doka.NestedSet` | 99 % | 99 % |
| `Doka.EntityFrameworkCore.NestedSet` | 95 % | 86 % |
| `Doka.EntityFrameworkCore.NestedSet.MySql` | 98 % | 84 % |
| `Doka.EntityFrameworkCore.NestedSet.Postgres` | 98 % | 85 % |
| `Doka.EntityFrameworkCore.NestedSet.Sqlite` | 93 % | 83 % |
| `Doka.EntityFrameworkCore.NestedSet.SqlServer` | 98 % | 92 % |

## Performance evidence

`benchmarks/` holds one BenchmarkDotNet application for queries, mutations,
bulk imports, maintenance, query composition and the sample workloads. It
runs on demand. The measurements are evidence for a change and are not a gate:
no build fails because of a timing or an allocation value.
[Benchmarks](../benchmarks/README.md) describes how to run and read them, and
[Performance and capacity](performance.md) explains the cost model.

## Local verification levels

| Level | Command | Covers |
| --- | --- | --- |
| One project | `./eng/testing/test.sh unit`, or `core`, `benchmarks`, `samples`, `sqlite`, `package-consumer` | the named test project; `samples` starts a MariaDB server in Docker |
| Repository tests | `./eng/testing/test.sh` | core, unit, benchmark, sample, SQLite and package consumer tests; only the sample tests need Docker |
| One database line, functional | `./eng/testing/test-provider.sh mariadb123 artifacts/providers/mariadb123 functional` | the adapter, migration and SafeMigrations tests of one line without the capacity and scale cases |
| One database line | `./eng/testing/test-provider.sh mariadb123 artifacts/providers/mariadb123` | the same, including the capacity and scale cases (`scale` runs only those) |
| Full run | `./eng/testing/test.sh` and `./eng/testing/test-provider.sh` for each of the five targets | every test the CI runs; the SQL Server target needs an x64 host |

## Evidence boundaries

- The tests prove the behavior on the pinned images, not on other patches,
  forks, managed services or operating systems.
- A skipped SQL Server test on a host that is not x64 proves nothing; only the
  CI jobs count for SQL Server.
- The SQLite tests prove the default native bundle, not a custom SQLite build.
- The capacity cases prove the documented populations on the CI runners, not
  the capacity of an application workload.
- Coverage proves that code ran in a test, not that its result was checked.
- Benchmarks prove a measurement on one machine, not a guarantee.
- No test proves an application's authorization, schema customizations or
  writers outside the library.

## Adding or updating support

1. Record the decision under `docs/decisions/` when a database line, a
   framework line or a dependency range is added or removed.
2. For a database line, add its service with image tag and index digest to
   `docker/compose.yml`, its target to `eng/testing/test-provider.sh` and its
   job to the test workflow of its database and to the maintenance jobs of
   `.github/release-policy.json`; for a patch of an existing line, change tag
   and digest in `docker/compose.yml` only.
3. Run the full run of [Local verification levels](#local-verification-levels).
4. Update [Platform matrix](#platform-matrix), [Limitations](limitations.md),
   the [upgrade guide](guides/upgrading.md), the package READMEs and the
   changelog in the same pull request.
