namespace Doka.EntityFrameworkCore.NestedSet.Tests.MariaDb;

/// <summary>Runs the shared TreeRegistryCompiledModelTests contract on this project's database provider.</summary>
public sealed class TreeRegistryCompiledModelTests : Specifications.TreeRegistryCompiledModelTests
{
    /// <summary>Uses the provider assembly's isolated fixtures and test output.</summary>
    /// <param name="fixture">The fixture owned by this suite or its test collection.</param>
    public TreeRegistryCompiledModelTests(
        ProviderFixture<MigrationFixture, MariaDbEngine> fixture
    ) : base(fixture) { }
}
