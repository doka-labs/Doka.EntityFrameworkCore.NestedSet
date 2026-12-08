namespace Doka.EntityFrameworkCore.NestedSet.Tests.PostgreSql;

/// <summary>Runs the shared AncestorIndexMigrationTests contract on this project's database provider.</summary>
[Collection("Ancestor index migrations")]
public sealed class AncestorIndexMigrationTests : Specifications.AncestorIndexMigrationTests
{
    /// <summary>Uses the provider assembly's isolated fixtures and test output.</summary>
    /// <param name="fixture">The fixture owned by this suite or its test collection.</param>
    public AncestorIndexMigrationTests(
        ProviderFixture<MigrationFixture, PostgreSqlEngine> fixture
    ) : base(fixture) { }
}
