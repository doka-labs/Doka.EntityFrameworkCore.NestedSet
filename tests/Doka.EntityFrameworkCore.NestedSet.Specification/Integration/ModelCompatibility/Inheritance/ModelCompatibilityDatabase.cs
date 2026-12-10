namespace Doka.EntityFrameworkCore.NestedSet.Tests;

/// <summary>Shares one real database per provider across distinct model-compatibility tables.</summary>
public sealed class ModelCompatibilityDatabase : IAsyncDisposable
{
    private readonly HashSet<(string Engine, Type Model)> _createdTables = [];
    private readonly Dictionary<string, TestDatabase> _databases = new(StringComparer.Ordinal);

    /// <inheritdoc />
    public async ValueTask DisposeAsync()
    {
        foreach (var database in _databases.Values)
        {
            await database.DisposeAsync();
        }
    }

    /// <summary>Builds provider options for mapping checks that do not connect to a database.</summary>
    internal static DbContextOptions<TContext> Options<TContext>(
        string engine
    )
        where TContext : DbContext => Options<TContext>(
        engine,
        "Server=localhost;Database=model_compatibility;User ID=unused;Password=unused");

    /// <summary>Creates a mapped context and its tables inside an independently owned test database.</summary>
    /// <param name="engine">The relational provider to use.</param>
    /// <param name="create">Constructs the mapped context from configured provider options.</param>
    /// <param name="interceptors">Optional observers for this context only.</param>
    /// <param name="cancellationToken">The caller's token for cancellable fixture work.</param>
    /// <returns>The context and its ready schema.</returns>
    internal async Task<TContext> CreateContextAsync<TContext>(
        string engine,
        Func<DbContextOptions<TContext>, TContext> create,
        CancellationToken cancellationToken,
        params IInterceptor[] interceptors
    )
        where TContext : DbContext
    {
        if (!_databases.TryGetValue(engine, out var database))
        {
            database = await TestDatabase.CreateAsync(engine, cancellationToken: cancellationToken);
            _databases.Add(engine, database);
        }

        await using var source = database.CreateContext();
        var connection = source.Database.GetConnectionString()!;
        var options = Options<TContext>(engine, connection);
        var context = create(
            interceptors.Length == 0
                ? options
                : new DbContextOptionsBuilder<TContext>(options).AddInterceptors(interceptors)
                    .Options);

        try
        {
            FunctionalTestContextPolicy.Configure(context);

            if (_createdTables.Add((engine, typeof(TContext))))
            {
                // WHY: Each model has distinct tables, so a provider container can be reused without sharing rows.
                await context
                    .GetService<IRelationalDatabaseCreator>()
                    .CreateTablesAsync(cancellationToken);
            }

            return context;
        }
        catch
        {
            _createdTables.Remove((engine, typeof(TContext)));
            await context.DisposeAsync();

            throw;
        }
    }

    /// <summary>
    /// Builds functional-fixture options without an implicit SQL speed limit and with the requested collection mode.
    /// </summary>
    /// <typeparam name="TContext">The fixture's actual mapped context.</typeparam>
    /// <param name="engine">The established test provider.</param>
    /// <param name="connection">The fixture-owned connection string.</param>
    /// <param name="collectionMode">An optional application collection-translation override.</param>
    /// <returns>Provider options with the ordinary nested-set registration.</returns>
    internal static DbContextOptions<TContext> Options<TContext>(
        string engine,
        string connection,
        ParameterTranslationMode? collectionMode = null
    )
        where TContext : DbContext
    {
        var options = new DbContextOptionsBuilder<TContext>().ConfigureTestWarnings();
        switch (engine)
        {
            case "Sqlite":
                options.UseSqlite(
                    connection,
                    provider =>
                    {
                        provider
                            .CommandTimeout(0)
                            .UseNestedSets();

                        if (collectionMode is { } mode)
                        {
                            provider.UseParameterizedCollectionMode(mode);
                        }
                    });

                break;
            case "MySql":
                options.UseMySql(
                    connection,
                    DatabaseTestTargets.MySql,
                    provider =>
                    {
                        provider.UseNestedSets();

                        if (collectionMode is { } mode)
                        {
                            provider.UseParameterizedCollectionMode(mode);
                        }
                    });

                break;
            case "MariaDb":
                options.UseMySql(
                    connection,
                    DatabaseTestTargets.MariaDb,
                    provider =>
                    {
                        provider.UseNestedSets();

                        if (collectionMode is { } mode)
                        {
                            provider.UseParameterizedCollectionMode(mode);
                        }
                    });

                break;
            case "PostgreSql":
                options.UseNpgsql(
                    connection,
                    provider =>
                    {
                        provider
                            .SetPostgresVersion(DatabaseTestTargets.PostgreSql)
                            .CommandTimeout(0)
                            .UseNestedSets();

                        if (collectionMode is { } mode)
                        {
                            provider.UseParameterizedCollectionMode(mode);
                        }
                    });

                break;
            case "SqlServer":
                options.UseSqlServer(
                    connection,
                    provider =>
                    {
                        provider
                            .UseCompatibilityLevel(DatabaseTestTargets.SqlServerCompatibilityLevel)
                            .CommandTimeout(0)
                            .UseNestedSets();

                        if (collectionMode is { } mode)
                        {
                            provider.UseParameterizedCollectionMode(mode);
                        }
                    });

                break;
            default:
                throw new ArgumentOutOfRangeException(nameof(engine));
        }

        FunctionalTestContextPolicy.ConfigureOptions(options);

        return options.Options;
    }
}
