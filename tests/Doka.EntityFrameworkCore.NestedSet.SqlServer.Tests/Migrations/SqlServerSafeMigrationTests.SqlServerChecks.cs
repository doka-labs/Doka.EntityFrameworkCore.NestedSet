using System.Collections.Generic;
using System.Data.Common;
using Doka.EntityFrameworkCore.SafeMigrations;
using Microsoft.EntityFrameworkCore.Storage;

namespace Doka.EntityFrameworkCore.NestedSet.Tests.SqlServer;

public sealed partial class SqlServerSafeMigrationTests
{
    /// <summary>
    /// Verifies generated SQL Server checks are accepted on an empty table with current coordinate types.
    /// </summary>
    /// <param name="qualifySchema">Whether the hierarchy uses an explicit SQL Server schema.</param>
    /// <returns>A task that completes after inspecting the upgraded physical contract.</returns>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task AnalyzeAsync_SqlServerEmptyTable_AcceptsGeneratedChecks(
        bool qualifySchema
    )
    {
        // Arrange
        await using var database = await CreateDatabaseAsync(
            "SqlServer",
            qualifySchema,
            cancellationToken: TestContext.Current.CancellationToken);

        var chain = database.Scaffold(MigrationStage.Current, "SafeInitial");
        await database.MigrateAsync(chain, cancellationToken: TestContext.Current.CancellationToken, target: null);
        await using var context = database.CreateContext(MigrationStage.Current, chain.Assembly);
        var operations = ScaffoldSqlServerCheckOperations(database);
        await DropSqlServerChecksAsync(context, operations, cancellationToken: TestContext.Current.CancellationToken);

        // Act
        var report = await context
            .GetService<ISafeMigrationRunner>()
            .AnalyzeAsync(
                context,
                operations,
                new SafeMigrationRunOptions("nested-set-empty-check-upgrade"),
                CancellationToken.None);

        await SafeMigrationTestServices.ExecuteOperationsAsync(
            context,
            operations,
            cancellationToken: TestContext.Current.CancellationToken);

        var indexes = await database.ReadIndexesAsync(cancellationToken: TestContext.Current.CancellationToken);
        var checks = await database.ReadChecksAsync(cancellationToken: TestContext.Current.CancellationToken);
        var foreignKeys = await database.ReadForeignKeysAsync(cancellationToken: TestContext.Current.CancellationToken);
        var columnTypes = await database.ReadColumnTypesAsync(cancellationToken: TestContext.Current.CancellationToken);
        var nodes = await database.ReadNodesAsync(
            cancellationToken: TestContext.Current.CancellationToken,
            stage: MigrationStage.Current);

        var history = await context.Database.GetAppliedMigrationsAsync(CancellationToken.None);

        // Assert
        Assert.Equal(SafeMigrationReportStatus.Ready, report.Status);
        Assert.Equal(4, operations.Length);
        Assert.Equal(operations.Length, report.Assessments.Count);
        Assert.All(
            report.Assessments,
            assessment =>
            {
                Assert.Equal(SafeMigrationOperationKind.EnsureCheckConstraint, assessment.OperationKind);
                Assert.Equal(SafeMigrationObservedState.Missing, assessment.ObservedState);
                Assert.Equal(SafeMigrationAction.Apply, assessment.Action);
            });

        AssertCurrentPhysicalContract("SqlServer", indexes, checks, foreignKeys, columnTypes);
        Assert.Empty(nodes);
        Assert.Equal(chain.MigrationIds, history);
    }

    /// <summary>Verifies each generated SQL Server check rejects only the row that violates its predicate.</summary>
    /// <param name="qualifySchema">Whether the hierarchy uses an explicit SQL Server schema.</param>
    /// <param name="checkName">The suffix identifying the single violated generated check.</param>
    /// <returns>A task that completes after proving analysis and execution preserve the invalid fixture.</returns>
    [Theory]
    [InlineData(false, "LeftMin")]
    [InlineData(false, "RightAfterLeft")]
    [InlineData(false, "DepthMin")]
    [InlineData(false, "PositionMin")]
    [InlineData(true, "LeftMin")]
    [InlineData(true, "RightAfterLeft")]
    [InlineData(true, "DepthMin")]
    [InlineData(true, "PositionMin")]
    public async Task AnalyzeAsync_SqlServerInvalidRows_RejectGeneratedChecksWithoutMutation(
        bool qualifySchema,
        string checkName
    )
    {
        // Arrange
        await using var database = await CreateDatabaseAsync(
            "SqlServer",
            qualifySchema,
            cancellationToken: TestContext.Current.CancellationToken);

        var chain = database.Scaffold(MigrationStage.Current, "SafeInitial");
        await database.MigrateAsync(chain, cancellationToken: TestContext.Current.CancellationToken, target: null);
        await using var context = database.CreateContext(MigrationStage.Current, chain.Assembly);
        var operations = ScaffoldSqlServerCheckOperations(database);
        await DropSqlServerChecksAsync(context, operations, cancellationToken: TestContext.Current.CancellationToken);
        await database.InsertNodeDirectlyAsync(
            CreateInvalidCoordinateNode(checkName),
            cancellationToken: TestContext.Current.CancellationToken);

        var operation = operations.Single(candidate => candidate.Intent is EnsureCheckConstraintIntent check
            && check.Definition.Name.Contains(checkName, StringComparison.Ordinal));

        var indexesBefore = IndexSignatures(
            await database.ReadIndexesAsync(cancellationToken: TestContext.Current.CancellationToken));

        var checksBefore = await database.ReadChecksAsync(cancellationToken: TestContext.Current.CancellationToken);
        var nodesBefore = await database.ReadNodesAsync(
            cancellationToken: TestContext.Current.CancellationToken,
            stage: MigrationStage.Current);

        var columnsBefore = await database.ReadColumnTypesAsync(
            cancellationToken: TestContext.Current.CancellationToken);

        var historyBefore = (await context.Database.GetAppliedMigrationsAsync(CancellationToken.None)).ToArray();

        // Act
        var report = await context
            .GetService<ISafeMigrationRunner>()
            .AnalyzeAsync(
                context,
                operations,
                new SafeMigrationRunOptions("nested-set-invalid-integer-check"),
                CancellationToken.None);

        var exception = await Record.ExceptionAsync(() => SafeMigrationTestServices.ExecuteOperationsAsync(
            context,
            [operation],
            cancellationToken: TestContext.Current.CancellationToken));

        // Assert
        Assert.Equal(SafeMigrationReportStatus.Blocked, report.Status);
        Assert.Equal(4, report.Assessments.Count);
        var blocker = Assert.Single(
            report.Assessments,
            assessment => assessment.Action == SafeMigrationAction.RejectDataBlocked);

        Assert.Equal(((EnsureCheckConstraintIntent)operation.Intent).Definition.Name, blocker.ObjectName);
        Assert.Equal(SafeMigrationObservedState.DataBlocked, blocker.ObservedState);
        Assert.Equal("classified_data_blocked", blocker.AnalysisCode);
        Assert.Equal("data_blocked", blocker.DecisionCode);
        Assert.False(blocker.PostconditionSatisfied);
        Assert.Equal(3, report.Assessments.Count(assessment => assessment.Action == SafeMigrationAction.Apply));
        var databaseException = Assert.IsAssignableFrom<DbException>(exception);
        Assert.Contains("doka_sm_data_blocked", databaseException.Message, StringComparison.OrdinalIgnoreCase);
        Assert.Equal(
            indexesBefore,
            IndexSignatures(await database.ReadIndexesAsync(cancellationToken: TestContext.Current.CancellationToken)));

        Assert.Equal(
            checksBefore,
            await database.ReadChecksAsync(cancellationToken: TestContext.Current.CancellationToken));

        Assert.Equal(
            nodesBefore,
            await database.ReadNodesAsync(
                cancellationToken: TestContext.Current.CancellationToken,
                stage: MigrationStage.Current));

        Assert.Equal(
            columnsBefore,
            await database.ReadColumnTypesAsync(cancellationToken: TestContext.Current.CancellationToken));

        Assert.Equal(chain.MigrationIds, historyBefore);
        Assert.Equal(historyBefore, await context.Database.GetAppliedMigrationsAsync(CancellationToken.None));
    }

    /// <summary>
    /// Scaffolds real check operations for independent predicate, stamp, and enforcement qualification.
    /// </summary>
    private static SafeMigrationOperation[] ScaffoldSqlServerCheckOperations(
        MigrationDatabase database
    )
    {
        var baseline = database.Scaffold(MigrationStage.Baseline, "BeforeChecks");
        var upgrade = database.Scaffold(MigrationStage.Current, "AddChecks", baseline);
        using var context = database.CreateContext(MigrationStage.Current, upgrade.Assembly);

        return GetUpOperations(upgrade, context, 1)
            .OfType<SafeMigrationOperation>()
            .Where(operation => operation.Intent is EnsureCheckConstraintIntent)
            .ToArray();
    }

    /// <summary>
    /// Creates a controlled missing-check catalog while retaining current columns, indexes, and keys.
    /// </summary>
    /// <param name="cancellationToken">Cancels this operation without interrupting resource cleanup.</param>
    /// <param name="context">The context used for provider operations.</param>
    /// <param name="operations">The scaffolded operations to execute.</param>
    private static async Task DropSqlServerChecksAsync(
        DbContext context,
        IReadOnlyList<SafeMigrationOperation> operations,
        CancellationToken cancellationToken
    )
    {
        var sql = context.GetService<ISqlGenerationHelper>();

        foreach (var operation in operations)
        {
            var definition = ((EnsureCheckConstraintIntent)operation.Intent).Definition;
            var table = sql.DelimitIdentifier(definition.Table, definition.Schema);
            var constraint = sql.DelimitIdentifier(definition.Name);
            var drop = "ALTER TABLE " + table + " DROP CONSTRAINT " + constraint;

            // WHY: Raw DDL removes only these provider-delimited test constraints; it is not a deployment path.
            await context.Database.ExecuteSqlRawAsync(drop, cancellationToken);
        }
    }
}
