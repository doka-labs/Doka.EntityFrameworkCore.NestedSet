namespace Doka.EntityFrameworkCore.NestedSet.Samples;

/// <summary>Provides the database server of one sample invocation.</summary>
/// <remarks>
/// Without a configured endpoint, a server route starts its own MariaDB or MySQL container from the pinned image of
/// docker/compose.yml and removes it when the invocation ends. With NESTEDSET_SAMPLE_CONNECTION_STRING, the sample
/// uses that existing server instead, for example a server of docker/compose.yml whose results stay inspectable.
/// </remarks>
internal sealed class SampleServer : IAsyncDisposable
{
    /// <summary>Names the variable that selects an existing server instead of a sample-owned container.</summary>
    private const string ConnectionVariable = "NESTEDSET_SAMPLE_CONNECTION_STRING";

    private readonly IAsyncDisposable? _container;

    /// <summary>Retains the endpoint and the container this invocation owns, if any.</summary>
    private SampleServer(
        string? connectionString,
        IAsyncDisposable? container
    )
    {
        ConnectionString = connectionString;
        _container = container;
    }

    /// <summary>Gets the server endpoint, or null for SQLite and for a configured existing server.</summary>
    public string? ConnectionString { get; }

    /// <summary>Removes the container this invocation started.</summary>
    /// <returns>A task that completes after the container is removed.</returns>
    public async ValueTask DisposeAsync()
    {
        if (_container is not null)
        {
            await _container.DisposeAsync();
        }
    }

    /// <summary>Starts the server of a server route unless an existing server is configured.</summary>
    /// <param name="provider">The selected sample provider.</param>
    /// <param name="cancellationToken">Cancels the container startup.</param>
    /// <returns>The server of this invocation.</returns>
    public static async Task<SampleServer> StartAsync(
        SampleProvider provider,
        CancellationToken cancellationToken
    )
    {
        if (provider == SampleProvider.Sqlite
            || !string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable(ConnectionVariable)))
        {
            return new SampleServer(null, null);
        }

        var container = provider == SampleProvider.MySql
            ? DatabaseContainers.CreateMySql(DatabaseTestTargets.MySqlImage)
            : DatabaseContainers.CreateMariaDb(DatabaseTestTargets.MariaDbImage);

        try
        {
            await container.StartAsync(cancellationToken);
        }
        catch
        {
            await container.DisposeAsync();

            throw;
        }

        var connectionString = container is MySqlContainer mysql
            ? mysql.GetConnectionString()
            : DatabaseContainers.MariaDbConnectionString(container);

        // WHY: Each sample owns its database name; the container's initial database stays unused.
        var builder = new MySqlConnectionStringBuilder(connectionString)
        {
            Database = string.Empty,
        };

        return new SampleServer(builder.ConnectionString, container);
    }
}
