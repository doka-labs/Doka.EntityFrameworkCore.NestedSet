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
    public Task AnalyzePendingMigrationsAsync_UnqualifiedServerUpgradePreflight_ApprovesSupportedChecksWithoutMutation()
        => VerifyServerUpgradePreflightAsync(qualifySchema: false);

    /// <summary>Applies the populated integer upgrade of an unqualified hierarchy and replays its operations.</summary>
    /// <returns>A task that completes after checking schema, data, capacity, history, and actual guard replay.</returns>
    [Fact]
    public Task MigrateAsync_UnqualifiedServerCoordinateUpgrade_PreservesDataHistoryAndReplays()
        => VerifyServerCoordinateUpgradeAsync(qualifySchema: false);
}
