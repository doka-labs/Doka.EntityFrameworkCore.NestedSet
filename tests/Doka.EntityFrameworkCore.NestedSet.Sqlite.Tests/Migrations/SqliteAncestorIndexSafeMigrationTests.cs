using Doka.EntityFrameworkCore.SafeMigrations;
using Microsoft.EntityFrameworkCore.Infrastructure;

namespace Doka.EntityFrameworkCore.NestedSet.Tests.Sqlite;

/// <summary>Runs the ancestor-index SafeMigrations case that only SQLite generated columns raise.</summary>
public sealed class SqliteAncestorIndexSafeMigrationTests : AncestorIndexSafeMigrationTestBase,
    IClassFixture<ProviderFixture<MigrationFixture, SqliteEngine>>
{
    /// <summary>Uses the SQLite-owned migration fixture.</summary>
    /// <param name="fixture">The fixture bound to this suite.</param>
    /// <param name="output">The retained diagnostic output for known adapter boundaries.</param>
    public SqliteAncestorIndexSafeMigrationTests(
        ProviderFixture<MigrationFixture, SqliteEngine> fixture,
        ITestOutputHelper output
    ) : base(fixture, output) { }

    /// <summary>
    /// Rejects a genuinely different ordinary SQLite generated column without changing rows or history.
    /// </summary>
    [Fact]
    public async Task AnalyzeAsync_OrdinarySqliteComputedFacets_RejectGuardedTableReplayWithoutMutation()
    {
        // Arrange
        await using var database = await CreateDatabaseAsync(
            "Sqlite",
            cancellationToken: TestContext.Current.CancellationToken);

        var chain = database.Scaffold(true, "AncestorOrdinaryInitial", enableIntegration: false);
        await database.MigrateAsync(
            chain,
            enableIntegration: false,
            cancellationToken: TestContext.Current.CancellationToken,
            enabled: true,
            target: null,
            adoptIndex: false,
            splitStructure: false);

        await database.PhysicalDatabase.SeedAsync(
            cancellationToken: TestContext.Current.CancellationToken,
            stage: MigrationStage.Current);

        var guarded = database.Scaffold(true, "AncestorSafeInitial");
        await using var context = database.CreateContext(assembly: guarded.Assembly);
        var operation = Assert.Single(
            guarded
                .GetMigration(context, 0)
                .UpOperations
                .OfType<SafeMigrationOperation>(),
            value => value.Intent is EnsureTableIntent { Definition.Table: MigrationContext.TableName });

        var before = await database.PhysicalDatabase.ReadNodesAsync(
            cancellationToken: TestContext.Current.CancellationToken,
            stage: MigrationStage.Current);

        var schemaBefore = await ReadGeneratedColumnAsync(
            context,
            "Sqlite",
            cancellationToken: TestContext.Current.CancellationToken);

        var indexesBefore = IndexSignatures(
            await database.PhysicalDatabase.ReadIndexesAsync(cancellationToken: TestContext.Current.CancellationToken));

        var historyBefore = (await context.Database.GetAppliedMigrationsAsync(CancellationToken.None)).ToArray();

        // Act
        var report = await context
            .GetService<ISafeMigrationRunner>()
            .AnalyzeAsync(
                context,
                [operation],
                new SafeMigrationRunOptions("nested-set-ordinary-sqlite-generated-drift"),
                CancellationToken.None);

        var exception = await Record.ExceptionAsync(() => SafeMigrationTestServices.ExecuteOperationsAsync(
            context,
            [operation],
            cancellationToken: TestContext.Current.CancellationToken));

        var after = await database.PhysicalDatabase.ReadNodesAsync(
            cancellationToken: TestContext.Current.CancellationToken,
            stage: MigrationStage.Current);

        var schemaAfter = await ReadGeneratedColumnAsync(
            context,
            "Sqlite",
            cancellationToken: TestContext.Current.CancellationToken);

        var indexesAfter = IndexSignatures(
            await database.PhysicalDatabase.ReadIndexesAsync(cancellationToken: TestContext.Current.CancellationToken));

        var historyAfter = (await context.Database.GetAppliedMigrationsAsync(CancellationToken.None)).ToArray();

        // Assert
        Assert.IsType<InvalidOperationException>(exception);
        Assert.Equal(SafeMigrationReportStatus.Blocked, report.Status);
        var assessment = Assert.Single(report.Assessments);
        Assert.Equal(SafeMigrationObservedState.Different, assessment.ObservedState);
        Assert.Equal(SafeMigrationAction.RejectDifferent, assessment.Action);
        Assert.Empty(schemaBefore.StoreType);
        Assert.True(schemaBefore.IsNullable);
        Assert.False(schemaBefore.IsStored);
        Assert.Equal(before, after);
        Assert.Equal(schemaBefore, schemaAfter);
        Assert.Equal(indexesBefore, indexesAfter);
        Assert.Equal(chain.MigrationIds, historyBefore);
        Assert.Equal(historyBefore, historyAfter);
    }
}
