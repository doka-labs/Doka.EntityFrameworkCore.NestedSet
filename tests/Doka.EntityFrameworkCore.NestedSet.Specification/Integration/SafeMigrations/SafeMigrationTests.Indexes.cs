using Doka.EntityFrameworkCore.SafeMigrations;

namespace Doka.EntityFrameworkCore.NestedSet.Tests;

public abstract partial class SafeMigrationTests
{
    /// <summary>Verifies replay reaches runtime guards and preserves the physical index catalog and data.</summary>
    /// <param name="qualifySchema">Whether the model preserves an explicit schema or database qualifier.</param>
    /// <returns>A task that completes after directly replaying the generated index operations.</returns>
    [Theory]
    [EngineInlineData(
        false,
        ExcludedEngines = ["PostgreSql"],
        Reason = "PostgreSQL runs the schema-qualified variant.")]
    [EngineInlineData(
        true,
        ExcludedEngines = ["Sqlite"],
        Reason = "SQLite has no schemas, so only the unqualified mapping applies.")]
    public async Task ExecuteOperationsAsync_GeneratedIndexOperations_ReplayWithoutCatalogOrDataChanges(
        bool qualifySchema
    )
    {
        // Arrange
        var engine = Engine;
        await using var database = await CreateDatabaseAsync(
            engine,
            qualifySchema,
            cancellationToken: TestContext.Current.CancellationToken);

        var chain = database.Scaffold(MigrationStage.Current, "SafeInitial");
        await database.MigrateAsync(chain, cancellationToken: TestContext.Current.CancellationToken, target: null);
        await database.SeedAsync(
            cancellationToken: TestContext.Current.CancellationToken,
            stage: MigrationStage.Current);

        await using var context = database.CreateContext(MigrationStage.Current, chain.Assembly);
        var operations = GetIndexOperations(chain, context);
        var indexesBefore = IndexSignatures(
            await database.ReadIndexesAsync(cancellationToken: TestContext.Current.CancellationToken));

        var nodesBefore = await database.ReadNodesAsync(
            cancellationToken: TestContext.Current.CancellationToken,
            stage: MigrationStage.Current);

        // Act
        await SafeMigrationTestServices.ExecuteOperationsAsync(
            context,
            operations,
            cancellationToken: TestContext.Current.CancellationToken);

        var report = await context
            .GetService<ISafeMigrationRunner>()
            .AnalyzeAsync(
                context,
                operations,
                new SafeMigrationRunOptions("nested-set-generated-index-replay"),
                CancellationToken.None);

        var indexesAfter = IndexSignatures(
            await database.ReadIndexesAsync(cancellationToken: TestContext.Current.CancellationToken));

        var nodesAfter = await database.ReadNodesAsync(
            cancellationToken: TestContext.Current.CancellationToken,
            stage: MigrationStage.Current);

        // Assert
        AssertFreshIndexOperations(engine, operations);
        Assert.All(
            operations,
            operation => Assert.Equal(database.Schema, ((EnsureIndexIntent)operation.Intent).Definition.Schema));

        Assert.Equal(SafeMigrationReportStatus.Ready, report.Status);
        Assert.Equal(operations.Length, report.Assessments.Count);
        Assert.All(
            report.Assessments,
            assessment =>
            {
                Assert.Equal(SafeMigrationObservedState.Matching, assessment.ObservedState);
                Assert.Equal(SafeMigrationAction.NoOp, assessment.Action);
            });

        Assert.Equal(indexesBefore, indexesAfter);
        Assert.Equal(nodesBefore, nodesAfter);
    }

