namespace Doka.EntityFrameworkCore.NestedSet.Tests.SqlServer;

/// <summary>Runs the shared MigrationTests contract on this project's database provider.</summary>
public sealed class MigrationTests : Specifications.MigrationTests,
    IClassFixture<ProviderFixture<MigrationFixture, SqlServerEngine>>
{
    /// <summary>Uses the provider assembly's isolated fixtures and test output.</summary>
    /// <param name="fixture">The fixture owned by this suite or its test collection.</param>
    public MigrationTests(
        ProviderFixture<MigrationFixture, SqlServerEngine> fixture
    ) : base(fixture) { }
}
