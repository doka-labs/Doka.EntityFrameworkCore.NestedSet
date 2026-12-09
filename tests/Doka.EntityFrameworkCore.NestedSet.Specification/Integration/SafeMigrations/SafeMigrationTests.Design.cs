using Microsoft.EntityFrameworkCore.Design;

namespace Doka.EntityFrameworkCore.NestedSet.Tests;

public abstract partial class SafeMigrationTests
{
    /// <summary>Verifies the safe scaffolder preserves a stable snapshot without repeated index changes.</summary>
    /// <param name="qualifySchema">Whether the model preserves an explicit schema or database qualifier.</param>
    /// <returns>A task that completes after scaffolding against the unchanged generated snapshot.</returns>
    [Theory]
    [EngineInlineData(
        false,
        ExcludedEngines = ["PostgreSql"],
        Reason = "PostgreSQL runs the schema-qualified variant.")]
    [EngineInlineData(
        true,
        ExcludedEngines = ["Sqlite"],
        Reason = "SQLite has no schemas, so only the unqualified mapping applies.")]
    public async Task Scaffold_UnchangedSnapshot_ProducesNoMigrationOperations(
        bool qualifySchema
    )
    {
        // Arrange
        var engine = Engine;
        await using var database = await CreateDatabaseAsync(
            engine,
            qualifySchema,
            cancellationToken: TestContext.Current.CancellationToken);

        var initial = database.Scaffold(MigrationStage.Current, "SafeInitial");

        // Act
        var unchanged = database.Scaffold(MigrationStage.Current, "SafeUnchanged", initial);
        await using var context = database.CreateContext(MigrationStage.Current, unchanged.Assembly);
        var migration = unchanged.GetMigration(context, 1);
        var hasPendingModelChanges = context.Database.HasPendingModelChanges();

        // Assert
        Assert.Empty(migration.UpOperations);
        Assert.Empty(migration.DownOperations);
        Assert.False(hasPendingModelChanges);
    }

    /// <summary>Verifies each adapter contributes exactly one package-generated tooling registration.</summary>
    [Fact]
    [DatabaseIndependent]
    public void GetCustomAttributes_PackageBuildAssets_RegisterProviderDesignServices()
    {
        // Arrange
        // WHY: The exact provider name used by EF's design-time discovery.
        var provider = Engine switch
        {
            "Sqlite" => "Microsoft.EntityFrameworkCore.Sqlite",
            "PostgreSql" => "Npgsql.EntityFrameworkCore.PostgreSQL",
            "SqlServer" => "Microsoft.EntityFrameworkCore.SqlServer",
            _ => "Doka.EntityFrameworkCore.MySql",
        };

        var assembly = typeof(SafeMigrationTests).Assembly;

        // Act
        var registrations = assembly
            .GetCustomAttributes<DesignTimeServicesReferenceAttribute>()
            .Where(attribute => attribute.ForProvider == provider)
            .ToArray();

        // Assert
        var registration = Assert.Single(registrations);
        var serviceType = Type.GetType(registration.TypeName, throwOnError: true)!;
        Assert.Contains(
            "SafeMigrations",
            serviceType.Assembly.GetName()
                .Name!,
            StringComparison.Ordinal);

        Assert.IsAssignableFrom<IDesignTimeServices>(Activator.CreateInstance(serviceType));
    }
}
