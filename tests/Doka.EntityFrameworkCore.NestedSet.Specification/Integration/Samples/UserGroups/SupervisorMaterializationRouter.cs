namespace Doka.EntityFrameworkCore.NestedSet.Tests;

/// <summary>Forwards entity materialization to the supervisor probes configured on the materializing context.</summary>
internal sealed class SupervisorMaterializationRouter : IMaterializationInterceptor
{
    /// <summary>Prevents instances other than the shared one.</summary>
    private SupervisorMaterializationRouter() { }

    /// <summary>
    /// Gets the one instance shared by every supervisor context.
    /// </summary>
    /// <remarks>
    /// EF makes each singleton interceptor instance part of the internal service-provider identity. A new
    /// materialization interceptor per test would add a new process-wide cached provider for every test.
    /// </remarks>
    internal static SupervisorMaterializationRouter Instance { get; } = new();

    /// <inheritdoc />
    public object InitializedInstance(
        MaterializationInterceptionData materializationData,
        object entity
    )
    {
        var interceptors = materializationData
            .Context
            .GetService<IDbContextOptions>()
            .FindExtension<CoreOptionsExtension>()
            ?.Interceptors;

        foreach (var probe in interceptors?.OfType<SupervisorCommandProbe>() ?? [])
        {
            probe.OnMaterialized(entity);
        }

        return entity;
    }
}
