namespace Doka.EntityFrameworkCore.NestedSet.Tests.MySql;

/// <summary>Runs the SafeMigrations cases of the MySQL provider on this engine.</summary>
public sealed class MySqlSafeMigrationTests : MySqlSafeMigrationTestBase,
    IClassFixture<ProviderFixture<MigrationFixture, MySqlEngine>>
{
    /// <summary>Uses the provider assembly's isolated fixtures and test output.</summary>
    /// <param name="fixture">The fixture owned by this suite or its test collection.</param>
    public MySqlSafeMigrationTests(
        ProviderFixture<MigrationFixture, MySqlEngine> fixture
    ) : base(fixture) { }
}
