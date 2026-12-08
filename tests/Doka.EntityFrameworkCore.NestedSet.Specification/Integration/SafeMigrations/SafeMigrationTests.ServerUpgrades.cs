namespace Doka.EntityFrameworkCore.NestedSet.Tests;

public abstract partial class SafeMigrationTests
{
    /// <summary>Applies the populated integer upgrade of a schema-qualified hierarchy and replays its operations.</summary>
    /// <returns>A task that completes after checking schema, data, capacity, history, and actual guard replay.</returns>
    [EngineFact(
        ExcludedEngines = ["Sqlite", "SqlServer"],
        Reason = "SQLite and SQL Server upgrades are covered by their own provider tests.")]
    public Task MigrateAsync_QualifiedServerCoordinateUpgrade_PreservesDataHistoryAndReplays()
        => VerifyServerCoordinateUpgradeAsync(qualifySchema: true);
}
