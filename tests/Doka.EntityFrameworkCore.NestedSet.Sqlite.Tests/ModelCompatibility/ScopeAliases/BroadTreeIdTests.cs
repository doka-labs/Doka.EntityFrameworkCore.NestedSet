namespace Doka.EntityFrameworkCore.NestedSet.Tests.Sqlite;

/// <summary>Runs the shared BroadTreeIdTests contract on this project's database provider.</summary>
public sealed class BroadTreeIdTests : Specifications.BroadTreeIdTests,
    IClassFixture<ProviderFixture<ModelCompatibilityDatabase, SqliteEngine>>
{
    /// <summary>Uses the provider assembly's isolated fixtures and test output.</summary>
    /// <param name="fixture">The fixture owned by this suite or its test collection.</param>
    public BroadTreeIdTests(
        ProviderFixture<ModelCompatibilityDatabase, SqliteEngine> fixture
    ) : base(fixture) { }
}
