using System.Text.RegularExpressions;
using Doka.EntityFrameworkCore.SafeMigrations;
using Microsoft.EntityFrameworkCore.Migrations.Operations;

namespace Doka.EntityFrameworkCore.NestedSet.Tests;

/// <summary>Provides the databases, generated operations and catalog checks of the SafeMigrations suites.</summary>
public abstract class SafeMigrationTestBase : ProviderTest
{
    private readonly MigrationFixture _fixture;

    /// <summary>Creates the suite with lazily shared server containers and isolated databases.</summary>
    /// <param name="fixture">The ordinary migration suite's provider-neutral container fixture.</param>
    protected SafeMigrationTestBase(
        IProviderFixture<MigrationFixture> fixture
    ) : base(fixture)
    {
        _fixture = fixture.Value;
    }

    /// <summary>Creates an isolated database with explicitly enabled runtime and design-time adapters.</summary>
    /// <param name="cancellationToken">Cancels this operation without interrupting resource cleanup.</param>
    /// <param name="engine">The selected database engine.</param>
    /// <param name="qualifySchema">Whether mappings use an explicit provider schema.</param>
    protected Task<MigrationDatabase> CreateDatabaseAsync(
        string engine,
        bool qualifySchema,
        CancellationToken cancellationToken
    ) => _fixture.CreateDatabaseAsync(
        engine,
        cancellationToken: cancellationToken,
        configureOptions: options => SafeMigrationTestServices.ConfigureOptions(options, engine),
        configureDesignServices: SafeMigrationTestServices.ConfigureDesignServices,
        qualifySchema: qualifySchema);

    /// <summary>Selects the index intents emitted by the compiled scaffolded migration.</summary>
    protected static SafeMigrationOperation[] GetIndexOperations(
        MigrationChain chain,
        DbContext context,
        int migrationIndex = 0
    ) => GetUpOperations(chain, context, migrationIndex)
        .OfType<SafeMigrationOperation>()
        .Where(operation => operation.Intent is EnsureIndexIntent)
        .ToArray();

    /// <summary>Returns the complete ordered Up operation stream for one generated migration.</summary>
    protected static MigrationOperation[] GetUpOperations(
        MigrationChain chain,
        DbContext context,
        int migrationIndex = 0
    ) => chain
        .GetMigration(context, migrationIndex)
        .UpOperations
        .ToArray();

    /// <summary>Asserts the exact current-model indexes using the actual physical catalog.</summary>
    protected static void AssertCurrentIndexes(
        string engine,
        MigrationIndex[] indexes
    )
    {
        Assert.Equal(
            engine == "PostgreSql"
                ? 8
                : 7,
            indexes.Length);

        Assert.Single(indexes, index => index.IsUnique && index.Columns.SequenceEqual(["tree_scope", "entry_id"]));
        Assert.All(
            indexes,
            index => Assert.Equal(
                engine != "PostgreSql" || index.IsUnique || index.Name == "application_payload_lookup",
                index.IsOrdinary));

        string[] expected =
        [
            "entry_payload",
            "tree_scope,entry_id",
            "tree_scope,parent_entry",
            "tree_scope,tree_id,left_bound",
            "tree_scope,tree_id,parent_entry,entry_payload,entry_category,entry_id",
            "tree_scope,tree_id,parent_entry,sibling_position",
            "tree_scope,tree_id,right_bound",
        ];

        Assert.Equal(
            engine == "PostgreSql"
                ? expected
                    .Append("tree_scope,entry_id,parent_entry")
                    .Order(StringComparer.Ordinal)
                : expected,
            indexes
                .Select(index => string.Join(",", index.Columns))
                .Order(StringComparer.Ordinal));

        var order = Assert.Single(
            indexes,
            index => index.Columns.SequenceEqual(
            [
                "tree_scope",
                "tree_id",
                "parent_entry",
                "entry_payload",
                "entry_category",
                "entry_id",
            ]));

        Assert.Equal<bool>(
            [
                false,
                false,
                false,
                false,
                true,
                false,
            ],
            order.Descending);
    }

