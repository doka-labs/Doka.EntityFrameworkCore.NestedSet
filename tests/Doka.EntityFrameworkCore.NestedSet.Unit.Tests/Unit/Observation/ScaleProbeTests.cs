namespace Doka.EntityFrameworkCore.NestedSet.Tests;

/// <summary>Checks that compilation evidence comes only from the observed context's own service graph.</summary>
public sealed class ScaleProbeTests
{
    /// <summary>A listener created later by another service graph is never subscribed by the probe.</summary>
    [Fact]
    public async Task Observe_ListenerCreatedByAnotherServiceGraph_IsNotSubscribed()
    {
        // Arrange
        await using var connection = new SqliteConnection("Data Source=:memory:");
        var options = Options(connection);
        await using var services = CacheTestServices.Create(options);
        await using var context = new TreeContext(Owned(options, services));
        using var probe = new ScaleProbe();
        probe.Observe(context);

        // Act
        using var foreign = new DiagnosticListener(DbLoggerCategory.Name);

        // Assert
        Assert.False(foreign.IsEnabled());
    }

    /// <summary>A query compiled by the observed context is counted once.</summary>
    [Fact]
    public async Task Observe_QueryCompiledByObservedContext_CountsOneCompilation()
    {
        // Arrange
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync(TestContext.Current.CancellationToken);
        var options = Options(connection);
        await using var services = CacheTestServices.Create(options);
        await using var context = new TreeContext(Owned(options, services));
        await context.Database.EnsureCreatedAsync(TestContext.Current.CancellationToken);
        using var probe = new ScaleProbe();
        probe.Observe(context);

        // Act
        await context
            .Set<TreeNode>()
            .Select(node => node.NodeId)
            .ToArrayAsync(TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal(1, probe.Compilations);
    }

    /// <summary>Creates real SQLite nested-set options over a caller-owned connection.</summary>
    private static DbContextOptions<TreeContext> Options(
        SqliteConnection connection
    ) => new DbContextOptionsBuilder<TreeContext>().UseSqlite(connection, provider => provider.UseNestedSets())
        .Options;

    /// <summary>Binds options to a test-owned graph so this test adds no entry to EF's process-wide cache.</summary>
    private static DbContextOptions<TreeContext> Owned(
        DbContextOptions<TreeContext> options,
        IServiceProvider services
    ) => new DbContextOptionsBuilder<TreeContext>(options).UseInternalServiceProvider(services)
        .Options;
}
