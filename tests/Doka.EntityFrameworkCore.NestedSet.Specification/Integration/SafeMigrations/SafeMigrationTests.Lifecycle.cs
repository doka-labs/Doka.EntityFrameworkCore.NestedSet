using Doka.EntityFrameworkCore.SafeMigrations;
using Microsoft.EntityFrameworkCore.Migrations.Operations;

namespace Doka.EntityFrameworkCore.NestedSet.Tests;

public abstract partial class SafeMigrationTests
{
    /// <summary>Verifies fresh databases receive every index through generated safe migration operations.</summary>
    /// <param name="qualifySchema">Whether the model preserves an explicit schema or database qualifier.</param>
    /// <returns>A task that completes after applying and inspecting the generated migration.</returns>
    [Theory]
    [EngineInlineData(
        false,
        ExcludedEngines = ["PostgreSql"],
        Reason = "PostgreSQL runs the schema-qualified variant.")]
    [EngineInlineData(
        true,
        ExcludedEngines = ["Sqlite"],
        Reason = "SQLite has no schemas, so only the unqualified mapping applies.")]
    public async Task MigrateAsync_FreshMigration_CreatesEveryIndex(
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
        await using var context = database.CreateContext(MigrationStage.Current, chain.Assembly);
        var hierarchy = context
            .NestedSet<MigrationNode>()
            .ForScope(7);

        var operations = GetIndexOperations(chain, context);
        var beyondInt32 = (long)int.MaxValue + 1;

        // Act
        await database.MigrateAsync(chain, cancellationToken: TestContext.Current.CancellationToken, target: null);
        await hierarchy.InsertRootAsync(
            new MigrationNode
            {
                NodeId = 41,
                Payload = "parent payload",
            },
            treeId: 0,
            CancellationToken.None);

        await hierarchy.InsertChildAsync(
            new MigrationNode
            {
                NodeId = 42,
                Payload = "child payload",
            },
            41,
            cancellationToken: CancellationToken.None);

        var validationReport = await hierarchy
            .InTree(0)
            .ValidateAsync(NestedSetValidationLevel.Full, CancellationToken.None);

        var descendants = await hierarchy
            .DescendantsOf(41)
            .Select(node => node.NodeId)
            .ToArrayAsync(CancellationToken.None);

        await database.InsertNodeDirectlyAsync(
            new MigrationNode
            {
                NodeId = 43,
                Scope = 7,
                TreeId = 19,
                Left = beyondInt32,
                Right = beyondInt32 + 1,
                Position = beyondInt32,
                Payload = "large coordinates",
            },
            cancellationToken: TestContext.Current.CancellationToken);

        var largeNode = (await database.ReadNodesAsync(
            cancellationToken: TestContext.Current.CancellationToken,
            stage: MigrationStage.Current)).Single(node => node.NodeId == 43);

        // WHY: Index analysis needs the containing table; analyze after the complete migration has created it.
        var report = await context
            .GetService<ISafeMigrationRunner>()
            .AnalyzeAsync(
                context,
                operations,
                new SafeMigrationRunOptions("nested-set-fresh-index-contract"),
                CancellationToken.None);

        var indexes = await database.ReadIndexesAsync(cancellationToken: TestContext.Current.CancellationToken);
        var checks = await database.ReadChecksAsync(cancellationToken: TestContext.Current.CancellationToken);
        var foreignKeys = await database.ReadForeignKeysAsync(cancellationToken: TestContext.Current.CancellationToken);
        var columnTypes = await database.ReadColumnTypesAsync(cancellationToken: TestContext.Current.CancellationToken);

        // Assert
        Assert.True(validationReport.IsValid);
        Assert.Equal([42], descendants);
        Assert.Equal(
            (beyondInt32, beyondInt32 + 1, beyondInt32),
            (largeNode.Left, largeNode.Right, largeNode.Position));

        AssertFreshIndexOperations(engine, operations);
        Assert.All(
            operations,
            operation => Assert.Equal(database.Schema, ((EnsureIndexIntent)operation.Intent).Definition.Schema));

        Assert.Contains(
            "CreateCompositeIndexIfNotExistsFromModel",
            chain.LatestMigrationCode,
            StringComparison.Ordinal);

        Assert.DoesNotContain(
            chain.GetMigration(context, 0)
                .UpOperations,
            operation => operation is CreateIndexOperation);

        Assert.Equal(SafeMigrationReportStatus.Ready, report.Status);
        Assert.Equal(operations.Length, report.Assessments.Count);
        Assert.All(
            report.Assessments,
            assessment =>
            {
                Assert.Equal(SafeMigrationObservedState.Matching, assessment.ObservedState);
                Assert.Equal(SafeMigrationAction.NoOp, assessment.Action);
            });

        AssertCurrentPhysicalContract(engine, indexes, checks, foreignKeys, columnTypes);
    }

    /// <summary>
    /// Approves supported integer and CHECK upgrades of a schema-qualified hierarchy without mutation.
    /// </summary>
    /// <returns>A task that completes after comparing data, catalog, and migration history.</returns>
    [EngineFact(
        ExcludedEngines = ["Sqlite", "SqlServer"],
        Reason = "SQLite and SQL Server upgrades are covered by their own provider tests.")]
    public async Task AnalyzePendingMigrationsAsync_QualifiedServerUpgradePreflight_ApprovesChecksWithoutMutation()
    {
        // Arrange
        await using var database = await CreateDatabaseAsync(
            Engine,
            true,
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
}
