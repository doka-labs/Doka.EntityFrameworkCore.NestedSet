namespace Doka.EntityFrameworkCore.NestedSet.Tests;

/// <summary>Creates an independent database for every migration scenario on the assembly's shared servers.</summary>
/// <remarks>
/// The databases live on <see cref="TestDatabaseServers" />, so migration classes start no servers of their own.
/// </remarks>
public sealed class MigrationFixture : IAsyncLifetime
{
    private TestDatabaseServers? _servers;

    /// <summary>Initializes the fixture; filtered cases start only the engines they need.</summary>
    /// <returns>An already completed task.</returns>
    public ValueTask InitializeAsync() => ValueTask.CompletedTask;

    /// <summary>Leaves the databases to the shared servers, which the assembly disposes after every class.</summary>
    /// <returns>An already completed task.</returns>
    public ValueTask DisposeAsync() => ValueTask.CompletedTask;

    /// <summary>Creates an empty database without creating tables or invoking EnsureCreated.</summary>
    /// <param name="engine">Sqlite, MySql, MariaDb, PostgreSQL, or SqlServer.</param>
    /// <param name="configureOptions">Optional runtime integration registered after the ordinary provider.</param>
    /// <param name="configureDesignServices">Optional services registered after provider design services.</param>
    /// <param name="qualifySchema">Whether server tables use an explicit schema or the connection default.</param>
    /// <param name="cancellationToken">Cancels this operation without interrupting resource cleanup.</param>
    /// <returns>An isolated database owned by the caller and this engine fixture.</returns>
    public async Task<MigrationDatabase> CreateDatabaseAsync(
        string engine,
        Action<DbContextOptionsBuilder>? configureOptions,
        Action<IServiceCollection, DbContext>? configureDesignServices,
        bool qualifySchema,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        if (engine == "Sqlite")
        {
            var file = Path.Combine(Path.GetTempPath(), $"nestedset-migrations-{Guid.NewGuid():N}.db");

            return new MigrationDatabase(
                engine,
                $"Data Source={file};Pooling=False",
                null,
                configureOptions,
                configureDesignServices,
                file);
        }

        SqlServerTestPlatform.RequireSupportedContainerHost(engine);

        // WHY: One server per engine and assembly. Several SQL Server instances starting beside each other
        // crash during startup (https://github.com/microsoft/mssql-docker/issues/974); the database already
        // isolates each scenario.
        _servers ??= await TestDatabaseServers.GetCurrentAsync(cancellationToken);
        var server = await _servers.ServerConnectionStringAsync(engine, cancellationToken: cancellationToken);
        var name = $"nestedset_{Guid.NewGuid():N}";
        await using var host = new MigrationDatabase(engine, server, null, null, null);
        await using var context = host.CreateContext();
        var sql = context.GetService<ISqlGenerationHelper>();
        var createDatabase = "CREATE DATABASE " + sql.DelimitIdentifier(name);
        await context.Database.ExecuteSqlRawAsync(createDatabase, cancellationToken);
        var connection = new DbConnectionStringBuilder
        {
            ConnectionString = server,
            ["Database"] = name,
        };

        var schema = qualifySchema
            ? engine is "PostgreSql" or "SqlServer"
                ? "custom_hierarchy_schema"
                : name
            : null;

        return new MigrationDatabase(
            engine,
            connection.ConnectionString,
            schema,
            configureOptions,
            configureDesignServices);
    }
}
