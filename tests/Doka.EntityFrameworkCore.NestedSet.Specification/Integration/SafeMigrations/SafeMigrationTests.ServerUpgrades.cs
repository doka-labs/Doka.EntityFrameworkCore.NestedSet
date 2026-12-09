using Doka.EntityFrameworkCore.SafeMigrations;

namespace Doka.EntityFrameworkCore.NestedSet.Tests;

public abstract partial class SafeMigrationTests
{
    /// <summary>
    /// Applies the populated integer upgrade of a schema-qualified hierarchy and replays its operations.
    /// </summary>
    /// <returns>A task that completes after checking schema, data, capacity, history, and actual guard
    /// replay.</returns>
    [EngineFact(
        ExcludedEngines = ["Sqlite", "SqlServer"],
        Reason = "SQLite and SQL Server upgrades are covered by their own provider tests.")]
    public async Task MigrateAsync_QualifiedServerCoordinateUpgrade_PreservesDataHistoryAndReplays()
    {
        // Arrange
        await using var database = await CreateDatabaseAsync(
            Engine,
            true,
            cancellationToken: TestContext.Current.CancellationToken);

        var (_, upgrade) = await ArrangeServerUpgradeAsync(
            database,
            cancellationToken: TestContext.Current.CancellationToken);

        var nodesBefore = await database.ReadNodesAsync(
            cancellationToken: TestContext.Current.CancellationToken,
            stage: MigrationStage.Baseline);

        await using var context = database.CreateContext(MigrationStage.Current, upgrade.Assembly);

        // WHY: Replay the generated safe intents, including guarded index drops, so migration history
        // cannot hide a broken runtime postcondition or no-op guard.
        var replayOperations = GetUpOperations(upgrade, context, 1)
            .OfType<SafeMigrationOperation>()
            .ToArray();

        var beyondInt32 = (long)int.MaxValue + 1;

        // Act
        await database.MigrateAsync(upgrade, cancellationToken: TestContext.Current.CancellationToken, target: null);
        var nodesAfter = await database.ReadNodesAsync(
            cancellationToken: TestContext.Current.CancellationToken,
            stage: MigrationStage.Current);

        await database.InsertNodeDirectlyAsync(
            new MigrationNode
            {
                NodeId = 43,
                Scope = 7,
                TreeId = 19,
                Left = beyondInt32,
                Right = beyondInt32 + 1,
                Position = beyondInt32,
                Payload = "upgraded Int64 coordinates",
            },
            cancellationToken: TestContext.Current.CancellationToken);

        var beforeReplay = await ReadCatalogSnapshotAsync(
            database,
            MigrationStage.Current,
            cancellationToken: TestContext.Current.CancellationToken);

        var history = (await context.Database.GetAppliedMigrationsAsync(CancellationToken.None)).ToArray();
        await SafeMigrationTestServices.ExecuteOperationsAsync(
            context,
            replayOperations,
            cancellationToken: TestContext.Current.CancellationToken);

        var replayReport = await context
            .GetService<ISafeMigrationRunner>()
            .AnalyzeAsync(
                context,
                replayOperations,
                new SafeMigrationRunOptions("nested-set-supported-upgrade-replay"),
                CancellationToken.None);

        var afterReplay = await ReadCatalogSnapshotAsync(
            database,
            MigrationStage.Current,
            cancellationToken: TestContext.Current.CancellationToken);

        var historyAfterReplay = await context.Database.GetAppliedMigrationsAsync(CancellationToken.None);

        // Assert
        AssertServerCoordinateUpgrade(
            Engine,
            new ServerCoordinateUpgrade(
                nodesBefore,
                nodesAfter,
                beyondInt32,
                upgrade.MigrationIds,
                history,
                beforeReplay,
                replayOperations,
                replayReport,
                afterReplay,
                historyAfterReplay));
    }
}
