using Doka.EntityFrameworkCore.SafeMigrations;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace Doka.EntityFrameworkCore.NestedSet.Tests.Sqlite;

/// <summary>Runs the SafeMigrations cases that only SQLite supports or rejects.</summary>
public sealed class SqliteSafeMigrationTests : SafeMigrationTestBase,
    IClassFixture<ProviderFixture<MigrationFixture, SqliteEngine>>
{
    /// <summary>Uses the SQLite-owned migration fixture.</summary>
    /// <param name="fixture">The fixture bound to this suite.</param>
    public SqliteSafeMigrationTests(
        ProviderFixture<MigrationFixture, SqliteEngine> fixture
    ) : base(fixture) { }

    /// <summary>Verifies SQLite safe script generation rejects an upgrade without changing stored state.</summary>
    /// <param name="options">The ordinary or idempotent script-generation mode.</param>
    /// <param name="expectedMessage">The rejection emitted by the first applicable SQLite script guard.</param>
    /// <returns>A task that completes after inspecting the unmodified catalog, rows, and migration history.</returns>
    [Theory]
    [InlineData(MigrationsSqlGenerationOptions.Script, "cannot express")]
    [InlineData(
        MigrationsSqlGenerationOptions.Script | MigrationsSqlGenerationOptions.Idempotent,
        "Generating idempotent scripts for migrations is not")]
    public async Task GenerateScript_SqliteSafeScriptGeneration_IsRejectedBeforeMutation(
        MigrationsSqlGenerationOptions options,
        string expectedMessage
    )
    {
        // Arrange
        await using var database = await CreateDatabaseAsync(
            "Sqlite",
            false,
            cancellationToken: TestContext.Current.CancellationToken);

        var baseline = database.Scaffold(MigrationStage.Baseline, "SafeBaseline");
        await database.MigrateAsync(baseline, cancellationToken: TestContext.Current.CancellationToken, target: null);
        await database.SeedAsync(
            cancellationToken: TestContext.Current.CancellationToken,
            stage: MigrationStage.Current);

        var upgrade = database.Scaffold(MigrationStage.Current, "SafeScopeKey", baseline);
        await using var context = database.CreateContext(MigrationStage.Current, upgrade.Assembly);
        var migrator = context.GetService<IMigrator>();
        var indexesBefore = IndexSignatures(
            await database.ReadIndexesAsync(cancellationToken: TestContext.Current.CancellationToken));

        var nodesBefore = await database.ReadNodesAsync(
            cancellationToken: TestContext.Current.CancellationToken,
            stage: MigrationStage.Current);

        var historyBefore = (await context.Database.GetAppliedMigrationsAsync(CancellationToken.None)).ToArray();

        // WHY: SafeMigrations rejects ordinary scripts; EF's SQLite history guard rejects idempotent scripts first.
        // Act
        var exception = Record.Exception(() => migrator.GenerateScript(baseline.MigrationIds[0], options: options));

        // Assert
        var scriptException = Assert.IsType<NotSupportedException>(exception);
        Assert.Contains(expectedMessage, scriptException.Message, StringComparison.Ordinal);
        Assert.Equal(
            indexesBefore,
            IndexSignatures(await database.ReadIndexesAsync(cancellationToken: TestContext.Current.CancellationToken)));

        Assert.Equal(
            nodesBefore,
            await database.ReadNodesAsync(
                cancellationToken: TestContext.Current.CancellationToken,
                stage: MigrationStage.Current));

        Assert.Equal([baseline.MigrationIds[0]], historyBefore);
        Assert.Equal(historyBefore, await context.Database.GetAppliedMigrationsAsync(CancellationToken.None));
    }

    /// <summary>Verifies SQLite applies the direct generated upgrade without changing hierarchy data.</summary>
    /// <returns>A task that completes after upgrading a populated historical model.</returns>
    [Fact]
    public async Task MigrateAsync_SqliteUpgrade_PreservesPopulatedHierarchy()
    {
        // Arrange
        await using var database = await CreateDatabaseAsync(
            "Sqlite",
            false,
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
        var operations = GetIndexOperations(upgrade, context, 1);

        // Act
        await database.MigrateAsync(upgrade, cancellationToken: TestContext.Current.CancellationToken, target: null);
        var after = await database.ReadNodesAsync(
            cancellationToken: TestContext.Current.CancellationToken,
            stage: MigrationStage.Current);

        var indexes = await database.ReadIndexesAsync(cancellationToken: TestContext.Current.CancellationToken);

        // Assert
        AssertUpgradeIndexOperations("Sqlite", operations);
        Assert.All(
            operations,
            operation => Assert.Equal(database.Schema, ((EnsureIndexIntent)operation.Intent).Definition.Schema));

        Assert.Equal(before, after);
        AssertCurrentIndexes("Sqlite", indexes);
    }

    /// <summary>Verifies SQLite generated Down preserves data and earlier indexes.</summary>
    /// <returns>A task that completes after rolling back the generated index upgrade.</returns>
    [Fact]
    public async Task MigrateAsync_SqliteDowngrade_PreservesEarlierIndexesAndData()
    {
        // Arrange
        await using var database = await CreateDatabaseAsync(
            "Sqlite",
            false,
            cancellationToken: TestContext.Current.CancellationToken);

        var baseline = database.Scaffold(MigrationStage.Baseline, "SafeBaseline");
        await database.MigrateAsync(baseline, cancellationToken: TestContext.Current.CancellationToken, target: null);
        var originalIndexes = IndexSignatures(
            await database.ReadIndexesAsync(cancellationToken: TestContext.Current.CancellationToken));

        var upgrade = database.Scaffold(MigrationStage.Current, "SafeScopeKey", baseline);
        await database.MigrateAsync(upgrade, cancellationToken: TestContext.Current.CancellationToken, target: null);
        await database.SeedAsync(
            cancellationToken: TestContext.Current.CancellationToken,
            stage: MigrationStage.Current);

        var before = await database.ReadNodesAsync(
            cancellationToken: TestContext.Current.CancellationToken,
            stage: MigrationStage.Current);

        // Act
        await database.MigrateAsync(
            upgrade,
            cancellationToken: TestContext.Current.CancellationToken,
            target: baseline.MigrationIds[0]);

        var indexes = await database.ReadIndexesAsync(cancellationToken: TestContext.Current.CancellationToken);
        var after = await database.ReadNodesAsync(
            cancellationToken: TestContext.Current.CancellationToken,
            stage: MigrationStage.Current);

        // Assert
        AssertBaselineIndexes(indexes);
        Assert.Equal(originalIndexes, IndexSignatures(indexes));
        Assert.Equal(before, after);
    }

    /// <summary>Verifies SQLite can reapply an index upgrade after its generated Down migration.</summary>
    /// <returns>A task that completes after reapplying the index upgrade to the populated schema.</returns>
    [Fact]
    public async Task MigrateAsync_SqliteReapply_RestoresIndexAndPreservesData()
    {
        // Arrange
        await using var database = await CreateDatabaseAsync(
            "Sqlite",
            false,
            cancellationToken: TestContext.Current.CancellationToken);

        var baseline = database.Scaffold(MigrationStage.Baseline, "SafeBaseline");
        var upgrade = database.Scaffold(MigrationStage.Current, "SafeScopeKey", baseline);
        await database.MigrateAsync(upgrade, cancellationToken: TestContext.Current.CancellationToken, target: null);
        await database.SeedAsync(
            cancellationToken: TestContext.Current.CancellationToken,
            stage: MigrationStage.Current);

        await database.MigrateAsync(
            upgrade,
            cancellationToken: TestContext.Current.CancellationToken,
            target: baseline.MigrationIds[0]);

        var before = await database.ReadNodesAsync(
            cancellationToken: TestContext.Current.CancellationToken,
            stage: MigrationStage.Current);

        // Act
        await database.MigrateAsync(upgrade, cancellationToken: TestContext.Current.CancellationToken, target: null);
        var indexes = await database.ReadIndexesAsync(cancellationToken: TestContext.Current.CancellationToken);
        var after = await database.ReadNodesAsync(
            cancellationToken: TestContext.Current.CancellationToken,
            stage: MigrationStage.Current);

        // Assert
        AssertCurrentIndexes("Sqlite", indexes);
        Assert.Equal(before, after);
    }
}