    /// <summary>Asserts the exact historical index catalog restored by a generated Down migration.</summary>
    protected static void AssertBaselineIndexes(
        MigrationIndex[] indexes
    )
    {
        Assert.Equal(5, indexes.Length);
        Assert.Single(indexes, index => index.IsUnique && index.Columns.SequenceEqual(["tree_scope", "entry_id"]));
        Assert.All(indexes, index => Assert.True(index.IsOrdinary));
        Assert.Equal(
            [
                "entry_payload",
                "tree_scope,entry_id",
                "tree_scope,left_bound",
                "tree_scope,parent_entry,sibling_position",
                "tree_scope,right_bound",
            ],
            indexes
                .Select(index => string.Join(",", index.Columns))
                .Order(StringComparer.Ordinal));
    }

    /// <summary>Asserts every index intent required by a fresh current-model migration.</summary>
    protected static void AssertFreshIndexOperations(
        string engine,
        SafeMigrationOperation[] operations
    ) => AssertIndexOperations(
        engine,
        operations,
        [
            "entry_payload",
            "tree_scope,parent_entry",
            "tree_scope,tree_id,left_bound",
            "tree_scope,tree_id,parent_entry,entry_payload,entry_category,entry_id",
            "tree_scope,tree_id,parent_entry,sibling_position",
            "tree_scope,tree_id,right_bound",
        ]);

    /// <summary>Asserts every index intent introduced by the current tree-identity upgrade.</summary>
    protected static void AssertUpgradeIndexOperations(
        string engine,
        SafeMigrationOperation[] operations
    ) => AssertIndexOperations(
        engine,
        operations,
        [
            "tree_scope,parent_entry",
            "tree_scope,tree_id,left_bound",
            "tree_scope,tree_id,parent_entry,entry_payload,entry_category,entry_id",
            "tree_scope,tree_id,parent_entry,sibling_position",
            "tree_scope,tree_id,right_bound",
        ]);

    /// <summary>Compares SafeMigrations intents by their complete ordered physical key columns.</summary>
    private static void AssertIndexOperations(
        string engine,
        SafeMigrationOperation[] operations,
        string[] expectedColumns
    )
    {
        var actualColumns = operations
            .Select(operation => string.Join(
                ",",
                ((EnsureIndexIntent)operation.Intent).Definition.Keys.Select(key => key.Column)))
            .Order(StringComparer.Ordinal)
            .ToArray();

        Assert.Equal(
            (engine == "PostgreSql"
                ? expectedColumns.Append("tree_scope,entry_id,parent_entry")
                : expectedColumns).Order(StringComparer.Ordinal),
            actualColumns);

        Assert.All(
            operations,
            operation =>
            {
                var definition = ((EnsureIndexIntent)operation.Intent).Definition;
                var columns = definition
                    .Keys
                    .Select(key => key.Column)
                    .ToArray();

                var expectedFilter = engine == "PostgreSql"
                    ? columns.SequenceEqual(["tree_scope", "parent_entry"])
                        ? "parent_entry IS NOT NULL"
                        : columns.SequenceEqual(["tree_scope", "entry_id", "parent_entry"])
                            ? "parent_entry IS NULL"
                            : columns.Contains("tree_id", StringComparer.Ordinal)
                                ? "tree_id IS NOT NULL"
                                : null
                    : null;

                Assert.Equal(expectedFilter, definition.Filter);
            });
    }

    /// <summary>Asserts checks, the scoped self-reference, and Int64 coordinate storage in the real catalog.</summary>
    protected static void AssertCurrentPhysicalContract(
        string engine,
        MigrationIndex[] indexes,
        MigrationCheck[] checks,
        MigrationForeignKey[] foreignKeys,
        IReadOnlyDictionary<string, string> columnTypes
    )
    {
        AssertCurrentIndexes(engine, indexes);
        Assert.Equal(4, checks.Length);
        Assert.Contains(
            checks,
            check => check.Name.Contains("LeftMin", StringComparison.Ordinal)
                && NormalizeSql(check.Expression)
                    .Contains("left_bound>=1", StringComparison.Ordinal));

        Assert.Contains(
            checks,
            check => check.Name.Contains("RightAfterLeft", StringComparison.Ordinal)
                && NormalizeSql(check.Expression)
                    .Contains("right_bound>left_bound", StringComparison.Ordinal));

        Assert.Contains(
            checks,
            check => check.Name.Contains("DepthMin", StringComparison.Ordinal)
                && NormalizeSql(check.Expression)
                    .Contains("entry_depth>=0", StringComparison.Ordinal));

        Assert.Contains(
            checks,
            check => check.Name.Contains("PositionMin", StringComparison.Ordinal)
                && NormalizeSql(check.Expression)
                    .Contains("sibling_position>=0", StringComparison.Ordinal));

        var parent = Assert.Single(foreignKeys);
        Assert.Equal(["tree_scope", "parent_entry"], parent.DependentColumns);
        Assert.Equal(["tree_scope", "entry_id"], parent.PrincipalColumns);
        Assert.True(
            parent
                .DeleteAction
                .Replace('_', ' ')
                .ToUpperInvariant() is "NO ACTION" or "RESTRICT");

        var expectedInteger = engine == "Sqlite"
            ? "integer"
            : "bigint";

        Assert.Equal(expectedInteger, columnTypes["left_bound"], ignoreCase: true);
        Assert.Equal(expectedInteger, columnTypes["right_bound"], ignoreCase: true);
        Assert.Equal(expectedInteger, columnTypes["sibling_position"], ignoreCase: true);
    }

