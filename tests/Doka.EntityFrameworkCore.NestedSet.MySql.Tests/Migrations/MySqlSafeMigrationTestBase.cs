using System.Data.Common;
using Doka.EntityFrameworkCore.SafeMigrations;

namespace Doka.EntityFrameworkCore.NestedSet.Tests.MySql;

/// <summary>Runs the SafeMigrations cases that only the MySQL provider owns.</summary>
public abstract class MySqlSafeMigrationTestBase : SafeMigrationTestBase
{
    /// <summary>Uses the engine-bound migration fixture of the concrete suite.</summary>
    /// <param name="fixture">The fixture bound to the concrete suite.</param>
    protected MySqlSafeMigrationTestBase(
        IProviderFixture<MigrationFixture> fixture
    ) : base(fixture) { }

    /// <summary>Verifies foreign database qualifiers cannot change either populated hierarchy database.</summary>
    /// <returns>A task that completes after analysis and runtime execution reject the mismatched database.</returns>
    [Fact]
    public async Task AnalyzeAsync_ForeignDatabaseQualifier_IsRejectedBeforeEitherDatabaseChanges()
    {
        // Arrange
        var engine = Engine;
        await using var selected = await CreateDatabaseAsync(
            engine,
            true,
            cancellationToken: TestContext.Current.CancellationToken);

        await using var foreign = await CreateDatabaseAsync(
            engine,
            true,
            cancellationToken: TestContext.Current.CancellationToken);

        var selectedBaseline = selected.Scaffold(MigrationStage.Baseline, "SafeSelectedBaseline");
        var foreignBaseline = foreign.Scaffold(MigrationStage.Baseline, "SafeForeignBaseline");
        await selected.MigrateAsync(
            selectedBaseline,
            cancellationToken: TestContext.Current.CancellationToken,
            target: null);

        await foreign.MigrateAsync(
            foreignBaseline,
            cancellationToken: TestContext.Current.CancellationToken,
            target: null);

        await selected.SeedAsync(
            cancellationToken: TestContext.Current.CancellationToken,
            stage: MigrationStage.Current);

        await foreign.SeedAsync(
            cancellationToken: TestContext.Current.CancellationToken,
            stage: MigrationStage.Current);

        // WHY: Analysis requires the runtime model and migration snapshot to agree before checking qualifiers.
        var selectedUpgrade = selected.Scaffold(MigrationStage.Current, "SafeSelectedScopeKey", selectedBaseline);
        var foreignUpgrade = foreign.Scaffold(MigrationStage.Current, "SafeForeignScopeKey", foreignBaseline);
        await using var foreignContext = foreign.CreateContext(MigrationStage.Current, foreignUpgrade.Assembly);
        await using var selectedContext = selected.CreateContext(MigrationStage.Current, selectedUpgrade.Assembly);
        var operation = GetIndexOperations(foreignUpgrade, foreignContext, 1)
            .Single(candidate => ((EnsureIndexIntent)candidate.Intent)
                .Definition
                .Keys
                .Select(key => key.Column)
                .SequenceEqual(["tree_scope", "tree_id", "left_bound"]));

        var definition = ((EnsureIndexIntent)operation.Intent).Definition;
        var selectedIndexesBefore = IndexSignatures(
            await selected.ReadIndexesAsync(cancellationToken: TestContext.Current.CancellationToken));

        var foreignIndexesBefore = IndexSignatures(
            await foreign.ReadIndexesAsync(cancellationToken: TestContext.Current.CancellationToken));

        var selectedNodesBefore = await selected.ReadNodesAsync(
            cancellationToken: TestContext.Current.CancellationToken,
            stage: MigrationStage.Current);

        var foreignNodesBefore = await foreign.ReadNodesAsync(
            cancellationToken: TestContext.Current.CancellationToken,
            stage: MigrationStage.Current);

        // WHY: Both databases have the same table and data. Stripping or honoring the foreign qualifier would
        // create the missing index in one database, so both physical catalogs must remain unchanged.
        // Act
        var report = await selectedContext
            .GetService<ISafeMigrationRunner>()
            .AnalyzeAsync(
                selectedContext,
                [operation],
                new SafeMigrationRunOptions("nested-set-foreign-database-qualifier"),
                CancellationToken.None);

        var exception = await Record.ExceptionAsync(() => SafeMigrationTestServices.ExecuteOperationsAsync(
            selectedContext,
            [operation],
            cancellationToken: TestContext.Current.CancellationToken));

        // Assert
        Assert.NotNull(foreign.Schema);
        Assert.NotEqual(selected.Schema, foreign.Schema);
        Assert.Equal(foreign.Schema, definition.Schema);
        Assert.Equal(SafeMigrationReportStatus.Blocked, report.Status);
        var assessment = Assert.Single(report.Assessments);
        Assert.Equal(SafeMigrationObservedState.Unsupported, assessment.ObservedState);
        Assert.Equal(SafeMigrationAction.RejectUnsupported, assessment.Action);
        Assert.Equal("database_qualifier_mismatch", assessment.AnalysisCode);

        // WHY: Correlated MySQL guards expose their code separately and preserve the original native failure.
        var runtimeException = Assert.IsType<SafeMigrationExecutionException>(exception);
        Assert.Equal("doka_sm_unsupported", runtimeException.GuardCode);

        var databaseException = Assert.IsType<DbException>(runtimeException.InnerException, exactMatch: false);
        Assert.Contains("doka_sm_unsupported", databaseException.Message, StringComparison.OrdinalIgnoreCase);
        Assert.Equal(
            selectedIndexesBefore,
            IndexSignatures(await selected.ReadIndexesAsync(cancellationToken: TestContext.Current.CancellationToken)));

        Assert.Equal(
            foreignIndexesBefore,
            IndexSignatures(await foreign.ReadIndexesAsync(cancellationToken: TestContext.Current.CancellationToken)));

        Assert.Equal(
            selectedNodesBefore,
            await selected.ReadNodesAsync(
                cancellationToken: TestContext.Current.CancellationToken,
                stage: MigrationStage.Current));

        Assert.Equal(
            foreignNodesBefore,
            await foreign.ReadNodesAsync(
                cancellationToken: TestContext.Current.CancellationToken,
                stage: MigrationStage.Current));
    }

