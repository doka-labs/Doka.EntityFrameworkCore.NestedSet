namespace Doka.EntityFrameworkCore.NestedSet.Tests.Sqlite;

/// <summary>Runs the shared composition model contracts on SQLite.</summary>
public sealed class HierarchyCompositionModelTests : Specifications.HierarchyCompositionModelTests,
    IClassFixture<ProviderFixture<ModelCompatibilityDatabase, SqliteEngine>>
{
    /// <summary>Uses the provider's class-owned model database.</summary>
    /// <param name="fixture">The SQLite fixture owning the test database.</param>
    public HierarchyCompositionModelTests(
        ProviderFixture<ModelCompatibilityDatabase, SqliteEngine> fixture
    ) : base(fixture) { }
}