    /// <summary>Verifies a same-name index with wrong columns is rejected without repairing external drift.</summary>
    /// <param name="qualifySchema">Whether the model preserves an explicit schema or database qualifier.</param>
    /// <returns>A task that completes after probing the generated operation against a corrupted index.</returns>
    [Theory]
    [EngineInlineData(
        false,
        ExcludedEngines = ["PostgreSql"],
        Reason = "PostgreSQL runs the schema-qualified variant.")]
    [EngineInlineData(
        true,
        ExcludedEngines = ["Sqlite"],
        Reason = "SQLite has no schemas, so only the unqualified mapping applies.")]
    public async Task AnalyzeAsync_SameNameWrongColumnIndex_FailsClosedAndPreservesData(
        bool qualifySchema
    )
    {
        // Arrange
        var engine = Engine;
        await using var database = await CreateDatabaseAsync(
            engine,
            qualifySchema,
            cancellationToken: TestContext.Current.CancellationToken);

        var chain = database.Scaffold(MigrationStage.Current, "SafeInitial");
        await database.MigrateAsync(chain, cancellationToken: TestContext.Current.CancellationToken, target: null);
        await database.SeedAsync(
            cancellationToken: TestContext.Current.CancellationToken,
            stage: MigrationStage.Current);

        await using var context = database.CreateContext(MigrationStage.Current, chain.Assembly);
        var operation = GetIndexOperations(chain, context)
            .Single(candidate => ((EnsureIndexIntent)candidate.Intent)
                .Definition
                .Keys
                .Select(key => key.Column)
                .SequenceEqual(["tree_scope", "tree_id", "left_bound"]));

        var definition = ((EnsureIndexIntent)operation.Intent).Definition;
        await SafeMigrationTestServices.IntroduceIndexDriftAsync(
            context,
            definition,
            "entry_depth",
            cancellationToken: TestContext.Current.CancellationToken);

        var indexesBefore = IndexSignatures(
            await database.ReadIndexesAsync(cancellationToken: TestContext.Current.CancellationToken));

        var nodesBefore = await database.ReadNodesAsync(
            cancellationToken: TestContext.Current.CancellationToken,
            stage: MigrationStage.Current);

        var historyBefore = (await context.Database.GetAppliedMigrationsAsync(CancellationToken.None)).ToArray();

        // Act
        var report = await context
            .GetService<ISafeMigrationRunner>()
            .AnalyzeAsync(
                context,
                [operation],
                new SafeMigrationRunOptions("nested-set-index-drift"),
                CancellationToken.None);

        var exception = await Record.ExceptionAsync(() => SafeMigrationTestServices.ExecuteOperationsAsync(
            context,
            [operation],
            cancellationToken: TestContext.Current.CancellationToken));

        var indexesAfter = IndexSignatures(
            await database.ReadIndexesAsync(cancellationToken: TestContext.Current.CancellationToken));

        var nodesAfter = await database.ReadNodesAsync(
            cancellationToken: TestContext.Current.CancellationToken,
            stage: MigrationStage.Current);

        var historyAfter = await context.Database.GetAppliedMigrationsAsync(CancellationToken.None);

        // Assert
        AssertRejectedIndexDrift(report, exception, engine);
        Assert.Equal(database.Schema, definition.Schema);
        Assert.Equal(indexesBefore, indexesAfter);
        Assert.Equal(nodesBefore, nodesAfter);
        Assert.Equal(chain.MigrationIds, historyBefore);
        Assert.Equal(historyBefore, historyAfter);
    }

