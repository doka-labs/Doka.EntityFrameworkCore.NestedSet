using Microsoft.EntityFrameworkCore.Diagnostics;

namespace Doka.EntityFrameworkCore.NestedSet.Tests.Samples;

/// <summary>Guards the supervisor observers against one cached EF service provider per test context.</summary>
public sealed class SupervisorMaterializationRouterTests
{
    /// <summary>Fresh per-context probes keep the options identity that selects EF's cached internal provider.</summary>
    [Fact]
    public void AddInterceptors_FreshProbePerContext_KeepsOneServiceProviderIdentity()
    {
        // Arrange
        var first = Options(new SupervisorCommandProbe());

        // Act
        var second = Options(new SupervisorCommandProbe());

        // Assert
        Assert.Equal(first, second);
        Assert.Equal(first.GetHashCode(), second.GetHashCode());
    }

    /// <summary>Materialization reaches only the enabled probe configured on the materializing context.</summary>
    [Fact]
    public async Task InitializedInstance_EnabledProbeOnMaterializingContext_CountsOnlyThatContext()
    {
        // Arrange
        var probe = new SupervisorCommandProbe();
        var other = new SupervisorCommandProbe { Enabled = true };
        await using var services = CreateServices();
        await using var context = new UserGroupContext(Owned(probe, services));
        await using var otherContext = new UserGroupContext(Owned(other, services));
        await context.Database.OpenConnectionAsync(TestContext.Current.CancellationToken);
        await context.Database.EnsureCreatedAsync(TestContext.Current.CancellationToken);
        var data = await SupervisorScenarioData.CreateAsync(
            context,
            Guid.NewGuid(),
            TestContext.Current.CancellationToken);

        context.ChangeTracker.Clear();
        probe.Enabled = true;

        // Act
        var users = await context
            .Users
            .AsNoTracking()
            .Where(user => user.TenantId == data.TenantId)
            .ToArrayAsync(TestContext.Current.CancellationToken);

        // Assert
        Assert.NotEmpty(users);
        Assert.Equal(users.Length, probe.Entities);
        Assert.Equal(0, other.Entities);
    }

    /// <summary>Builds the functional supervisor options with the interceptors that suite configures.</summary>
    private static DbContextOptions<UserGroupContext> Options(
        SupervisorCommandProbe probe
    ) => new DbContextOptionsBuilder<UserGroupContext>(Base())
        .AddInterceptors(probe, SupervisorMaterializationRouter.Instance)
        .Options;

    /// <summary>Builds a test-owned graph so this test adds no entry to EF's process-wide cache.</summary>
    private static ServiceProvider CreateServices()
    {
        var services = new ServiceCollection();
        foreach (var extension in Base()
            .Extensions)
        {
            extension.ApplyServices(services);
        }

        // WHY: EF rejects singleton interceptors in options bound to an external provider; that provider must
        // contain them. Only the per-context probe stays in the options.
        services.AddSingleton<ISingletonInterceptor>(SupervisorMaterializationRouter.Instance);

        return services.BuildServiceProvider();
    }

    /// <summary>Binds one context and its probe to the test-owned graph.</summary>
    private static DbContextOptions<UserGroupContext> Owned(
        SupervisorCommandProbe probe,
        IServiceProvider services
    ) => new DbContextOptionsBuilder<UserGroupContext>(Base())
        .UseInternalServiceProvider(services)
        .AddInterceptors(probe)
        .Options;

    /// <summary>Uses the functional fixture's SQLite options without opening a connection.</summary>
    private static DbContextOptions<UserGroupContext> Base()
        => ModelCompatibilityDatabase.Options<UserGroupContext>("Sqlite", "Data Source=:memory:");
}
