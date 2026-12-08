namespace Doka.EntityFrameworkCore.NestedSet.Tests.SqlServer;

/// <summary>Runs the shared AncestorIndexSafeMigrationTests contract on this project's database provider.</summary>
public sealed class AncestorIndexSafeMigrationTests : Specifications.AncestorIndexSafeMigrationTests,
    IClassFixture<ProviderFixture<MigrationFixture, SqlServerEngine>>
{
    /// <summary>Uses the provider assembly's isolated fixtures and test output.</summary>
    /// <param name="fixture">The fixture owned by this suite or its test collection.</param>
    /// <param name="output">The retained diagnostic output of this suite.</param>
    public AncestorIndexSafeMigrationTests(
        ProviderFixture<MigrationFixture, SqlServerEngine> fixture,
        ITestOutputHelper output
    ) : base(fixture, output) { }
}
