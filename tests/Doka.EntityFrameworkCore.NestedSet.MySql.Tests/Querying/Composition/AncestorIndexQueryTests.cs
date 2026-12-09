namespace Doka.EntityFrameworkCore.NestedSet.Tests.MySql;

/// <summary>Runs indexed ancestor query contracts on Doka MySQL.</summary>
public sealed class AncestorIndexQueryTests : Specifications.AncestorIndexQueryTests,
    IClassFixture<ProviderFixture<ModelCompatibilityDatabase, MySqlEngine>>
{
    /// <summary>Uses the class-owned MySQL model database.</summary>
    /// <param name="fixture">The exact MySQL provider fixture.</param>
    public AncestorIndexQueryTests(
        ProviderFixture<ModelCompatibilityDatabase, MySqlEngine> fixture
    ) : base(fixture) { }
}
