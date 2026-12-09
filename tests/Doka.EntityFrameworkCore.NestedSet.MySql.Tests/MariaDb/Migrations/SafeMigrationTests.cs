namespace Doka.EntityFrameworkCore.NestedSet.Tests.MariaDb;

/// <summary>Runs the shared SafeMigrationTests contract on this project's database provider.</summary>
public sealed class SafeMigrationTests : Specifications.SafeMigrationTests,
    IClassFixture<ProviderFixture<MigrationFixture, MariaDbEngine>>
{
    /// <summary>Uses the provider assembly's isolated fixtures and test output.</summary>
    /// <param name="fixture">The fixture owned by this suite or its test collection.</param>
    public SafeMigrationTests(
        ProviderFixture<MigrationFixture, MariaDbEngine> fixture
    ) : base(fixture) { }
}
