namespace Doka.EntityFrameworkCore.NestedSet.Tests.MariaDb;

/// <summary>Runs the shared MigrationTests contract on this project's database provider.</summary>
public sealed class MigrationTests : Specifications.MigrationTests,
    IClassFixture<ProviderFixture<MigrationFixture, MariaDbEngine>>
{
    /// <summary>Uses the provider assembly's isolated fixtures and test output.</summary>
    /// <param name="fixture">The fixture owned by this suite or its test collection.</param>
    public MigrationTests(
        ProviderFixture<MigrationFixture, MariaDbEngine> fixture
    ) : base(fixture) { }
}
