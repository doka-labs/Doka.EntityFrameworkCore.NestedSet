namespace Doka.EntityFrameworkCore.NestedSet.Tests.MariaDb;

/// <summary>Runs the shared ScopeAliasRefreshTests contract on this project's database provider.</summary>
public sealed class ScopeAliasRefreshTests : Specifications.ScopeAliasRefreshTests,
    IClassFixture<ProviderFixture<ModelCompatibilityDatabase, MariaDbEngine>>
{
    /// <summary>Uses the provider assembly's isolated fixtures and test output.</summary>
    /// <param name="fixture">The fixture owned by this suite or its test collection.</param>
    public ScopeAliasRefreshTests(
        ProviderFixture<ModelCompatibilityDatabase, MariaDbEngine> fixture
    ) : base(fixture) { }
}
