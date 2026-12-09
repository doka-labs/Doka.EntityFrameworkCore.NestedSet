using Doka.EntityFrameworkCore.SafeMigrations;

namespace Doka.EntityFrameworkCore.NestedSet.Tests;

public abstract partial class SafeMigrationTestBase
{
    /// <summary>Migrates and seeds the historical baseline and scaffolds the pending integer upgrade.</summary>
    /// <param name="database">The isolated database that receives the baseline.</param>
    /// <param name="cancellationToken">Cancels this operation without interrupting resource cleanup.</param>
    /// <returns>The applied baseline chain and the pending upgrade chain built on it.</returns>
    protected static async Task<(MigrationChain Baseline, MigrationChain Upgrade)> ArrangeServerUpgradeAsync(
        MigrationDatabase database,
        CancellationToken cancellationToken
    )
    {
        var baseline = database.Scaffold(MigrationStage.Baseline, "SafeBaseline");
        await database.MigrateAsync(baseline, cancellationToken: cancellationToken, target: null);
        await database.SeedAsync(cancellationToken: cancellationToken, stage: MigrationStage.Baseline);

        return (baseline, database.Scaffold(MigrationStage.Current, "SafeScopeKey", baseline));
    }

    /// <summary>Reads the physical catalog and the persisted hierarchy for an exact before/after comparison.</summary>
    /// <param name="database">The database whose catalog and rows are read.</param>
    /// <param name="stage">The schema shape that currently exists in the database.</param>
    /// <param name="cancellationToken">Cancels this operation without interrupting resource cleanup.</param>
    /// <returns>Indexes, checks, foreign keys, column types and rows read in one consistent order.</returns>
    protected static async Task<CatalogSnapshot> ReadCatalogSnapshotAsync(
        MigrationDatabase database,
        MigrationStage stage,
        CancellationToken cancellationToken
    ) => new(
        await database.ReadIndexesAsync(cancellationToken: cancellationToken),
        await database.ReadChecksAsync(cancellationToken: cancellationToken),
        await database.ReadForeignKeysAsync(cancellationToken: cancellationToken),
        await database.ReadColumnTypesAsync(cancellationToken: cancellationToken),
        await database.ReadNodesAsync(cancellationToken: cancellationToken, stage: stage));

    /// <summary>
    /// Asserts a ready preflight that approves the integer upgrade and left the historical database unchanged.
    /// </summary>
    /// <param name="engine">The selected database engine.</param>
    /// <param name="preflight">The generated operations, the report and the state around the analysis.</param>
    protected static void AssertServerUpgradePreflight(
        string engine,
        ServerUpgradePreflight preflight
    )
    {
        AssertUpgradeIndexOperations(engine, preflight.IndexOperations);
        Assert.All(
            preflight.IndexOperations,
            operation => Assert.Equal(preflight.Schema, ((EnsureIndexIntent)operation.Intent).Definition.Schema));

        Assert.Equal(preflight.OperationCount, preflight.Report.Assessments.Count);
        Assert.True(
            preflight.Report.Status == SafeMigrationReportStatus.Ready,
            string.Join(
                Environment.NewLine,
                preflight.Report.Assessments.Select(assessment
                    => $"{assessment.OperationKind}: {assessment.Action}, {assessment.AnalysisCode}")));

        AssertApplicableIntegerChecks(preflight.Report);
        var alterations = preflight
            .Report
            .Assessments
            .Where(assessment => assessment.OperationKind == SafeMigrationOperationKind.AlterColumn)
            .ToArray();

        Assert.Equal(3, alterations.Length);
        Assert.All(
            alterations,
            assessment =>
            {
                // WHY: Widening repairs an existing, different column; Apply denotes creation of a missing object.
                Assert.Equal(SafeMigrationObservedState.Different, assessment.ObservedState);
                Assert.Equal(SafeMigrationAction.Repair, assessment.Action);
                Assert.Equal("classified_different", assessment.AnalysisCode);
                Assert.Equal("different_repair", assessment.DecisionCode);
            });

        AssertUnchangedCatalog(preflight.Before, preflight.After);
        Assert.Equal([preflight.BaselineMigrationId], preflight.HistoryBefore);
        Assert.Equal(preflight.HistoryBefore, preflight.HistoryAfter);
    }