    /// <summary>Normalizes provider quoting and whitespace for semantic check-expression assertions.</summary>
    protected static string NormalizeSql(
        string expression
    ) => Regex.Replace(expression.ToLowerInvariant(), "[\\s\\\"`\\[\\]()]", "", RegexOptions.CultureInvariant);

    /// <summary>Captures names, ordered keys, directions and uniqueness to verify exact catalog preservation.</summary>
    protected static string[] IndexSignatures(
        MigrationIndex[] indexes
    ) => indexes
        .Select(index
            => index.Name
            + ":"
            + index.IsUnique
            + ":"
            + index.IsOrdinary
            + ":"
            + string.Join(",", index.Columns)
            + ":"
            + string.Join(",", index.Descending))
        .Order(StringComparer.Ordinal)
        .ToArray();

    /// <summary>
    /// Asserts the server adapter approves all four generated integer checks after inspecting valid rows.
    /// </summary>
    protected static void AssertApplicableIntegerChecks(
        SafeMigrationRunReport report
    )
    {
        var checks = report
            .Assessments
            .Where(assessment => assessment.OperationKind == SafeMigrationOperationKind.EnsureCheckConstraint)
            .ToArray();

        Assert.Equal(4, checks.Length);
        Assert.All(
            checks,
            assessment =>
            {
                Assert.Equal(SafeMigrationObservedState.Missing, assessment.ObservedState);
                Assert.Equal(SafeMigrationAction.Apply, assessment.Action);
                Assert.False(assessment.PostconditionSatisfied);
            });
    }

    /// <summary>Creates a physical row that violates exactly one of the four generated integer predicates.</summary>
    protected static MigrationNode CreateInvalidCoordinateNode(
        string checkName
    ) => new()
    {
        // WHY: One independent failure per fixture prevents a different CHECK from masking the selected predicate.
        NodeId = 43,
        Scope = 7,
        TreeId = 11,
        Left = checkName == "LeftMin"
            ? 0
            : 1,
        Right = checkName == "RightAfterLeft"
            ? 1
            : 2,
        Depth = checkName == "DepthMin"
            ? -1
            : 0,
        Position = checkName == "PositionMin"
            ? -1
            : 0,
        Payload = "invalid coordinate fixture",
    };

    /// <summary>Captures foreign-key names, ordered column pairs, and delete actions for rollback comparison.</summary>
    protected static string[] ForeignKeySignatures(
        MigrationForeignKey[] foreignKeys
    ) => foreignKeys

        // WHY: Catalog rereads allocate new column lists; their record equality would compare list identities.
        .Select(key => key.Name
            + ":"
            + string.Join(",", key.DependentColumns)
            + ":"
            + string.Join(",", key.PrincipalColumns)
            + ":"
            + key.DeleteAction)
        .Order(StringComparer.Ordinal)
        .ToArray();

    /// <summary>Checks one drift assessment inside a complete pending-migration preflight.</summary>
    protected static void AssertRejectedIndexDrift(
        SafeMigrationRunReport report,
        string indexName
    )
    {
        Assert.Equal(SafeMigrationReportStatus.Blocked, report.Status);
        var assessment = Assert.Single(
            report.Assessments,
            candidate => candidate.OperationKind == SafeMigrationOperationKind.EnsureIndex
                && candidate.ObjectName == indexName);

        Assert.Equal(SafeMigrationObservedState.Different, assessment.ObservedState);
        Assert.Equal(SafeMigrationAction.RejectDifferent, assessment.Action);
        Assert.False(assessment.PostconditionSatisfied);
        Assert.Equal("different_reject", assessment.DecisionCode);
    }

