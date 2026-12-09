namespace Doka.EntityFrameworkCore.NestedSet.Tests.PostgreSql;

/// <summary>Runs indexed ancestor query contracts on PostgreSQL.</summary>
public sealed class AncestorIndexQueryTests : Specifications.AncestorIndexQueryTests,
    IClassFixture<ProviderFixture<ModelCompatibilityDatabase, PostgreSqlEngine>>
{
    /// <summary>Uses the class-owned PostgreSQL model database.</summary>
    /// <param name="fixture">The exact PostgreSQL provider fixture.</param>
    public AncestorIndexQueryTests(
        ProviderFixture<ModelCompatibilityDatabase, PostgreSqlEngine> fixture
    ) : base(fixture) { }
}
