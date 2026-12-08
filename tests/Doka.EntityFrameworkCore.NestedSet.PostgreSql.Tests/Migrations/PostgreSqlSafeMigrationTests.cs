namespace Doka.EntityFrameworkCore.NestedSet.Tests.PostgreSql;

/// <summary>Runs the SafeMigrations cases that only PostgreSQL supports.</summary>
public sealed partial class PostgreSqlSafeMigrationTests : SafeMigrationTestBase,
    IClassFixture<ProviderFixture<MigrationFixture, PostgreSqlEngine>>
{
    /// <summary>Uses the PostgreSQL-owned migration fixture.</summary>
    /// <param name="fixture">The fixture bound to this suite.</param>
    public PostgreSqlSafeMigrationTests(
        ProviderFixture<MigrationFixture, PostgreSqlEngine> fixture
    ) : base(fixture) { }
}
