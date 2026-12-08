namespace Doka.EntityFrameworkCore.NestedSet.Tests.SqlServer;

/// <summary>Runs the SafeMigrations cases that only SQL Server supports.</summary>
public sealed partial class SqlServerSafeMigrationTests : SafeMigrationTestBase,
    IClassFixture<ProviderFixture<MigrationFixture, SqlServerEngine>>
{
    /// <summary>Uses the SQL Server-owned migration fixture.</summary>
    /// <param name="fixture">The fixture bound to this suite.</param>
    public SqlServerSafeMigrationTests(
        ProviderFixture<MigrationFixture, SqlServerEngine> fixture
    ) : base(fixture) { }
}
