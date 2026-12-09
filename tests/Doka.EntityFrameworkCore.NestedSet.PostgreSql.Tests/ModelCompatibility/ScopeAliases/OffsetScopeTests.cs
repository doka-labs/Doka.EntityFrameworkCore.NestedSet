namespace Doka.EntityFrameworkCore.NestedSet.Tests.PostgreSql;

/// <summary>Runs the shared OffsetScopeTests contract on this project's database provider.</summary>
public sealed class OffsetScopeTests : Specifications.OffsetScopeTests,
    IClassFixture<ProviderFixture<ModelCompatibilityDatabase, PostgreSqlEngine>>
{
    /// <summary>Uses the provider assembly's isolated fixtures and test output.</summary>
    /// <param name="fixture">The fixture owned by this suite or its test collection.</param>
    public OffsetScopeTests(
        ProviderFixture<ModelCompatibilityDatabase, PostgreSqlEngine> fixture
    ) : base(fixture) { }
}
