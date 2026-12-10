namespace Doka.EntityFrameworkCore.NestedSet.Tests;

/// <summary>Owns reusable engines with distinct tables for configured-access and generated-key contracts.</summary>
public sealed class ContractFixture : IAsyncLifetime
{
    private readonly Dictionary<string, TestDatabase> _databases = new(StringComparer.Ordinal);

    /// <inheritdoc />
    public ValueTask InitializeAsync() => ValueTask.CompletedTask;

    /// <inheritdoc />
    public async ValueTask DisposeAsync()
    {
        foreach (var database in _databases.Values)
        {
            await database.DisposeAsync();
        }
    }

    /// <summary>Returns an initialized database with all contract rows removed.</summary>
    /// <param name="engine">The selected relational engine.</param>
    /// <param name="cancellationToken">The caller's token for cancellable fixture work.</param>
    /// <returns>The fixture-owned engine, which callers must not dispose.</returns>
    public async Task<TestDatabase> ResetAsync(
        string engine,
        CancellationToken cancellationToken
    )
    {
        if (!_databases.TryGetValue(engine, out var database))
        {
            database = await TestDatabase.CreateAsync(engine, cancellationToken: cancellationToken);
            _databases.Add(engine, database);
            await using var fields = CreateFieldContext(engine, database);
            await fields
                .GetService<IRelationalDatabaseCreator>()
                .CreateTablesAsync(cancellationToken);

            await using var generated = CreateGeneratedContext(engine, database);
            await generated
                .GetService<IRelationalDatabaseCreator>()
                .CreateTablesAsync(cancellationToken);
        }

        await database.ResetAsync(cancellationToken: cancellationToken);
        await using var fieldReset = CreateFieldContext(engine, database);

        // WHY: The convention-created restrictive self-FK must be unlinked before fixture cleanup on providers
        // that validate referential integrity immediately.
        await fieldReset
            .Set<FieldNode>()
            .Where(node => node.ParentId != null)
            .ExecuteUpdateAsync(setters => setters.SetProperty(node => node.ParentId, (int?)null), cancellationToken);

        await fieldReset
            .Set<FieldNode>()
            .ExecuteDeleteAsync(cancellationToken);

        await fieldReset.ClearNestedSetTreeRegistriesAsync(cancellationToken);
        await using var generatedReset = CreateGeneratedContext(engine, database);
        await generatedReset
            .Set<TreeNode>()
            .Where(node => node.Parent != null)
            .ExecuteUpdateAsync(setters => setters.SetProperty(node => node.Parent, (int?)null), cancellationToken);

        await generatedReset
            .Set<TreeNode>()
            .ExecuteDeleteAsync(cancellationToken);

        await generatedReset.ClearNestedSetTreeRegistriesAsync(cancellationToken);

        return database;
    }

    /// <summary>Creates an isolated configured-access context after resetting its fixture.</summary>
    /// <param name="engine">The selected relational engine.</param>
    /// <param name="cancellationToken">The caller's token for cancellable fixture work.</param>
    /// <returns>A context owned by the calling test.</returns>
    public async Task<FieldContext> CreateFieldContextAsync(
        string engine,
        CancellationToken cancellationToken
    )
    {
        var database = await ResetAsync(engine, cancellationToken: cancellationToken);

        return CreateFieldContext(engine, database);
    }

    /// <summary>Creates an isolated generated-identity context after resetting its fixture.</summary>
    /// <param name="engine">The selected relational engine.</param>
    /// <param name="cancellationToken">The caller's token for cancellable fixture work.</param>
    /// <returns>A context owned by the calling test.</returns>
    public async Task<InvalidContext> CreateGeneratedContextAsync(
        string engine,
        CancellationToken cancellationToken
    )
    {
        var database = await ResetAsync(engine, cancellationToken: cancellationToken);

        return CreateGeneratedContext(engine, database);
    }

    /// <summary>Creates options against an existing fixture without owning its connection.</summary>
    private static DbContextOptionsBuilder<TContext> Options<TContext>(
        string engine,
        TestDatabase database
    )
        where TContext : DbContext
    {
        // WHY: Copy the connection string, not the open connection; each test context owns its transaction lifetime.
        using var source = database.CreateContext();
        var connection = source.Database.GetConnectionString()!;
        var builder = new DbContextOptionsBuilder<TContext>().ConfigureTestWarnings();

        switch (engine)
        {
            case "Sqlite":
                builder.UseSqlite(
                    connection,
                    provider => provider
                        .CommandTimeout(0)
                        .UseNestedSets());

                break;
            case "PostgreSql":
                builder.UseNpgsql(
                    connection,
                    provider => provider
                        .SetPostgresVersion(DatabaseTestTargets.PostgreSql)
                        .CommandTimeout(0)
                        .UseNestedSets());

                break;
            case "SqlServer":
                builder.UseSqlServer(
                    connection,
                    provider => provider
                        .UseCompatibilityLevel(DatabaseTestTargets.SqlServerCompatibilityLevel)
                        .CommandTimeout(0)
                        .UseNestedSets());

                break;
            case "MySql":
                builder.UseMySql(connection, DatabaseTestTargets.MySql, provider => provider.UseNestedSets());
                break;
            case "MariaDb":
                builder.UseMySql(connection, DatabaseTestTargets.MariaDb, provider => provider.UseNestedSets());
                break;
            default:
                throw new ArgumentOutOfRangeException(nameof(engine));
        }

        FunctionalTestContextPolicy.ConfigureOptions(builder);

        return builder;
    }

    /// <summary>Creates field-access options without changing the fixture's schema.</summary>
    private static FieldContext CreateFieldContext(
        string engine,
        TestDatabase database
    ) => new(
        Options<FieldContext>(engine, database)
            .Options);

    /// <summary>Creates the generated-identity variant with the existing shared model-cache identity.</summary>
    private static InvalidContext CreateGeneratedContext(
        string engine,
        TestDatabase database
    ) => new(
        Options<InvalidContext>(engine, database)
            .ReplaceService<IModelCacheKeyFactory, TestModelCacheKeyFactory>()
            .Options,
        "generated-key");
}
