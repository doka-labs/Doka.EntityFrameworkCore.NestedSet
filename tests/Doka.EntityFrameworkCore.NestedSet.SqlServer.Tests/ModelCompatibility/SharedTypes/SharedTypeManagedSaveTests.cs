namespace Doka.EntityFrameworkCore.NestedSet.Tests.SqlServer;

/// <summary>Runs the shared SharedTypeManagedSaveTests contract on this project's database provider.</summary>
public sealed class SharedTypeManagedSaveTests : Specifications.SharedTypeManagedSaveTests,
    IClassFixture<ProviderFixture<ModelCompatibilityDatabase, SqlServerEngine>>
{
    /// <summary>Uses the provider assembly's isolated fixtures and test output.</summary>
    /// <param name="fixture">The fixture owned by this suite or its test collection.</param>
    public SharedTypeManagedSaveTests(
        ProviderFixture<ModelCompatibilityDatabase, SqlServerEngine> fixture
    ) : base(fixture) { }
}
