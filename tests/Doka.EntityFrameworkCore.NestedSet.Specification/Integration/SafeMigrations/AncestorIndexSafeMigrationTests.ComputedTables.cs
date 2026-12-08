using Doka.EntityFrameworkCore.SafeMigrations;

namespace Doka.EntityFrameworkCore.NestedSet.Tests;

public abstract partial class AncestorIndexSafeMigrationTests
{
    /// <summary>Creates and replays the exact generated schema through the optional adapters.</summary>
    [Fact]
    public async Task AnalyzePendingMigrationsAsync_FreshComputedTableMigration_PreservesFacetsHistoryAndReplay()
    {
        // Arrange
        var engine = Engine;
        await using var database = await CreateDatabaseAsync(
            engine,
            cancellationToken: TestContext.Current.CancellationToken);

        var chain = database.Scaffold(true, "AncestorSafeInitial");
        await using var context = database.CreateContext(assembly: chain.Assembly);

        // Act
        var report = await context
            .GetService<ISafeMigrationRunner>()
            .AnalyzePendingMigrationsAsync(
                context,
                new SafeMigrationRunOptions("nested-set-fresh-ancestor-column"),
                CancellationToken.None);

        var tablesAfterPreflight = await ReadHierarchyTableCountAsync(
            context,
            engine,
            cancellationToken: TestContext.Current.CancellationToken);

        var historyAfterPreflight =
            (await context.Database.GetAppliedMigrationsAsync(CancellationToken.None)).ToArray();

        await database.MigrateAsync(
            chain,
            cancellationToken: TestContext.Current.CancellationToken,
            enabled: true,
            target: null,
            adoptIndex: false,
            enableIntegration: true,
            splitStructure: false);

        await database.PhysicalDatabase.SeedAsync(
            cancellationToken: TestContext.Current.CancellationToken,
            stage: MigrationStage.Current);

        var beforeReplay = await database.PhysicalDatabase.ReadNodesAsync(
            cancellationToken: TestContext.Current.CancellationToken,
            stage: MigrationStage.Current);

        var flags = await ReadFlagsAsync(context, cancellationToken: TestContext.Current.CancellationToken);
        var schema = await ReadGeneratedColumnAsync(
            context,
            engine,
            cancellationToken: TestContext.Current.CancellationToken);

        var indexes = await database.PhysicalDatabase.ReadIndexesAsync(
            cancellationToken: TestContext.Current.CancellationToken);

        var history = (await context.Database.GetAppliedMigrationsAsync(CancellationToken.None)).ToArray();
        var operations = chain
            .GetMigration(context, 0)
            .UpOperations
            .ToArray();

        await SafeMigrationTestServices.ExecuteOperationsAsync(
            context,
            operations,
            cancellationToken: TestContext.Current.CancellationToken);

        var replay = await context
            .GetService<ISafeMigrationRunner>()
            .AnalyzeAsync(
                context,
                operations,
                new SafeMigrationRunOptions("nested-set-fresh-ancestor-replay"),
                CancellationToken.None);

        var afterReplay = await database.PhysicalDatabase.ReadNodesAsync(
            cancellationToken: TestContext.Current.CancellationToken,
            stage: MigrationStage.Current);

        var flagsAfterReplay = await ReadFlagsAsync(context, cancellationToken: TestContext.Current.CancellationToken);
        var schemaAfterReplay = await ReadGeneratedColumnAsync(
            context,
            engine,
            cancellationToken: TestContext.Current.CancellationToken);

        var indexesAfterReplay = IndexSignatures(
            await database.PhysicalDatabase.ReadIndexesAsync(cancellationToken: TestContext.Current.CancellationToken));

        var historyAfterReplay = (await context.Database.GetAppliedMigrationsAsync(CancellationToken.None)).ToArray();

        // Assert
        Assert.Equal(SafeMigrationReportStatus.Ready, report.Status);
        Assert.Contains(
            report.Assessments,
            assessment => assessment is
            {
                OperationKind: SafeMigrationOperationKind.EnsureTable, Action: SafeMigrationAction.Apply,
            });

        Assert.Equal(0, tablesAfterPreflight);
        Assert.Empty(historyAfterPreflight);
        Assert.Equal(2, beforeReplay.Length);
        Assert.Equal([true, false], flags);
        AssertGeneratedColumn(schema, engine);
        AssertAncestorIndex(indexes, engine);
        Assert.Equal(chain.MigrationIds, history);
        AssertMatchingReplay(replay, operations.Length);
        Assert.Equal(beforeReplay, afterReplay);
        Assert.Equal(flags, flagsAfterReplay);
        Assert.Equal(schema, schemaAfterReplay);
        Assert.Equal(IndexSignatures(indexes), indexesAfterReplay);
        Assert.Equal(chain.MigrationIds, historyAfterReplay);
    }
}
