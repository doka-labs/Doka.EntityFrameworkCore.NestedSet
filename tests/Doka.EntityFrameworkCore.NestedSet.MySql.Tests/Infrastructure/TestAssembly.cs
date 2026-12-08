// WHY: xUnit reads assembly fixtures from the executable provider project, not referenced specifications.

[assembly: AssemblyFixture(typeof(Specifications.TestDatabaseServers))]

// WHY: One run tests one MySQL or MariaDB target; the framework discovers only the suites of that engine.
[assembly: TestFramework(typeof(Specifications.ProviderTargetTestFramework))]
