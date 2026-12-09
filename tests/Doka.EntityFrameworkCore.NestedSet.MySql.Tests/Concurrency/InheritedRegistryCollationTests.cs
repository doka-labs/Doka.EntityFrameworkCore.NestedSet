namespace Doka.EntityFrameworkCore.NestedSet.Tests.MySql;

/// <summary>Runs the Doka family's inherited registry-collation regressions on MySQL.</summary>
public sealed class InheritedRegistryCollationTests : InheritedRegistryCollationTestBase,
    IClassFixture<ProviderFixture<ModelCompatibilityDatabase, MySqlEngine>>
{
    /// <summary>Uses the model database owned by this engine's test collection.</summary>
    /// <param name="fixture">The exact MySql resource owner.</param>
    public InheritedRegistryCollationTests(
        ProviderFixture<ModelCompatibilityDatabase, MySqlEngine> fixture
    ) : base(fixture) { }
}