    /// <summary>
    /// Asserts the upgraded schema, the preserved and Int64 rows, and a replay that changed nothing.
    /// </summary>
    /// <param name="engine">The selected database engine.</param>
    /// <param name="upgrade">The applied upgrade, the replay report and the state around the replay.</param>
    protected static void AssertServerCoordinateUpgrade(
        string engine,
        ServerCoordinateUpgrade upgrade
    )
    {
        var beforeReplay = upgrade.BeforeReplay;
        Assert.Equal(2, upgrade.NodesBefore.Length);
        Assert.Equal(upgrade.NodesBefore, upgrade.NodesAfter);
        AssertCurrentPhysicalContract(
            engine,
            beforeReplay.Indexes,
            beforeReplay.Checks,
            beforeReplay.ForeignKeys,
            beforeReplay.ColumnTypes);

        Assert.Equal(upgrade.MigrationIds, upgrade.History);
        var largeNode = Assert.Single(beforeReplay.Nodes, node => node.NodeId == 43);
        Assert.Equal(
            (upgrade.LargeCoordinate, upgrade.LargeCoordinate + 1, upgrade.LargeCoordinate),
            (largeNode.Left, largeNode.Right, largeNode.Position));

        Assert.NotEmpty(upgrade.ReplayOperations);
        Assert.Equal(SafeMigrationReportStatus.Ready, upgrade.ReplayReport.Status);
        Assert.Equal(upgrade.ReplayOperations.Length, upgrade.ReplayReport.Assessments.Count);
        Assert.Equal(
            3,
            upgrade.ReplayReport.Assessments.Count(assessment
                => assessment.OperationKind == SafeMigrationOperationKind.DropIndex));

        Assert.All(
            upgrade.ReplayReport.Assessments,
            assessment =>
            {
                // WHY: An idempotent drop succeeds when its old object is absent; retained objects must match.
                var expectedState = assessment.OperationKind == SafeMigrationOperationKind.DropIndex
                    ? SafeMigrationObservedState.Missing
                    : SafeMigrationObservedState.Matching;

                Assert.Equal(expectedState, assessment.ObservedState);
                Assert.Equal(SafeMigrationAction.NoOp, assessment.Action);
                Assert.True(assessment.PostconditionSatisfied);
            });

        AssertUnchangedCatalog(beforeReplay, upgrade.AfterReplay);
        Assert.Equal(upgrade.History, upgrade.HistoryAfterReplay);
    }

    /// <summary>Asserts that two catalog snapshots describe the same physical schema and rows.</summary>
    /// <param name="before">The snapshot read before the operation.</param>
    /// <param name="after">The snapshot read after the operation.</param>
    private static void AssertUnchangedCatalog(
        CatalogSnapshot before,
        CatalogSnapshot after
    )
    {
        Assert.Equal(before.Nodes, after.Nodes);
        Assert.Equal(IndexSignatures(before.Indexes), IndexSignatures(after.Indexes));
        Assert.Equal(before.Checks, after.Checks);
        Assert.Equal(ForeignKeySignatures(before.ForeignKeys), ForeignKeySignatures(after.ForeignKeys));
        Assert.Equal(before.ColumnTypes, after.ColumnTypes);
    }

    /// <summary>Holds one read of the physical catalog and the persisted hierarchy rows.</summary>
    /// <param name="Indexes">The physical indexes.</param>
    /// <param name="Checks">The physical CHECK constraints.</param>
    /// <param name="ForeignKeys">The physical foreign keys.</param>
    /// <param name="ColumnTypes">The physical column types by column name.</param>
    /// <param name="Nodes">The persisted hierarchy rows in primary-key order.</param>
    protected sealed record CatalogSnapshot(
        MigrationIndex[] Indexes,
        MigrationCheck[] Checks,
        MigrationForeignKey[] ForeignKeys,
        IReadOnlyDictionary<string, string> ColumnTypes,
        MigrationNodeValue[] Nodes
    );

    /// <summary>Holds the observations of one server-upgrade preflight.</summary>
    /// <param name="Schema">The schema or database qualifier the generated index intents must carry.</param>
    /// <param name="OperationCount">The number of generated Up operations of the upgrade.</param>
    /// <param name="IndexOperations">The generated index intents of the upgrade.</param>
    /// <param name="Report">The preflight report.</param>
    /// <param name="Before">The catalog and rows before the preflight.</param>
    /// <param name="After">The catalog and rows after the preflight.</param>
    /// <param name="BaselineMigrationId">The identifier of the applied baseline migration.</param>
    /// <param name="HistoryBefore">The applied migrations before the preflight.</param>
    /// <param name="HistoryAfter">The applied migrations after the preflight.</param>
    protected sealed record ServerUpgradePreflight(
        string? Schema,
        int OperationCount,
        SafeMigrationOperation[] IndexOperations,
        SafeMigrationRunReport Report,
        CatalogSnapshot Before,
        CatalogSnapshot After,
        string BaselineMigrationId,
        string[] HistoryBefore,
        IEnumerable<string> HistoryAfter
    );

    /// <summary>Holds the observations of one applied coordinate upgrade and its operation replay.</summary>
    /// <param name="NodesBefore">The baseline rows before the upgrade.</param>
    /// <param name="NodesAfter">The rows directly after the upgrade.</param>
    /// <param name="LargeCoordinate">The coordinate beyond Int32 stored after the upgrade.</param>
    /// <param name="MigrationIds">The migrations of the applied upgrade chain.</param>
    /// <param name="History">The applied migrations before the replay.</param>
    /// <param name="BeforeReplay">The catalog and rows before the replay.</param>
    /// <param name="ReplayOperations">The replayed safe operations of the upgrade.</param>
    /// <param name="ReplayReport">The analysis of the replayed operations.</param>
    /// <param name="AfterReplay">The catalog and rows after the replay.</param>
    /// <param name="HistoryAfterReplay">The applied migrations after the replay.</param>
    protected sealed record ServerCoordinateUpgrade(
        MigrationNodeValue[] NodesBefore,
        MigrationNodeValue[] NodesAfter,
        long LargeCoordinate,
        IReadOnlyList<string> MigrationIds,
        string[] History,
        CatalogSnapshot BeforeReplay,
        SafeMigrationOperation[] ReplayOperations,
        SafeMigrationRunReport ReplayReport,
        CatalogSnapshot AfterReplay,
        IEnumerable<string> HistoryAfterReplay
    );
}
