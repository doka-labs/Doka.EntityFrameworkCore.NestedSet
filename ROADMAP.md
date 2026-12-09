# Roadmap

This roadmap describes intent, not a commitment. Items can change or be dropped; commitments are made only in [Support and qualification](docs/support-and-qualification.md).

Last reviewed on 2026-12-08. The direction and the non-goals cover at least the twelve months after that date.

## Direction

### Maintain the 10.x line

Keep Scope and TreeId isolation, atomic mutations, concurrent writers,
rollback, ordering, validation and rebuild as the primary contract of all six
packages, and fix defects of correctness, data integrity, security and
resource use through the existing public contracts. Query composition stays
generic; the business rules of the samples, such as reports, supervisor
selection and chains, stay application code. Horizon: every 10.x version.

### Follow the supported dependencies and databases

Qualify new patches of EF Core 10, of `Doka.EntityFrameworkCore.MySql`, of the
Npgsql provider and of the SQL Server and SQLite providers, and new patches of
each supported database line, before a range or an image pin moves. Keep the
optional SafeMigrations integration tested against its released packages. A
new database line enters through a recorded decision with the full test
matrix. Horizon: every 10.x version.

### Measure before optimizing

Change query shapes, write amplification, allocations or memory only on the
basis of a measured application workload or a BenchmarkDotNet comparison, and
extend the command, row and plan assertions of the tests when a regression
shows the need. Horizon: every 10.x version.

### Move to the next platform major

Release the six packages for .NET 11 and EF Core 11 as a new major version on
`main`, with its own complete test matrix, while 10.x continues as a
maintenance line. Horizon: 11.0.

## Explicit non-goals

- Support for Pomelo: MySQL and MariaDB are supported through the Doka
  provider only, which the adapter is built and tested against.
- SafeMigrations as a requirement: ordinary EF migrations stay the complete
  baseline for every provider.
- Authentication, group membership, roles, privileges or other authorization
  in the shipped packages: they are application rules and differ per
  application.
- Graphs with several parents or cycles: the nested-set model represents
  trees only.
- A universal maximum tree size, latency or throughput: these depend on the
  data shape, the database and the hardware of the application.
- Benchmarks as a release gate: timing depends on the machine and would fail
  builds for reasons outside the code.
- Trimming or NativeAOT support without package and runtime evidence: the
  runtime model dispatch and composed EF queries are not qualified for it.
- Another ORM adapter without a maintained consumer and a recorded decision.

## Review triggers

- A new major version of .NET or EF Core, or a new line of a supported
  database.
- A vulnerability or data-integrity defect that changes the priorities.
- Production evidence that requires a new scalability contract.
- A decision record that changes an item or a non-goal above.
