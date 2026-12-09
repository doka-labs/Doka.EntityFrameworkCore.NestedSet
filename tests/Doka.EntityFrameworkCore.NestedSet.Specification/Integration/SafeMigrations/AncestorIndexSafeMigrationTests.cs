using Doka.EntityFrameworkCore.SafeMigrations;

namespace Doka.EntityFrameworkCore.NestedSet.Tests;

/// <summary>Qualifies the optional ancestor index when applications also enable SafeMigrations.</summary>
public abstract partial class AncestorIndexSafeMigrationTests : AncestorIndexSafeMigrationTestBase
{
    /// <summary>Creates independent optional-adapter scenarios on reusable engines.</summary>
    /// <param name="fixture">The ordinary migration fixture.</param>
    /// <param name="output">The retained diagnostic output for known adapter boundaries.</param>
    protected AncestorIndexSafeMigrationTests(
        IProviderFixture<MigrationFixture> fixture,
        ITestOutputHelper output
    ) : base(fixture, output) { }

    /// <summary>Accepts and safely replays the exact generated ancestor-index definition.</summary>
    [Fact]
    public async Task ExecuteOperationsAsync_GeneratedAncestorIndex_ReplaysWithoutChangingData()
    {
        // Arrange
        var engine = Engine;
        await using var database = await CreateDatabaseAsync(
            engine,
            cancellationToken: TestContext.Current.CancellationToken);

        var chain = database.Scaffold(true, "AncestorSafeInitial");

        // WHY: Index replay also has to work on an ordinary EF-created schema; it must not depend on
        // the optional adapter having created the table or adjusted SQLite's generated-column facets.
        var ordinary = database.Scaffold(true, "AncestorOrdinaryInitial", enableIntegration: false);
        await database.MigrateAsync(
            ordinary,
            enableIntegration: false,
            cancellationToken: TestContext.Current.CancellationToken,
            enabled: true,
            target: null,
            adoptIndex: false,
            splitStructure: false);

        await database.PhysicalDatabase.SeedAsync(
            cancellationToken: TestContext.Current.CancellationToken,
            stage: MigrationStage.Current);

        await using var context = database.CreateContext(assembly: chain.Assembly);
        var operation = AncestorOperation(chain, context);
        var before = await database.PhysicalDatabase.ReadNodesAsync(
            cancellationToken: TestContext.Current.CancellationToken,
            stage: MigrationStage.Current);

        var indexesBefore = IndexSignatures(
            await database.PhysicalDatabase.ReadIndexesAsync(cancellationToken: TestContext.Current.CancellationToken));

        var historyBefore = (await context.Database.GetAppliedMigrationsAsync(CancellationToken.None)).ToArray();

        // Act
        await SafeMigrationTestServices.ExecuteOperationsAsync(
            context,
            [operation],
            cancellationToken: TestContext.Current.CancellationToken);

        var report = await context
            .GetService<ISafeMigrationRunner>()
            .AnalyzeAsync(
                context,
                [operation],
                new SafeMigrationRunOptions("nested-set-ancestor-index-replay"),
                CancellationToken.None);

        var after = await database.PhysicalDatabase.ReadNodesAsync(
            cancellationToken: TestContext.Current.CancellationToken,
            stage: MigrationStage.Current);

        var indexesAfter = IndexSignatures(
            await database.PhysicalDatabase.ReadIndexesAsync(cancellationToken: TestContext.Current.CancellationToken));

        var historyAfter = (await context.Database.GetAppliedMigrationsAsync(CancellationToken.None)).ToArray();

        // Assert
        Assert.Equal(before, after);
        Assert.Equal(indexesBefore, indexesAfter);
        Assert.Equal(ordinary.MigrationIds, historyBefore);
        Assert.Equal(historyBefore, historyAfter);
        Assert.Equal(SafeMigrationReportStatus.Ready, report.Status);
        var assessment = Assert.Single(report.Assessments);
        Assert.Equal(SafeMigrationObservedState.Matching, assessment.ObservedState);
        Assert.Equal(SafeMigrationAction.NoOp, assessment.Action);
        Assert.Equal(
            engine == "PostgreSql"
                ? "tree_id IS NOT NULL"
                : null,
            ((EnsureIndexIntent)operation.Intent).Definition.Filter);
    }

    /// <summary>Rejects an externally replaced ancestor index while retaining all application data.</summary>
    [Fact]
    public async Task AnalyzeAsync_AncestorIndexDrift_FailsClosedAndPreservesData()
    {
        // Arrange
        var engine = Engine;
        await using var database = await CreateDatabaseAsync(
            engine,
            cancellationToken: TestContext.Current.CancellationToken);

        var chain = database.Scaffold(true, "AncestorSafeInitial");
        var ordinary = database.Scaffold(true, "AncestorOrdinaryInitial", enableIntegration: false);
        await database.MigrateAsync(
            ordinary,
            enableIntegration: false,
            cancellationToken: TestContext.Current.CancellationToken,
            enabled: true,
            target: null,
            adoptIndex: false,
            splitStructure: false);

        await database.PhysicalDatabase.SeedAsync(
            cancellationToken: TestContext.Current.CancellationToken,
            stage: MigrationStage.Current);

        await using var context = database.CreateContext(assembly: chain.Assembly);
        var operation = AncestorOperation(chain, context);
        var definition = ((EnsureIndexIntent)operation.Intent).Definition;
        await SafeMigrationTestServices.IntroduceIndexDriftAsync(
            context,
            definition,
            "entry_depth",
            cancellationToken: TestContext.Current.CancellationToken);

        var before = await database.PhysicalDatabase.ReadNodesAsync(
            cancellationToken: TestContext.Current.CancellationToken,
            stage: MigrationStage.Current);

        var indexesBefore = IndexSignatures(
            await database.PhysicalDatabase.ReadIndexesAsync(cancellationToken: TestContext.Current.CancellationToken));

        var historyBefore = (await context.Database.GetAppliedMigrationsAsync(CancellationToken.None)).ToArray();

        // Act
        var report = await context
            .GetService<ISafeMigrationRunner>()
            .AnalyzeAsync(
                context,
                [operation],
                new SafeMigrationRunOptions("nested-set-ancestor-index-drift"),
                CancellationToken.None);

        var exception = await Record.ExceptionAsync(() => SafeMigrationTestServices.ExecuteOperationsAsync(
            context,
            [operation],
            cancellationToken: TestContext.Current.CancellationToken));

        var after = await database.PhysicalDatabase.ReadNodesAsync(
            cancellationToken: TestContext.Current.CancellationToken,
            stage: MigrationStage.Current);

        var indexesAfter = IndexSignatures(
            await database.PhysicalDatabase.ReadIndexesAsync(cancellationToken: TestContext.Current.CancellationToken));

        var historyAfter = (await context.Database.GetAppliedMigrationsAsync(CancellationToken.None)).ToArray();

        // Assert
        Assert.NotNull(exception);
        Assert.Equal(SafeMigrationReportStatus.Blocked, report.Status);
        var assessment = Assert.Single(report.Assessments);
        Assert.Equal(SafeMigrationObservedState.Different, assessment.ObservedState);
        Assert.Equal(SafeMigrationAction.RejectDifferent, assessment.Action);
        Assert.Equal(before, after);
        Assert.Equal(indexesBefore, indexesAfter);
        Assert.Equal(ordinary.MigrationIds, historyBefore);
        Assert.Equal(historyBefore, historyAfter);
    }
}