    /// <summary>Checks the shared fail-closed decision and each adapter's runtime rejection contract.</summary>
    protected static void AssertRejectedIndexDrift(
        SafeMigrationRunReport report,
        Exception? exception,
        string engine
    )
    {
        Assert.Equal(SafeMigrationReportStatus.Blocked, report.Status);
        var assessment = Assert.Single(report.Assessments);
        Assert.Equal(SafeMigrationObservedState.Different, assessment.ObservedState);
        Assert.Equal(SafeMigrationAction.RejectDifferent, assessment.Action);
        Assert.False(assessment.PostconditionSatisfied);
        Assert.Equal("different_reject", assessment.DecisionCode);

        if (engine == "Sqlite")
        {
            Assert.Equal("classified_different", assessment.AnalysisCode);
            var runtimeException = Assert.IsType<InvalidOperationException>(exception);
            Assert.Contains("analysis=classified_different", runtimeException.Message, StringComparison.Ordinal);
            Assert.Contains("decision=different_reject", runtimeException.Message, StringComparison.Ordinal);
        }
        else if (engine is "MySql" or "MariaDb")
        {
            // WHY: SafeMigrations 10.5 correlates owned runtime guards while retaining the native rejection.
            var runtimeException = Assert.IsType<SafeMigrationExecutionException>(exception);
            Assert.Equal("doka_sm_different", runtimeException.GuardCode);

            var databaseException = Assert.IsType<DbException>(runtimeException.InnerException, exactMatch: false);
            Assert.Contains("doka_sm_different", databaseException.Message, StringComparison.OrdinalIgnoreCase);
        }
        else
        {
            var databaseException = Assert.IsAssignableFrom<DbException>(exception);
            Assert.Contains("doka_sm_different", databaseException.Message, StringComparison.OrdinalIgnoreCase);
        }
    }

