namespace Doka.EntityFrameworkCore.NestedSet.Tests.PostgreSql;

/// <summary>Runs the shared hierarchy semantic contracts on PostgreSql.</summary>
public sealed class HierarchyCompositionSemanticTests : Specifications.HierarchyCompositionSemanticTests,
    IClassFixture<ProviderFixture<ModelCompatibilityDatabase, PostgreSqlEngine>>
{
    /// <summary>Uses the provider's class-owned model database.</summary>
    /// <param name="fixture">The PostgreSql fixture owning the test database.</param>
    public HierarchyCompositionSemanticTests(
        ProviderFixture<ModelCompatibilityDatabase, PostgreSqlEngine> fixture
    ) : base(fixture) { }
}