    /// <summary>Verifies a pending migration rejects index drift before recording an unapplied upgrade.</summary>
    /// <param name="qualifySchema">Whether the model preserves an explicit schema or database qualifier.</param>
    /// <returns>A task that completes after verifying unchanged catalog, rows, and baseline history.</returns>
    [Theory]
    [EngineInlineData(
        false,
        ExcludedEngines = ["PostgreSql"],
        Reason = "PostgreSQL runs the schema-qualified variant.")]
    [EngineInlineData(
        true,
        ExcludedEngines = ["Sqlite"],
        Reason = "SQLite has no schemas, so only the unqualified mapping applies.")]
    public async Task AnalyzePendingMigrationsAsync_PendingUpgrade_RejectsIndexDriftWithoutAdvancingHistory(
        bool qualifySchema
    )
    {
        // Arrange
        var engine = Engine;
        await using var database = await CreateDatabaseAsync(
            engine,
            qualifySchema,
            cancellationToken: TestContext.Current.CancellationToken);

        var baseline = database.Scaffold(MigrationStage.Baseline, "SafeBaseline");
        await database.MigrateAsync(baseline, cancellationToken: TestContext.Current.CancellationToken, target: null);
        await database.SeedAsync(
            cancellationToken: TestContext.Current.CancellationToken,
            stage: MigrationStage.Baseline);

        var upgrade = database.Scaffold(MigrationStage.Current, "SafeScopeKey", baseline);
        await using var context = database.CreateContext(MigrationStage.Current, upgrade.Assembly);
        var allOperations = GetUpOperations(upgrade, context, 1);
        var indexOperations = GetIndexOperations(upgrade, context, 1);
        var operation = indexOperations.Single(candidate => ((EnsureIndexIntent)candidate.Intent)
            .Definition
            .Keys
            .Select(key => key.Column)
            .SequenceEqual(["tree_scope", "tree_id", "left_bound"]));

        var definition = ((EnsureIndexIntent)operation.Intent).Definition;

        // WHY: The pending upgrade must classify an externally created index before EF records its history row.
        await SafeMigrationTestServices.CreateConflictingIndexAsync(
            context,
            definition,
            "entry_depth",
            cancellationToken: TestContext.Current.CancellationToken);

        var indexesBefore = IndexSignatures(
            await database.ReadIndexesAsync(cancellationToken: TestContext.Current.CancellationToken));

        var checksBefore = await database.ReadChecksAsync(cancellationToken: TestContext.Current.CancellationToken);
        var columnsBefore = await database.ReadColumnTypesAsync(
            cancellationToken: TestContext.Current.CancellationToken);

        var foreignKeysBefore = ForeignKeySignatures(
            await database.ReadForeignKeysAsync(cancellationToken: TestContext.Current.CancellationToken));

        // WHY: The upgrade has not run; SQL Server still stores the historical Int32 coordinates.
        var nodesBefore = await database.ReadNodesAsync(
            cancellationToken: TestContext.Current.CancellationToken,
            stage: MigrationStage.Baseline);

        var historyBefore = (await context.Database.GetAppliedMigrationsAsync(CancellationToken.None)).ToArray();

        // Act
        var report = await context
            .GetService<ISafeMigrationRunner>()
            .AnalyzePendingMigrationsAsync(
                context,
                new SafeMigrationRunOptions("nested-set-pending-upgrade-drift"),
                CancellationToken.None);

        var indexesAfter = IndexSignatures(
            await database.ReadIndexesAsync(cancellationToken: TestContext.Current.CancellationToken));

        var checksAfter = await database.ReadChecksAsync(cancellationToken: TestContext.Current.CancellationToken);
        var columnsAfter = await database.ReadColumnTypesAsync(
            cancellationToken: TestContext.Current.CancellationToken);

        var foreignKeysAfter = ForeignKeySignatures(
            await database.ReadForeignKeysAsync(cancellationToken: TestContext.Current.CancellationToken));

        var nodesAfter = await database.ReadNodesAsync(
            cancellationToken: TestContext.Current.CancellationToken,
            stage: MigrationStage.Baseline);

        var historyAfter = await context.Database.GetAppliedMigrationsAsync(CancellationToken.None);

        // Assert
        AssertUpgradeIndexOperations(engine, indexOperations);
        Assert.Equal(allOperations.Length, report.Assessments.Count);
        AssertRejectedIndexDrift(report, definition.Name);

        if (engine != "Sqlite")
        {
            // WHY: Supported CHECK predicates must not conceal the independent, incompatible index definition.
            AssertApplicableIntegerChecks(report);
        }

        Assert.Equal(database.Schema, definition.Schema);
        Assert.Equal(indexesBefore, indexesAfter);
        Assert.Equal(checksBefore, checksAfter);
        Assert.Equal(columnsBefore, columnsAfter);
        Assert.Equal(foreignKeysBefore, foreignKeysAfter);
        Assert.Equal(nodesBefore, nodesAfter);
        Assert.Equal([baseline.MigrationIds[0]], historyBefore);
        Assert.Equal(historyBefore, historyAfter);
    }
}