    /// <summary>Approves supported integer and CHECK upgrades without mutating the historical database.</summary>
    /// <param name="qualifySchema">Whether the model preserves an explicit schema or database qualifier.</param>
    /// <returns>A task that completes after comparing data, catalog, and migration history.</returns>
    protected async Task VerifyServerUpgradePreflightAsync(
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
        var operations = GetUpOperations(upgrade, context, 1);
        var indexOperations = GetIndexOperations(upgrade, context, 1);
        var indexesBefore = IndexSignatures(
            await database.ReadIndexesAsync(cancellationToken: TestContext.Current.CancellationToken));

        var checksBefore = await database.ReadChecksAsync(cancellationToken: TestContext.Current.CancellationToken);
        var columnsBefore = await database.ReadColumnTypesAsync(
            cancellationToken: TestContext.Current.CancellationToken);

        var foreignKeysBefore = ForeignKeySignatures(
            await database.ReadForeignKeysAsync(cancellationToken: TestContext.Current.CancellationToken));

        var nodesBefore = await database.ReadNodesAsync(
            cancellationToken: TestContext.Current.CancellationToken,
            stage: MigrationStage.Baseline);

        var historyBefore = (await context.Database.GetAppliedMigrationsAsync(CancellationToken.None)).ToArray();

        // Act
        var report = await context
            .GetService<ISafeMigrationRunner>()
            .AnalyzePendingMigrationsAsync(
                context,
                new SafeMigrationRunOptions("nested-set-server-upgrade"),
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
        Assert.All(
            indexOperations,
            operation => Assert.Equal(database.Schema, ((EnsureIndexIntent)operation.Intent).Definition.Schema));

        Assert.Equal(operations.Length, report.Assessments.Count);
        Assert.True(
            report.Status == SafeMigrationReportStatus.Ready,
            string.Join(
                Environment.NewLine,
                report.Assessments.Select(assessment
                    => $"{assessment.OperationKind}: {assessment.Action}, {assessment.AnalysisCode}")));

        AssertApplicableIntegerChecks(report);
        var alterations = report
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

        Assert.Equal(indexesBefore, indexesAfter);
        Assert.Equal(checksBefore, checksAfter);
        Assert.Equal(columnsBefore, columnsAfter);
        Assert.Equal(foreignKeysBefore, foreignKeysAfter);
        Assert.Equal(nodesBefore, nodesAfter);
        Assert.Equal([baseline.MigrationIds[0]], historyBefore);
        Assert.Equal(historyBefore, historyAfter);
    }

    /// <summary>
    /// Applies the populated integer upgrade and replays its safe operations against the resulting catalog.
    /// </summary>
    /// <param name="qualifySchema">Whether the hierarchy uses an explicit schema or database qualifier.</param>
    /// <returns>
    /// A task that completes after checking schema, data, capacity, history, and actual guard replay.
    /// </returns>
    protected async Task VerifyServerCoordinateUpgradeAsync(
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

        var before = await database.ReadNodesAsync(
            cancellationToken: TestContext.Current.CancellationToken,
            stage: MigrationStage.Baseline);

        var upgrade = database.Scaffold(MigrationStage.Current, "SafeScopeKey", baseline);
        await using var context = database.CreateContext(MigrationStage.Current, upgrade.Assembly);

        // WHY: Replay the generated safe intents, including guarded index drops, so migration history
        // cannot hide a broken runtime postcondition or no-op guard.
        var replayOperations = GetUpOperations(upgrade, context, 1)
            .OfType<SafeMigrationOperation>()
            .ToArray();

        var beyondInt32 = (long)int.MaxValue + 1;

        // Act
        await database.MigrateAsync(upgrade, cancellationToken: TestContext.Current.CancellationToken, target: null);
        var after = await database.ReadNodesAsync(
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

        var nodesBeforeReplay = await database.ReadNodesAsync(
            cancellationToken: TestContext.Current.CancellationToken,
            stage: MigrationStage.Current);

        var indexes = await database.ReadIndexesAsync(cancellationToken: TestContext.Current.CancellationToken);
        var checks = await database.ReadChecksAsync(cancellationToken: TestContext.Current.CancellationToken);
        var foreignKeys = await database.ReadForeignKeysAsync(cancellationToken: TestContext.Current.CancellationToken);
        var columnTypes = await database.ReadColumnTypesAsync(cancellationToken: TestContext.Current.CancellationToken);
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

        var nodesAfterReplay = await database.ReadNodesAsync(
            cancellationToken: TestContext.Current.CancellationToken,
            stage: MigrationStage.Current);

        var indexesAfterReplay = await database.ReadIndexesAsync(
            cancellationToken: TestContext.Current.CancellationToken);

        var checksAfterReplay = await database.ReadChecksAsync(
            cancellationToken: TestContext.Current.CancellationToken);

        var foreignKeysAfterReplay = await database.ReadForeignKeysAsync(
            cancellationToken: TestContext.Current.CancellationToken);

        var columnsAfterReplay = await database.ReadColumnTypesAsync(
            cancellationToken: TestContext.Current.CancellationToken);

        var historyAfterReplay = await context.Database.GetAppliedMigrationsAsync(CancellationToken.None);

        // Assert
        Assert.Equal(2, before.Length);
        Assert.Equal(before, after);
        AssertCurrentPhysicalContract(engine, indexes, checks, foreignKeys, columnTypes);
        Assert.Equal(upgrade.MigrationIds, history);
        var largeNode = Assert.Single(nodesBeforeReplay, node => node.NodeId == 43);

        Assert.Equal(
            (beyondInt32, beyondInt32 + 1, beyondInt32),
            (largeNode.Left, largeNode.Right, largeNode.Position));

        Assert.NotEmpty(replayOperations);
        Assert.Equal(SafeMigrationReportStatus.Ready, replayReport.Status);
        Assert.Equal(replayOperations.Length, replayReport.Assessments.Count);
        Assert.Equal(
            3,
            replayReport.Assessments.Count(assessment
                => assessment.OperationKind == SafeMigrationOperationKind.DropIndex));

        Assert.All(
            replayReport.Assessments,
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

        Assert.Equal(nodesBeforeReplay, nodesAfterReplay);
        Assert.Equal(IndexSignatures(indexes), IndexSignatures(indexesAfterReplay));
        Assert.Equal(checks, checksAfterReplay);
        Assert.Equal(ForeignKeySignatures(foreignKeys), ForeignKeySignatures(foreignKeysAfterReplay));
        Assert.Equal(columnTypes, columnsAfterReplay);
        Assert.Equal(history, historyAfterReplay);
    }
}
