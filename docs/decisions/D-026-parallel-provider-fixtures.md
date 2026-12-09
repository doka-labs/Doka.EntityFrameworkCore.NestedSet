---
id: D-026
status: implemented
date: 2026-12-09
decision-makers: ["Dominic Kalkbrenner"]
consulted: []
informed: ["@doka-labs/core-maintainers"]
scope: "Lifetime of the shared model and migration databases in the provider test projects"
supersedes: []
superseded-by: []
amends: [D-013]
amended-by: []
madr-version: "4.0.0"
doka-profile-version: "1.0"
---

# D-026 -- Share provider test databases without serializing their test classes

## Context and Problem Statement

[D-013](D-013-provider-owned-integration-test-projects.md) gave the shared
model compatibility database and the ancestor index migration fixture to two
named xUnit collections in every provider test project, `Model compatibility`
and `Ancestor index migrations`. A collection fixture is shared only inside
its collection, and xUnit runs the classes of one collection one after the
other. The two collections therefore serialized 49 and 28 test classes per
provider only to share a fixture, without a reason that requires the order.
Which lifetime should the two shared databases have so that their test
classes can run in parallel?

## Decision Drivers

- Serialize test classes only for a concrete documented reason.
- Keep every resource owned by exactly one fixture with a defined disposal.
- Dispose each database while the server that holds it still runs.
- Keep the registrations of a provider project checkable without starting a
  server.

## Considered Options

- Migration fixture as assembly fixture, model database as class fixture
- Both databases as assembly fixtures
- Keep the two named collections

## Decision Outcome

Chosen option: "Migration fixture as assembly fixture, model database as class
fixture", because both sets of test classes run in parallel and every database
is dropped while its server still runs.

Each provider project registers, in `Properties/AssemblyInfo.cs`, the shared
servers and one `ProviderFixture<MigrationFixture, TEngine>` per engine it owns
as assembly fixtures. The migration fixture serializes only the lazy start of
each engine's server; every scenario creates its own database. Every concrete
model compatibility class takes
`IClassFixture<ProviderFixture<ModelCompatibilityDatabase, TEngine>>` and gets
one database on the shared server, which is dropped when the class finishes.
`ProviderAssemblyFixtureContract` compares the registered assembly fixtures
with the engines a project owns, without creating a resource.

### Consequences

- Good, because the classes of both former collections run in parallel; the
  functional MariaDB 12.3 lane ran in 3 minutes 35 seconds instead of 4
  minutes 24 seconds.
- Good, because each model database lives exactly as long as its class.
- Bad, because a provider run creates one model database per class instead of
  one per collection.

### Confirmation

- `./eng/testing/test-provider.sh mariadb123 <directory> functional` passes;
  the model compatibility and migration classes report results from parallel
  workers.
- The `ProviderAssemblyFixtureContract` tests in
  `tests/Doka.EntityFrameworkCore.NestedSet.Unit.Tests` pass, and they reject
  a missing and an unexpected registration, an empty registration set and an
  unknown assembly.
- `grep -rn 'Collection("Model compatibility")\|Collection("Ancestor index migrations")' tests`
  prints nothing.

## Pros and Cons of the Options

### Migration fixture as assembly fixture, model database as class fixture

- Good, because no test class waits for another one of the same fixture.
- Good, because the cleanup order follows the lifetimes: classes finish before
  the assembly fixtures that hold the servers.
- Bad, because the model database is created once per class.

### Both databases as assembly fixtures

- Good, because the model database is created once per run.
- Bad, because xUnit disposed the shared servers before the model database in
  a measured run; dropping the database then failed with "Unable to connect to
  any of the specified MySQL hosts" after all 2786 MariaDB tests had passed.

### Keep the two named collections

- Good, because each database is created once per collection.
- Bad, because 77 test classes per provider run one after the other without a
  reason that requires it.

## More Information

The other serialized collections, the concurrent writer families, the scale
scenarios of each provider project and the collector-sensitive unit tests,
keep their serialization for the reasons D-013 records.

### Re-evaluation Triggers

- Re-evaluate when xUnit orders the disposal of assembly fixtures so that a
  database fixture is disposed before the server fixture it uses.
- Re-evaluate when creating one model database per class dominates the
  duration of a provider run.

### Decision History

- 2026-12-09: Decision recorded with status implemented.

### Implementation References

- [MySQL and MariaDB assembly fixtures](../../tests/Doka.EntityFrameworkCore.NestedSet.MySql.Tests/Properties/AssemblyInfo.cs)
- [Assembly fixture registration guard](../../tests/Doka.EntityFrameworkCore.NestedSet.Specification/Infrastructure/Providers/ProviderAssemblyFixtureContract.cs)
- [Registration guard regressions](../../tests/Doka.EntityFrameworkCore.NestedSet.Unit.Tests/Unit/Providers/ProviderAssemblyFixtureContractTests.cs)
- [Migration fixture](../../tests/Doka.EntityFrameworkCore.NestedSet.Specification/Integration/Migrations/Infrastructure/MigrationFixture.cs)
- [Model compatibility database](../../tests/Doka.EntityFrameworkCore.NestedSet.Specification/Integration/ModelCompatibility/Inheritance/ModelCompatibilityDatabase.cs)

### Sources

- [xUnit.net shared context: collection, class and assembly fixtures](https://xunit.net/docs/shared-context) (primary source; retrieved 2026-12-09)