    /// <summary>Approves supported integer and CHECK upgrades of an unqualified hierarchy without mutation.</summary>
    /// <returns>A task that completes after comparing data, catalog, and migration history.</returns>
    [Fact]
    public async Task AnalyzePendingMigrationsAsync_UnqualifiedServerUpgradePreflight_ApprovesChecksWithoutMutation()
    {
        // Arrange
        await using var database = await CreateDatabaseAsync(
            Engine,
            false,
            cancellationToken: TestContext.Current.CancellationToken);

        var (baseline, upgrade) = await ArrangeServerUpgradeAsync(
            database,
            cancellationToken: TestContext.Current.CancellationToken);

        await using var context = database.CreateContext(MigrationStage.Current, upgrade.Assembly);
        var operations = GetUpOperations(upgrade, context, 1);
        var indexOperations = GetIndexOperations(upgrade, context, 1);
        var before = await ReadCatalogSnapshotAsync(
            database,
            MigrationStage.Baseline,
            cancellationToken: TestContext.Current.CancellationToken);

        var historyBefore = (await context.Database.GetAppliedMigrationsAsync(CancellationToken.None)).ToArray();

        // Act
        var report = await context
            .GetService<ISafeMigrationRunner>()
            .AnalyzePendingMigrationsAsync(
                context,
                new SafeMigrationRunOptions("nested-set-server-upgrade"),
                CancellationToken.None);

        var after = await ReadCatalogSnapshotAsync(
            database,
            MigrationStage.Baseline,
            cancellationToken: TestContext.Current.CancellationToken);

        var historyAfter = await context.Database.GetAppliedMigrationsAsync(CancellationToken.None);

        // Assert
        AssertServerUpgradePreflight(
            Engine,
            new ServerUpgradePreflight(
                database.Schema,
                operations.Length,
                indexOperations,
                report,
                before,
                after,
                baseline.MigrationIds[0],
                historyBefore,
                historyAfter));
    }

    /// <summary>Applies the populated integer upgrade of an unqualified hierarchy and replays its operations.</summary>
    /// <returns>A task that completes after checking schema, data, capacity, history, and actual guard
    /// replay.</returns>
    [Fact]
    public async Task MigrateAsync_UnqualifiedServerCoordinateUpgrade_PreservesDataHistoryAndReplays()
    {
        // Arrange
        await using var database = await CreateDatabaseAsync(
            Engine,
            false,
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
