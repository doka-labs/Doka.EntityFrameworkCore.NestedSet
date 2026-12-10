namespace Doka.EntityFrameworkCore.NestedSet.Execution;

/// <summary>Creates the nested-set guard around the database service registration the provider supplied.</summary>
internal sealed class NestedSetDatabaseRegistration
{
    private readonly ServiceDescriptor _provider;

    /// <summary>Keeps the provider's own registration of the database service.</summary>
    /// <param name="provider">The provider's descriptor, or EF's relational service when the provider added none.</param>
    private NestedSetDatabaseRegistration(
        ServiceDescriptor provider
    )
    {
        _provider = provider;
    }

    /// <summary>Replaces the database service with the guard around the registered provider service.</summary>
    /// <param name="services">The native provider's service collection.</param>
    internal static void Apply(
        IServiceCollection services
    )
    {
        var registered = services.FirstOrDefault(descriptor => descriptor.ServiceType == typeof(IDatabase)
            && !descriptor.IsKeyedService);

        // WHY: Applying the extension again must not wrap the guard in a second guard.
        if (registered?.ImplementationFactory?.Target is NestedSetDatabaseRegistration)
        {
            return;
        }

        // WHY: A provider that registers no service of its own gets EF's relational one. Replace works in either
        // extension order: it overrides an earlier provider registration, and a later TryAdd keeps it.
        var provider = registered ?? ServiceDescriptor.Scoped<IDatabase, RelationalDatabase>();
        var registration = new NestedSetDatabaseRegistration(provider);
        services.Replace(new ServiceDescriptor(typeof(IDatabase), registration.Create, provider.Lifetime));
    }

    /// <summary>Creates the provider's own service and the guard around it.</summary>
    /// <param name="services">The scope's EF internal service provider.</param>
    /// <returns>The guarded database service.</returns>
    private NestedSetDatabase Create(
        IServiceProvider services
    )
    {
        var created = _provider switch
        {
            { ImplementationInstance: { } instance } => instance,
            { ImplementationFactory: { } factory } => factory(services),
            { ImplementationType: { } type } => ActivatorUtilities.CreateInstance(services, type),
            _ => null,
        };

        var provider = created as IDatabase
            ?? throw new InvalidOperationException("The provider's database service registration is not an IDatabase.");

        return new NestedSetDatabase(provider, services.GetRequiredService<ICurrentDbContext>());
    }
}
