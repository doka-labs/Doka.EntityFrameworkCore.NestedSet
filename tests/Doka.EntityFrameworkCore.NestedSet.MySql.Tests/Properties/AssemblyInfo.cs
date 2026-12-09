// WHY: xUnit reads assembly fixtures from the executable provider project, not referenced specifications. The
// migration fixture is shared by test classes that run in parallel; it serializes only the lazy start of each
// engine's server, and every scenario creates its own database.

[assembly: AssemblyFixture(typeof(Specifications.TestDatabaseServers))]
[assembly:
    AssemblyFixture(
        typeof(Specifications.ProviderFixture<Specifications.MigrationFixture, Specifications.MySqlEngine>))]
[assembly:
    AssemblyFixture(
        typeof(Specifications.ProviderFixture<Specifications.MigrationFixture, Specifications.MariaDbEngine>))]

// WHY: One run tests one MySQL or MariaDB target; the framework discovers only the suites of that engine.
[assembly: TestFramework(typeof(Specifications.ProviderTargetTestFramework))]
